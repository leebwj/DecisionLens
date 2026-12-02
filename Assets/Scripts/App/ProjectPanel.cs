using System.Collections.Generic;
using System.IO;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Project tab: the scenes in the build list, shown like scene assets. double click one to open it
    public class ProjectPanel {

        private readonly VisualElement list;
        private readonly List<string> scenes = new List<string>();

        // scene names in build order
        public IReadOnlyList<string> Scenes => scenes;

        public ProjectPanel(VisualElement root, Scene open) {
            list = root.Q("project-scenes");

            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++) {
                scenes.Add(Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)));
                list.Add(Row(i, i == open.buildIndex));
            }
        }

        public void Open(int index) {
            SceneManager.LoadScene(index);
        }

        private VisualElement Row(int index, bool isOpen) {
            VisualElement row = new VisualElement();
            row.AddToClassList("project__asset");
            row.EnableInClassList("project__asset--open", isOpen);

            VisualElement icon = new VisualElement();
            icon.AddToClassList("icon");
            icon.AddToClassList("icon--large");
            icon.AddToClassList("icon--cube-large");
            row.Add(icon);
            row.Add(new Label(scenes[index]));

            row.RegisterCallback<PointerDownEvent>(evt => {
                foreach (VisualElement other in list.Children()) {
                    other.EnableInClassList("project__asset--selected", other == row);
                }
                if (evt.clickCount == 2) {
                    Open(index);
                }
            });
            return row;
        }
    }
}
