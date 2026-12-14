extends SceneTree
## Writes what the Godot levels hold to JSON, for the Unity importer. Run from Godot:
##   godot --headless --path ../raft_together --script <this file> -- <output folder>
## It only reads the Godot project. Run it with a window (no --headless): a headless engine does
## not keep the places of the scenery's repeated models.

const LEVELS := ["level_greybox_01", "level_greybox_02", "level_greybox_03", "level_demo_wheel", "level_demo_swing"]

var _meshes := {}
var _materials := {}
var _textures := {}
var _actors := {}
var _types := {}
var _out := ""
## Set while inside the scenery, whose meshes are big: their numbers are written short.
var _compact := false


func _init() -> void:
	if DisplayServer.get_name() == "headless":
		push_error("run without --headless, or the scenery is lost")
		quit(1)
		return
	_out = OS.get_cmdline_user_args()[0]
	DirAccess.make_dir_recursive_absolute(_out)
	for name: String in LEVELS:
		var definition: Resource = load("res://data/levels/%s.tres" % name)
		var root: Node = (definition.get("prefab") as PackedScene).instantiate()
		var level := _node(root, root)
		level["id"] = definition.get("id")
		level["file"] = name
		level["tuning"] = _plain(definition.get("tuning"))
		_save(name + ".json", level)
		root.free()
	for scene: String in _actors.keys():
		_save("actor_%s.json" % scene, _actors[scene])
	_save("materials.json", {"materials": _materials.values()})
	_save("meshes.json", {"meshes": _meshes.values()})
	for path: String in _textures:
		DirAccess.copy_absolute(ProjectSettings.globalize_path(path), _out.path_join(_textures[path]))
	print("types: ", _types)
	print("meshes: ", _meshes.size(), " materials: ", _materials.size(), " actors: ", _actors.keys())
	quit()


func _save(name: String, data: Variant) -> void:
	var file := FileAccess.open(_out.path_join(name), FileAccess.WRITE)
	file.store_string(JSON.stringify(data))


func _node(node: Node, top: Node) -> Dictionary:
	var script: Script = node.get_script()
	var kind := script.resource_path.get_file().get_basename() if script != null else ""
	var label := node.get_class() + (":" + kind if kind != "" else "")
	_types[label] = _types.get(label, 0) + 1
	var entry := {"name": String(node.name), "type": node.get_class(), "script": kind, "children": []}
	if node is Node3D:
		var t: Transform3D = (node as Node3D).transform
		entry["t"] = [t.basis.x.x, t.basis.x.y, t.basis.x.z, t.basis.y.x, t.basis.y.y, t.basis.y.z,
			t.basis.z.x, t.basis.z.y, t.basis.z.z, t.origin.x, t.origin.y, t.origin.z]
		entry["visible"] = (node as Node3D).visible
	if kind != "":
		var props := {}
		for property: Dictionary in script.get_script_property_list():
			if property.usage & PROPERTY_USAGE_STORAGE and property.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
				props[property.name] = _value(node.get(property.name), node)
		entry["props"] = props
	if node is CollisionShape3D:
		entry["shape"] = _shape((node as CollisionShape3D).shape)
	if node is MeshInstance3D and (node as MeshInstance3D).mesh != null:
		entry["mesh"] = _mesh((node as MeshInstance3D).mesh, node as MeshInstance3D)
	if node is MultiMeshInstance3D and (node as MultiMeshInstance3D).multimesh != null:
		entry["multi"] = _many((node as MultiMeshInstance3D).multimesh)
	if node is GeometryInstance3D and (node as GeometryInstance3D).visibility_range_end > 0.0:
		entry["range"] = (node as GeometryInstance3D).visibility_range_end
	if node is Marker3D:
		entry["marker"] = true
	var was := _compact
	_compact = was or node.scene_file_path.begins_with("res://scenes/scenery/")
	for child in node.get_children():
		entry["children"].append(_node(child, top))
	_compact = was
	if kind == "roller_row":
		_rollers(node, entry)
	return entry


## The roller row draws one roller at each shape of its hazard; written out as plain meshes.
func _rollers(node: Node, entry: Dictionary) -> void:
	var mesh: Mesh = node.get("roller")
	var size: float = node.get("size")
	var lay := Basis(Vector3.RIGHT, PI / 2.0) * Basis.from_scale(Vector3.ONE * size)
	var id := _mesh(mesh, null)
	var number := 0
	for child in node.get_parent().get_children():
		if not child is CollisionShape3D:
			continue
		var place: Transform3D = (child as CollisionShape3D).transform
		var t: Transform3D = (node as Node3D).transform.affine_inverse() * Transform3D(place.basis * lay, place.origin)
		entry["children"].append({"name": "Roller%d" % number, "type": "MeshInstance3D", "script": "", "children": [],
			"visible": true, "mesh": id, "t": [t.basis.x.x, t.basis.x.y, t.basis.x.z, t.basis.y.x, t.basis.y.y,
			t.basis.y.z, t.basis.z.x, t.basis.z.y, t.basis.z.z, t.origin.x, t.origin.y, t.origin.z]})
		number += 1


func _value(value: Variant, from: Node) -> Variant:
	if value is Node:
		return String(from.get_path_to(value))
	if value is Array:
		return (value as Array).map(func(one: Variant) -> Variant: return _value(one, from))
	if value is PackedScene:
		var key: String = (value as PackedScene).resource_path.get_file().get_basename()
		if not _actors.has(key):
			_actors[key] = {}
			var made: Node = (value as PackedScene).instantiate()
			_actors[key] = _node(made, made)
			made.free()
		return key
	if value is Mesh:
		return _mesh(value, null)
	if value is Vector3:
		return [value.x, value.y, value.z]
	if value is AABB:
		return [value.position.x, value.position.y, value.position.z, value.size.x, value.size.y, value.size.z]
	if value is Resource:
		return _plain(value)
	return value


