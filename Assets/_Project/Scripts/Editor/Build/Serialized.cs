using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor.Build
{
    /// <summary>The level and raft tools set private serialized fields through the serializer,
    /// the same way the inspector does, so the components keep no public setters.</summary>
    public static class Serialized
    {
        static SerializedProperty Find(SerializedObject data, string field) =>
            data.FindProperty(field) ?? throw new InvalidOperationException("No serialized field " + field);

        public static void Set(Object target, string field, float value) => Edit(target, field, p => p.floatValue = value);
        public static void Set(Object target, string field, int value) => Edit(target, field, p => p.intValue = value);
        public static void Set(Object target, string field, bool value) => Edit(target, field, p => p.boolValue = value);
        public static void Set(Object target, string field, Vector3 value) => Edit(target, field, p => p.vector3Value = value);
        public static void Set(Object target, string field, Bounds value) => Edit(target, field, p => p.boundsValue = value);
        public static void Set(Object target, string field, Object value) => Edit(target, field, p => p.objectReferenceValue = value);

        public static void SetList<T>(Object target, string field, IReadOnlyList<T> items) where T : Object =>
            Edit(target, field, list =>
            {
                list.arraySize = items.Count;
                for (var index = 0; index < items.Count; index++)
                    list.GetArrayElementAtIndex(index).objectReferenceValue = items[index];
            });

        static void Edit(Object target, string field, Action<SerializedProperty> change)
        {
            var data = new SerializedObject(target);
            change(Find(data, field));
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
