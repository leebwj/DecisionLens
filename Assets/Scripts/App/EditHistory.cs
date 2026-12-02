using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DecisionLens {

    // undo and redo for edits to the scene: where its objects stand, how they are turned and sized,
    // and the settings on their scripts
    public class EditHistory {

        // everything that can be edited, as it was at one moment
        private class Snapshot {
            public Vector3[] positions;
            public Quaternion[] rotations;
            public Vector3[] scales;
            public object[] settings;
        }

        private readonly List<Transform> transforms = new List<Transform>();
        private readonly List<MonoBehaviour> scripts = new List<MonoBehaviour>();
        private readonly List<FieldInfo> fields = new List<FieldInfo>();

        private readonly Stack<Snapshot> past = new Stack<Snapshot>();
        private readonly Stack<Snapshot> future = new Stack<Snapshot>();
        private Snapshot current;

        public bool CanUndo => past.Count > 0;
        public bool CanRedo => future.Count > 0;

        public EditHistory(IEnumerable<GameObject> sceneObjects) {
            foreach (GameObject sceneObject in sceneObjects) {
                transforms.Add(sceneObject.transform);

                foreach (MonoBehaviour script in sceneObject.GetComponents<MonoBehaviour>()) {
                    foreach (FieldInfo field in ScriptFields.Of(script)) {
                        if (ScriptFields.CanEdit(field)) {
                            scripts.Add(script);
                            fields.Add(field);
                        }
                    }
                }
            }
            current = Take();
        }

        // whatever changed since the last call becomes one step to undo. called while nothing is being dragged,
        // so a whole drag is one step and not one for every frame of it
        public void Commit() {
            Snapshot now = Take();
            if (!Same(now, current)) {
                past.Push(current);
                future.Clear();
                current = now;
            }
        }

        public void Undo() {
            Commit();
            if (CanUndo) {
                future.Push(current);
                current = past.Pop();
                Restore(current);
            }
        }

        public void Redo() {
            Commit();
            if (CanRedo) {
                past.Push(current);
                current = future.Pop();
                Restore(current);
            }
        }

        private Snapshot Take() {
            Snapshot snapshot = new Snapshot {
                positions = new Vector3[transforms.Count],
                rotations = new Quaternion[transforms.Count],
                scales = new Vector3[transforms.Count],
                settings = new object[fields.Count],
            };

            for (int i = 0; i < transforms.Count; i++) {
                snapshot.positions[i] = transforms[i].localPosition;
                snapshot.rotations[i] = transforms[i].localRotation;
                snapshot.scales[i] = transforms[i].localScale;
            }
            for (int i = 0; i < fields.Count; i++) {
                snapshot.settings[i] = fields[i].GetValue(scripts[i]);
            }
            return snapshot;
        }

        private void Restore(Snapshot snapshot) {
            for (int i = 0; i < transforms.Count; i++) {
                transforms[i].localPosition = snapshot.positions[i];
                transforms[i].localRotation = snapshot.rotations[i];
                transforms[i].localScale = snapshot.scales[i];
            }
            for (int i = 0; i < fields.Count; i++) {
                fields[i].SetValue(scripts[i], snapshot.settings[i]);
            }
        }

        private static bool Same(Snapshot a, Snapshot b) {
            for (int i = 0; i < a.positions.Length; i++) {
                if (a.positions[i] != b.positions[i] || a.rotations[i] != b.rotations[i] || a.scales[i] != b.scales[i]) {
                    return false;
                }
            }
            for (int i = 0; i < a.settings.Length; i++) {
                if (!Equals(a.settings[i], b.settings[i])) {
                    return false;
                }
            }
            return true;
        }
    }
}