## A definition: its own saved values.
func _plain(resource: Resource) -> Dictionary:
	var found := {}
	for property: Dictionary in resource.get_property_list():
		if property.usage & PROPERTY_USAGE_STORAGE and property.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
			var value: Variant = resource.get(property.name)
			if not value is Object:
				found[property.name] = value
	return found


func _shape(shape: Shape3D) -> Dictionary:
	if shape is BoxShape3D:
		return {"kind": "box", "size": [shape.size.x, shape.size.y, shape.size.z]}
	if shape is SphereShape3D:
		return {"kind": "sphere", "radius": shape.radius}
	if shape is CylinderShape3D:
		return {"kind": "cylinder", "radius": shape.radius, "height": shape.height}
	if shape is CapsuleShape3D:
		return {"kind": "capsule", "radius": shape.radius, "height": shape.height}
	push_error("Unknown shape " + shape.get_class())
	return {}


func _mesh(mesh: Mesh, instance: MeshInstance3D) -> String:
	var materials: Array = []
	for index in mesh.get_surface_count():
		var material: Material = instance.get_active_material(index) if instance != null else mesh.surface_get_material(index)
		materials.append(_material(material))
	var surfaces: Array = []
	for index in mesh.get_surface_count():
		var arrays := mesh.surface_get_arrays(index)
		var surface := {"v": _flat3(arrays[Mesh.ARRAY_VERTEX])}
		if arrays[Mesh.ARRAY_NORMAL] != null:
			surface["n"] = _flat3(arrays[Mesh.ARRAY_NORMAL])
		if arrays[Mesh.ARRAY_TEX_UV] != null:
			var uv := PackedFloat32Array()
			for one: Vector2 in arrays[Mesh.ARRAY_TEX_UV]:
				uv.append(one.x)
				uv.append(one.y)
			surface["uv"] = Array(uv)
		if arrays[Mesh.ARRAY_COLOR] != null:
			var colours := PackedFloat32Array()
			for one: Color in arrays[Mesh.ARRAY_COLOR]:
				colours.append(one.r)
				colours.append(one.g)
				colours.append(one.b)
				colours.append(one.a)
			surface["c"] = _numbers(colours)
		var indices: Variant = arrays[Mesh.ARRAY_INDEX]
		surface["i"] = Array(indices) if indices != null else range((arrays[Mesh.ARRAY_VERTEX] as PackedVector3Array).size())
		surfaces.append(surface)
	var key := str(hash(JSON.stringify([surfaces, materials])))
	_meshes[key] = {"id": key, "surfaces": surfaces, "materials": materials}
	return key


## One model drawn many times: the mesh, and twelve numbers for each place it stands.
func _many(many: MultiMesh) -> Dictionary:
	var places := PackedFloat32Array()
	for index in many.instance_count:
		var t := many.get_instance_transform(index)
		for part: Vector3 in [t.basis.x, t.basis.y, t.basis.z, t.origin]:
			places.append(part.x)
			places.append(part.y)
			places.append(part.z)
	return {"mesh": _mesh(many.mesh, null), "t": Array(places)}


func _flat3(points: PackedVector3Array) -> Array:
	var flat := PackedFloat32Array()
	for one in points:
		flat.append(one.x)
		flat.append(one.y)
		flat.append(one.z)
	return _numbers(flat)


func _numbers(flat: PackedFloat32Array) -> Array:
	var all := Array(flat)
	return all.map(func(one: float) -> float: return snappedf(one, 0.001)) if _compact else all


func _material(material: Material) -> String:
	var found := {"colour": [1, 1, 1, 1], "texture": "", "vertex": false, "vertexSrgb": false, "lit": true, "shader": "",
		"both": false, "alongUv": false}
	if material is StandardMaterial3D:
		var standard := material as StandardMaterial3D
		var c := standard.albedo_color
		found.colour = [c.r, c.g, c.b, c.a]
		found.vertex = standard.vertex_color_use_as_albedo
		found.vertexSrgb = standard.vertex_color_is_srgb
		found.lit = standard.shading_mode != BaseMaterial3D.SHADING_MODE_UNSHADED
		found.both = standard.cull_mode == BaseMaterial3D.CULL_DISABLED
		found.texture = _texture(standard.albedo_texture)
	elif material is ShaderMaterial:
		var shader := material as ShaderMaterial
		found.shader = shader.shader.resource_path.get_file().get_basename()
		found.alongUv = shader.get_shader_parameter("along_uv") == true
		# the scenery is painted by its corners, or all one tint
		if found.shader == "scenery":
			var tint: Variant = shader.get_shader_parameter("tint")
			if tint != null:
				found.colour = [tint.r, tint.g, tint.b, 1.0]
			found.vertex = true
			found.vertexSrgb = true
		for name: String in ["albedo_texture", "albedo", "picture", "paint"]:
			if shader.get_shader_parameter(name) is Texture2D:
				found.texture = _texture(shader.get_shader_parameter(name))
	var key := str(hash(JSON.stringify(found)))
	found["id"] = key
	_materials[key] = found
	return key


func _texture(texture: Texture2D) -> String:
	if texture == null or not texture.resource_path.begins_with("res://") or "::" in texture.resource_path:
		return ""
	_textures[texture.resource_path] = texture.resource_path.get_file()
	return texture.resource_path.get_file()
