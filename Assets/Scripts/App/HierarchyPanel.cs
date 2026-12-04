using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the list of scene objects on the left, under a row for the scene that folds them away.
    // the box above it filters by name, or by component with "t:" as in the editor
    public class HierarchyPanel {

        private const string BY_TYPE = "t:";

        private readonly Label sceneName;
        private readonly VisualElement rows;
        private readonly TextField search;
        private readonly VisualElement clear;

        // the scene's objects, which can be added to and taken from at any time
        private IReadOnlyList<GameObject> objects;
        private GameObject selected;

        // null for the empty space under the rows, which clears the selection as in the editor
        public event Action<GameObject> Clicked;

        // after Clicked, for the second press of a double click
        public event Action<GameObject> DoubleClicked;

        public HierarchyPanel(VisualElement root) {
            sceneName = root.Q<Label>("scene-name");
            rows = root.Q("hierarchy-rows");
            rows.RegisterCallback<PointerDownEvent>(evt => {
                if (evt.target == rows) {
                    Clicked?.Invoke(null);
                }
            });

            VisualElement sceneRow = root.Q("scene-row");
            sceneRow.RegisterCallback<PointerDownEvent>(evt => {
                rows.ToggleInClassList("is-hidden");
                sceneRow.ToggleInClassList("hierarchy__scene--folded");
            });

            search = root.Q<TextField>("hierarchy-search");
            search.RegisterValueChangedCallback(evt => Filter());
            clear = root.Q("hierarchy-search-clear");
            clear.RegisterCallback<PointerDownEvent>(evt => Search(""));
        }

        public void Show(string scene, IReadOnlyList<GameObject> objects) {
            sceneName.text = scene;
            this.objects = objects;
            Rebuild();
        }

        public void SetSelected(GameObject selected) {
            this.selected = selected;
            foreach (VisualElement row in rows.Children()) {
                row.EnableInClassList("hierarchy__row--selected", row.userData == (object)selected);
            }
        }

        public void Search(string text) {
            search.value = text;
        }

        // every frame: the rows follow objects added and deleted, and inactive objects are greyed out, as in the editor
        public void Refresh() {
            if (!RowsMatchObjects()) {
                Rebuild();
            }
            foreach (VisualElement row in rows.Children()) {
                row.EnableInClassList("hierarchy__row--inactive", !((GameObject)row.userData).activeSelf);
            }
        }

        private void Rebuild() {
            rows.Clear();
            foreach (GameObject sceneObject in objects) {
                VisualElement row = new VisualElement();
                row.userData = sceneObject;
                row.AddToClassList("hierarchy__row");
                row.RegisterCallback<PointerDownEvent>(evt => {
                    Clicked?.Invoke(sceneObject);
                    if (evt.clickCount == 2) {
                        DoubleClicked?.Invoke(sceneObject);
                    }
                });

                VisualElement icon = new VisualElement();
                icon.AddToClassList("icon");
                icon.AddToClassList(IconFor(sceneObject));
                row.Add(icon);

                row.Add(new Label(sceneObject.name));
                rows.Add(row);
            }
            Filter();
            SetSelected(selected);
        }

        private bool RowsMatchObjects() {
            if (rows.childCount != objects.Count) {
                return false;
            }
            for (int i = 0; i < objects.Count; i++) {
                if (rows[i].userData != (object)objects[i]) {
                    return false;
                }
            }
            return true;
        }

        private void Filter() {
            string text = search.value.Trim();
            clear.EnableInClassList("is-hidden", text.Length == 0);
            foreach (VisualElement row in rows.Children()) {
                row.EnableInClassList("is-hidden", !Matches((GameObject)row.userData, text));
            }
        }

        private static bool Matches(GameObject sceneObject, string text) {
            if (!text.StartsWith(BY_TYPE, StringComparison.OrdinalIgnoreCase)) {
                return sceneObject.name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            string type = text.Substring(BY_TYPE.Length).Trim();
            if (type.Length == 0) {
                return true;
            }
            foreach (Component component in sceneObject.GetComponentsInChildren<Component>(true)) {
                if (component != null && component.GetType().Name.Equals(type, StringComparison.OrdinalIgnoreCase)) {
                    return true;
                }
            }
            return false;
        }

        private static string IconFor(GameObject sceneObject) {
            if (sceneObject.GetComponent<Camera>() != null) {
                return "icon--camera";
            }
            if (sceneObject.GetComponent<Light>() != null) {
                return "icon--sun";
            }
            return "icon--cube";
        }
    }
}
