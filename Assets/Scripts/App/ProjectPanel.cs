using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Project tab: folders on the left, what is in the open one beside them.
    // scenes come from the build list and open with a double click, scripts are the ones the open scene uses
    public class ProjectPanel {

        private enum Folder {
            Favorites,
            Assets,
            Scenes,
            Scripts,
        }

        // in the order of Folder
        private static readonly string[] PATHS = { "Favorites  /  All", "Assets", "Assets  /  Scenes", "Assets  /  Scripts" };

        private readonly VisualElement[] folders;
        private readonly Label path;
        private readonly VisualElement folderTiles;
        private readonly VisualElement sceneTiles;
        private readonly VisualElement scriptTiles;
        private readonly List<string> scenes = new List<string>();

        // a script double clicked, by its name
        public event Action<string> ScriptOpened;

        // scene names in build order
        public IReadOnlyList<string> Scenes => scenes;

        public ProjectPanel(VisualElement root, Scene open, IEnumerable<GameObject> sceneObjects) {
            folders = new[] { root.Q("folder-favorites"), root.Q("folder-assets"), root.Q("folder-scenes"), root.Q("folder-scripts") };
            path = root.Q<Label>("project-path");
            folderTiles = root.Q("project-folders");
            sceneTiles = root.Q("project-scenes");
            scriptTiles = root.Q("project-scripts");

            for (int i = 0; i < folders.Length; i++) {
                Folder folder = (Folder)i;
                folders[i].RegisterCallback<PointerDownEvent>(evt => Show(folder));
            }

            folderTiles.Add(Tile("Scenes", "icon icon--large icon--folder", () => Show(Folder.Scenes)));
            folderTiles.Add(Tile("Scripts", "icon icon--large icon--folder", () => Show(Folder.Scripts)));

            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++) {
                int index = i;
                scenes.Add(Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)));

                // like Open in the File menu, the open scene doesn't reload, which would throw away its edits
                bool isOpen = i == open.buildIndex;
                VisualElement tile = Tile(scenes[i], "icon icon--large icon--cube-large", isOpen ? null : () => Open(index));
                tile.EnableInClassList("project__asset--open", isOpen);
                sceneTiles.Add(tile);
            }

            foreach (string script in ScriptsOn(sceneObjects)) {
                VisualElement tile = Tile(script, "project__script", () => ScriptOpened?.Invoke(script));
                tile.Q(className: "project__script").Add(new Label("C#"));
                scriptTiles.Add(tile);
            }
        }

        public void Open(int index) {
            SceneManager.LoadScene(index);
        }

        private void Show(Folder folder) {
            for (int i = 0; i < folders.Length; i++) {
                folders[i].EnableInClassList("project__folder--open", i == (int)folder);
            }
            path.text = PATHS[(int)folder];

            // Favorites lists every asset, wherever it is kept
            folderTiles.EnableInClassList("is-hidden", folder != Folder.Assets);
            sceneTiles.EnableInClassList("is-hidden", folder != Folder.Scenes && folder != Folder.Favorites);
            scriptTiles.EnableInClassList("is-hidden", folder != Folder.Scripts && folder != Folder.Favorites);
        }

        // an asset with its picture and name. one press selects it, a double click opens it unless open is null
        private VisualElement Tile(string name, string pictureClasses, Action open) {
            VisualElement tile = new VisualElement();
            tile.AddToClassList("project__asset");
            tile.Add(LensRow.Styled(new VisualElement(), pictureClasses));
            tile.Add(LensRow.Styled(new Label(name), "project__name"));

            tile.RegisterCallback<PointerDownEvent>(evt => {
                foreach (VisualElement list in new[] { folderTiles, sceneTiles, scriptTiles }) {
                    foreach (VisualElement other in list.Children()) {
                        other.EnableInClassList("project__asset--selected", other == tile);
                    }
                }
                if (evt.clickCount == 2) {
                    open?.Invoke();
                }
            });
            return tile;
        }

        // this project's own scripts on the scene's objects, by name. the three roles are always listed,
        // as any object can be given one
        private static SortedSet<string> ScriptsOn(IEnumerable<GameObject> sceneObjects) {
            SortedSet<string> scripts = new SortedSet<string>(StringComparer.Ordinal) {
                nameof(DecisionMaker), nameof(DecisionCandidate), nameof(SightObstacle),
            };
            foreach (GameObject sceneObject in sceneObjects) {
                foreach (MonoBehaviour script in sceneObject.GetComponentsInChildren<MonoBehaviour>(true)) {
                    if (script != null && script.GetType().Namespace == typeof(ProjectPanel).Namespace) {
                        scripts.Add(script.GetType().Name);
                    }
                }
            }
            return scripts;
        }
    }
}
