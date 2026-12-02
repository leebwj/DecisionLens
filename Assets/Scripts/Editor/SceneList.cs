using System.Collections.Generic;
using UnityEditor;

namespace DecisionLens {

    // keeps every scene in Assets/Scenes in the build list, so the Project tab can open it,
    // and a new scene only has to be saved into that folder
    [InitializeOnLoad]
    public static class SceneList {

        private const string FOLDER = "Assets/Scenes";

        static SceneList() {
            EditorApplication.projectChanged += AddMissingScenes;
            // not straight away, the asset database isn't ready while scripts are still loading
            EditorApplication.delayCall += AddMissingScenes;
        }

        private static void AddMissingScenes() {
            List<EditorBuildSettingsScene> listed = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int before = listed.Count;

            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { FOLDER })) {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!listed.Exists(scene => scene.path == path)) {
                    listed.Add(new EditorBuildSettingsScene(path, true));
                }
            }

            if (listed.Count != before) {
                EditorBuildSettings.scenes = listed.ToArray();
            }
        }
    }
}
