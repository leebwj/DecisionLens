using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the list of scene objects on the left, under a row for the scene that folds them away
    public class HierarchyPanel {

        private readonly Label sceneName;
        private readonly VisualElement rows;

        public event Action<GameObject> Clicked;

        public HierarchyPanel(VisualElement root) {
            sceneName = root.Q<Label>("scene-name");
            rows = root.Q("hierarchy-rows");

            VisualElement sceneRow = root.Q("scene-row");
            sceneRow.RegisterCallback<PointerDownEvent>(evt => {
                rows.ToggleInClassList("is-hidden");
                sceneRow.ToggleInClassList("hierarchy__scene--folded");
            });
        }

        public void Show(string scene, IReadOnlyList<GameObject> objects) {
            sceneName.text = scene;
            rows.Clear();

            foreach (GameObject sceneObject in objects) {
                VisualElement row = new VisualElement();
                row.userData = sceneObject;
                row.AddToClassList("hierarchy__row");
                row.RegisterCallback<PointerDownEvent>(evt => Clicked?.Invoke(sceneObject));

                VisualElement icon = new VisualElement();
                icon.AddToClassList("icon");
                icon.AddToClassList(IconFor(sceneObject));
                row.Add(icon);

                row.Add(new Label(sceneObject.name));
                rows.Add(row);
            }
        }

        public void SetSelected(GameObject selected) {
            foreach (VisualElement row in rows.Children()) {
                row.EnableInClassList("hierarchy__row--selected", row.userData == (object)selected);
            }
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
