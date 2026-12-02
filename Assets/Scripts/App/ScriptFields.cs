using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DecisionLens {

    // the fields of a script that Unity's own Inspector would list, found the way it finds them
    public static class ScriptFields {

        // public fields and private ones marked SerializeField. none for Unity's own scripts,
        // whose Inspectors are custom made and not a list of fields
        public static List<FieldInfo> Of(MonoBehaviour script) {
            List<FieldInfo> fields = new List<FieldInfo>();
            Type type = script.GetType();
            if (type.Namespace != null && type.Namespace.StartsWith("Unity")) {
                return fields;
            }

            BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in type.GetFields(all)) {
                bool listed = field.IsPublic || field.IsDefined(typeof(SerializeField));
                if (listed && !field.IsNotSerialized && !field.IsDefined(typeof(HideInInspector))) {
                    fields.Add(field);
                }
            }
            return fields;
        }

        // numbers, text and ticks can be changed in place, anything else is only shown
        public static bool CanEdit(FieldInfo field) {
            Type type = field.FieldType;
            return type == typeof(float) || type == typeof(int) || type == typeof(bool) || type == typeof(string);
        }

        // a number stays at or above its Min attribute, as it would in the Inspector
        public static void Set(MonoBehaviour script, FieldInfo field, object value) {
            MinAttribute least = field.GetCustomAttribute<MinAttribute>();
            if (least != null && value is float number) {
                value = Mathf.Max(least.min, number);
            } else if (least != null && value is int whole) {
                value = Mathf.Max(Mathf.CeilToInt(least.min), whole);
            }
            field.SetValue(script, value);
        }
    }
}
