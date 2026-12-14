"""Turns one of the Godot project's single-mesh, single-texture .glb models into OBJ + PNG,
which Unity reads without an importer add-on.

    python Tools/convert_glb.py ../raft_together/art/characters/bear.glb Assets/_Project/Art/Characters
"""
import json
import struct
import sys
from pathlib import Path

FORMATS = {5121: "B", 5123: "H", 5125: "I", 5126: "f"}
SIZES = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def main(source, folder):
    data = Path(source).read_bytes()
    length = struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20:20 + length])
    binary = data[20 + length + 8:]

    def view(index):
        v = doc["bufferViews"][index]
        start = v.get("byteOffset", 0)
        return binary[start:start + v["byteLength"]], v.get("byteStride")

    def read(index):
        a = doc["accessors"][index]
        raw, stride = view(a["bufferView"])
        form = "<" + FORMATS[a["componentType"]] * SIZES[a["type"]]
        stride = stride or struct.calcsize(form)
        return [struct.unpack_from(form, raw, a.get("byteOffset", 0) + i * stride) for i in range(a["count"])]

    primitive = doc["meshes"][0]["primitives"][0]
    positions = read(primitive["attributes"]["POSITION"])
    uvs = read(primitive["attributes"]["TEXCOORD_0"])
    indices = [i[0] for i in read(primitive["indices"])]

    name = Path(source).stem
    out = Path(folder)
    out.mkdir(parents=True, exist_ok=True)
    image, _ = view(doc["images"][0]["bufferView"])
    (out / f"{name}.png").write_bytes(image)

    # Unity mirrors x when it reads OBJ. Writing (-x, y, -z) gives (x, y, -z) there, which is
    # Godot's -Z forward turned into Unity's +Z forward.
    lines = [f"o {name}"]
    lines += [f"v {-x:.6f} {y:.6f} {-z:.6f}" for x, y, z in positions]
    lines += [f"vt {u:.6f} {1 - v:.6f}" for u, v in uvs]
    for t in range(0, len(indices), 3):
        a, b, c = (indices[t + k] + 1 for k in range(3))
        lines.append(f"f {a}/{a} {b}/{b} {c}/{c}")
    (out / f"{name}.obj").write_text("\n".join(lines) + "\n")
    print(f"{name}: {len(positions)} points, {len(indices) // 3} triangles")


if __name__ == "__main__":
    main(*sys.argv[1:3])
