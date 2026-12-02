using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DecisionLens {

    // a copy of the scene to try changes on. it stands in the same place as the real thing but on a layer of its own,
    // so only a camera showing that layer sees it and the scene itself is never touched until Apply
    public class WhatIfScene {

        // the last layer, which this project leaves unnamed
        public const int LAYER = 31;

        private readonly List<GameObject> originals = new List<GameObject>();
        private readonly List<GameObject> copies = new List<GameObject>();

        public IReadOnlyList<GameObject> Copies => copies;

        // the ones in play in the copy right now
        public List<DecisionCandidate> Candidates => Roles.InPlay<DecisionCandidate>(copies);
        public List<SightObstacle> Obstacles => Roles.InPlay<SightObstacle>(copies);

        public WhatIfScene(IEnumerable<GameObject> sceneObjects) {
            foreach (GameObject original in sceneObjects) {
                // cameras and lights already reach every layer, a second one would light the copy twice
                if (original.GetComponentInChildren<Camera>() != null || original.GetComponentInChildren<Light>() != null) {
                    continue;
                }

                GameObject copy = Object.Instantiate(original);
                copy.name = original.name;
                foreach (Transform part in copy.GetComponentsInChildren<Transform>(true)) {
                    part.gameObject.layer = LAYER;
                }

                originals.Add(original);
                copies.Add(copy);
            }
        }

        public GameObject CopyOf(GameObject original) {
            return copies[originals.IndexOf(original)];
        }

        // the copy's own one of a script in the scene
        public T CopyOf<T>(T original) where T : Component {
            foreach ((T from, T to) in Pairs<T>()) {
                if (from == original) {
                    return to;
                }
            }
            return null;
        }

        // what the copy has different from the scene: settings first, then what is active and where things stand
        public List<Change> Edits() {
            List<Change> edits = new List<Change>();

            foreach ((DecisionMaker original, DecisionMaker copy) in Pairs<DecisionMaker>()) {
                if (!Mathf.Approximately(original.DetectionRadius, copy.DetectionRadius)) {
                    string before = Number(original.DetectionRadius, "0.##");
                    string after = Number(copy.DetectionRadius, "0.##");
                    edits.Add(new Change($"{copy.name} · Detection Radius", before, after));
                }
            }
            foreach ((DecisionCandidate original, DecisionCandidate copy) in Pairs<DecisionCandidate>()) {
                if (original.Priority != copy.Priority) {
                    edits.Add(new Change($"{copy.name} · Priority", original.Priority.ToString(), copy.Priority.ToString()));
                }
            }
            for (int i = 0; i < copies.Count; i++) {
                if (originals[i].activeSelf != copies[i].activeSelf) {
                    edits.Add(new Change($"{copies[i].name} · Active", YesOrNo(originals[i].activeSelf), YesOrNo(copies[i].activeSelf)));
                }
            }
            for (int i = 0; i < copies.Count; i++) {
                Transform original = originals[i].transform;
                Transform copy = copies[i].transform;
                AddIfDifferent(edits, $"{copy.name} · Position", original.position, copy.position);
                AddIfDifferent(edits, $"{copy.name} · Rotation", Angles.Signed(original.eulerAngles), Angles.Signed(copy.eulerAngles));
                AddIfDifferent(edits, $"{copy.name} · Scale", original.localScale, copy.localScale);
            }
            return edits;
        }

        // makes the scene the same as the copy
        public void Apply() {
            foreach ((DecisionMaker original, DecisionMaker copy) in Pairs<DecisionMaker>()) {
                original.DetectionRadius = copy.DetectionRadius;
            }
            foreach ((DecisionCandidate original, DecisionCandidate copy) in Pairs<DecisionCandidate>()) {
                original.Priority = copy.Priority;
            }
            for (int i = 0; i < copies.Count; i++) {
                originals[i].transform.SetPositionAndRotation(copies[i].transform.position, copies[i].transform.rotation);
                originals[i].transform.localScale = copies[i].transform.localScale;
                originals[i].SetActive(copies[i].activeSelf);
            }
        }

        public void Close() {
            foreach (GameObject copy in copies) {
                Object.Destroy(copy);
            }
        }

        // every component of one type in the scene, paired with its copy. inactive ones too, so the two always line up
        private IEnumerable<(T original, T copy)> Pairs<T>() where T : Component {
            for (int i = 0; i < copies.Count; i++) {
                T[] from = originals[i].GetComponentsInChildren<T>(true);
                T[] to = copies[i].GetComponentsInChildren<T>(true);
                for (int j = 0; j < from.Length; j++) {
                    yield return (from[j], to[j]);
                }
            }
        }

        private static string YesOrNo(bool value) {
            return value ? "Yes" : "No";
        }

        private static void AddIfDifferent(List<Change> edits, string name, Vector3 before, Vector3 after) {
            string from = DifferentAxes(before, after);
            if (from.Length > 0) {
                edits.Add(new Change(name, from, DifferentAxes(after, before)));
            }
        }

        // "X 4.0" or "X 4.0  Z 2.5": the axes that read differently, with the first one's values
        private static string DifferentAxes(Vector3 values, Vector3 others) {
            List<string> axes = new List<string>();
            for (int axis = 0; axis < 3; axis++) {
                string value = Tenths(values[axis]);
                if (value != Tenths(others[axis])) {
                    axes.Add($"{"XYZ"[axis]} {value}");
                }
            }
            return string.Join("  ", axes);
        }

        // adding zero turns a rounded -0 into 0, which would print as "-0.0"
        private static string Tenths(float value) {
            return Number(Mathf.Round(value * 10f) / 10f + 0f, "0.0");
        }

        private static string Number(float value, string format) {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
