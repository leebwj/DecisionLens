using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DecisionLens {

    // undo and redo for edits to the scene: which objects are in it, where they stand, how they are turned and sized,
    // whether they are active, and the scripts on them, switched on or off and with their settings
    public class EditHistory {

        // everything that can be edited, as it was at one moment
        private class Snapshot {
            public bool[] inScene;
            public Vector3[] positions;
            public Quaternion[] rotations;
            public Vector3[] scales;
            public bool[] active;
            public bool[] enabled;
            public object[] settings;
        }

        // the scene's objects as the app lists them. a deleted object is only taken out of it and switched off,
        // so undo can put it back
        private readonly List<GameObject> scene;

        // every object ever in the scene, in the order the scene lists them
        private readonly List<Transform> transforms = new List<Transform>();
        private readonly List<MonoBehaviour> scripts = new List<MonoBehaviour>();

        // one entry per setting, with the script it is on
        private readonly List<MonoBehaviour> owners = new List<MonoBehaviour>();
        private readonly List<FieldInfo> fields = new List<FieldInfo>();

        private readonly Stack<Snapshot> past = new Stack<Snapshot>();
        private readonly Stack<Snapshot> future = new Stack<Snapshot>();
        private Snapshot current;

        // the scene and both stacks as they were at Mark, top of each stack first
        private Snapshot marked;
        private Snapshot[] markedPast;
        private Snapshot[] markedFuture;

        public bool CanUndo => past.Count > 0;
        public bool CanRedo => future.Count > 0;

        public EditHistory(List<GameObject> scene) {
            this.scene = scene;
            foreach (GameObject sceneObject in scene) {
                Track(sceneObject);
            }
            current = Take();
        }

        // for an object added to the scene later. objects are only ever added here, so an older snapshot is just
        // shorter, and an object it doesn't reach counts as not in the scene: undoing the step that made it takes it out
        public void Track(GameObject sceneObject) {
            transforms.Add(sceneObject.transform);
            foreach (MonoBehaviour script in sceneObject.GetComponents<MonoBehaviour>()) {
                Track(script);
            }
        }

        // for a script added later, which an older snapshot counts as switched off in the same way
        public void Track(MonoBehaviour script) {
            scripts.Add(script);
            foreach (FieldInfo field in ScriptFields.Of(script)) {
                if (ScriptFields.CanEdit(field)) {
                    owners.Add(script);
                    fields.Add(field);
                }
            }
        }

        // whatever changed since the last call becomes one step to undo. called while nothing is being dragged,
        // so a whole drag is one step and not one for every frame of it
        public void Commit() {
            Snapshot now = Take();
            if (!Same(now, current)) {
                past.Push(current);
                future.Clear();
            }
            current = now;
        }

        // remembers the scene and its undo steps as they are now, like the editor does when Play is pressed
        public void Mark() {
            Commit();
            marked = current;
            markedPast = past.ToArray();
            markedFuture = future.ToArray();
        }

        // puts the scene back as it was at Mark and forgets every step taken since, so undo can't bring them back
        public void ReturnToMark() {
            current = marked;
            Restore(current);
            Refill(past, markedPast);
            Refill(future, markedFuture);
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
                inScene = new bool[transforms.Count],
                positions = new Vector3[transforms.Count],
                rotations = new Quaternion[transforms.Count],
                scales = new Vector3[transforms.Count],
                active = new bool[transforms.Count],
                enabled = new bool[scripts.Count],
                settings = new object[fields.Count],
            };

            for (int i = 0; i < transforms.Count; i++) {
                snapshot.inScene[i] = scene.Contains(transforms[i].gameObject);
                snapshot.positions[i] = transforms[i].localPosition;
                snapshot.rotations[i] = transforms[i].localRotation;
                snapshot.scales[i] = transforms[i].localScale;
                snapshot.active[i] = transforms[i].gameObject.activeSelf;
            }
            for (int i = 0; i < scripts.Count; i++) {
                snapshot.enabled[i] = scripts[i].enabled;
            }
            for (int i = 0; i < fields.Count; i++) {
                snapshot.settings[i] = fields[i].GetValue(owners[i]);
            }
            return snapshot;
        }

        private void Restore(Snapshot snapshot) {
            scene.Clear();
            for (int i = 0; i < transforms.Count; i++) {
                if (!InScene(snapshot, i)) {
                    transforms[i].gameObject.SetActive(false);
                    continue;
                }

                scene.Add(transforms[i].gameObject);
                transforms[i].localPosition = snapshot.positions[i];
                transforms[i].localRotation = snapshot.rotations[i];
                transforms[i].localScale = snapshot.scales[i];
                transforms[i].gameObject.SetActive(snapshot.active[i]);
            }
            for (int i = 0; i < scripts.Count; i++) {
                scripts[i].enabled = i < snapshot.enabled.Length && snapshot.enabled[i];
            }
            for (int i = 0; i < snapshot.settings.Length; i++) {
                fields[i].SetValue(owners[i], snapshot.settings[i]);
            }
        }

        // an object a snapshot doesn't reach was made after it
        private static bool InScene(Snapshot snapshot, int index) {
            return index < snapshot.inScene.Length && snapshot.inScene[index];
        }

        // a stack's array lists it top first, so it is pushed back from the far end
        private static void Refill(Stack<Snapshot> stack, Snapshot[] from) {
            stack.Clear();
            for (int i = from.Length - 1; i >= 0; i--) {
                stack.Push(from[i]);
            }
        }

        // an object out of the scene in both has nothing else about it that counts
        private static bool Same(Snapshot a, Snapshot b) {
            for (int i = 0; i < Mathf.Max(a.inScene.Length, b.inScene.Length); i++) {
                bool inScene = InScene(a, i);
                if (inScene != InScene(b, i)) {
                    return false;
                }
                if (inScene && (a.positions[i] != b.positions[i] || a.rotations[i] != b.rotations[i] || a.scales[i] != b.scales[i]
                    || a.active[i] != b.active[i])) {
                    return false;
                }
            }
            for (int i = 0; i < Mathf.Max(a.enabled.Length, b.enabled.Length); i++) {
                if ((i < a.enabled.Length && a.enabled[i]) != (i < b.enabled.Length && b.enabled[i])) {
                    return false;
                }
            }
            for (int i = 0; i < Mathf.Min(a.settings.Length, b.settings.Length); i++) {
                if (!Equals(a.settings[i], b.settings[i])) {
                    return false;
                }
            }
            return true;
        }
    }
}
