using UnityEngine.UIElements;

namespace DecisionLens {

    // the Scene and Game tabs and the row under them: the move, rotate and scale tools, and the 2D and Gizmos switches
    public class SceneToolbar {

        private readonly SceneViewport viewport;
        private readonly DecisionGizmos gizmos;

        // in the order of SceneTool
        private readonly VisualElement[] tools;
        private readonly VisualElement topDown;
        private readonly VisualElement gizmoSwitch;
        private readonly Label sceneMode;
        private readonly Label previewMode;
        private readonly Label sceneTab;
        private readonly Label gameTab;
        private readonly VisualElement toolRow;
        private readonly Label viewTitle;

        public SceneToolbar(VisualElement root, SceneViewport viewport, DecisionGizmos gizmos) {
            this.viewport = viewport;
            this.gizmos = gizmos;

            tools = new[] { root.Q("tool-move"), root.Q("tool-rotate"), root.Q("tool-scale") };
            for (int i = 0; i < tools.Length; i++) {
                SceneTool tool = (SceneTool)i;
                tools[i].RegisterCallback<PointerDownEvent>(evt => Use(tool));
            }

            topDown = root.Q("view-2d");
            topDown.RegisterCallback<PointerDownEvent>(evt => ToggleTopDown());
            gizmoSwitch = root.Q("view-gizmos");
            gizmoSwitch.RegisterCallback<PointerDownEvent>(evt => ToggleGizmos());
            sceneMode = root.Q<Label>("view-mode");
            previewMode = root.Q<Label>("what-if-view-mode");

            sceneTab = root.Q<Label>("tab-scene");
            gameTab = root.Q<Label>("tab-game");
            toolRow = root.Q("scene-tools");
            viewTitle = root.Q<Label>("view-title");
            sceneTab.RegisterCallback<PointerDownEvent>(evt => ShowGameView(false));
            gameTab.RegisterCallback<PointerDownEvent>(evt => ShowGameView(true));
        }

        public bool ShowingGameView => viewport.Game;

        // the Game tab shows what the scene's camera sees and nothing of the editor: no gizmos, no picking, no tools
        public void ShowGameView(bool game) {
            gizmos.InGameView = game;
            viewport.Game = game;
            viewport.Interactive = !game;
            toolRow.SetEnabled(!game);

            sceneTab.EnableInClassList("tab--active", !game);
            gameTab.EnableInClassList("tab--active", game);
            viewTitle.text = game ? "Game View" : "Scene View";
            ShowViewModes();
        }

        public void Use(SceneTool tool) {
            viewport.Tool = tool;
            for (int i = 0; i < tools.Length; i++) {
                tools[i].EnableInClassList("tool--on", i == (int)tool);
            }
        }

        public void ToggleTopDown() {
            viewport.TopDown = !viewport.TopDown;
            topDown.EnableInClassList("tool--on", viewport.TopDown);
            ShowViewModes();
        }

        // the Game tab names its display as in the editor. the What If preview is always a scene view
        private void ShowViewModes() {
            string looking = viewport.TopDown ? "Top · Orthographic" : "Persp";
            sceneMode.text = viewport.Game ? "Display 1" : looking;
            previewMode.text = looking;
        }

        // everything but the selection ring, the lens has a switch for each kind
        public void ToggleGizmos() {
            gizmos.Visible = !gizmos.Visible;
            gizmoSwitch.EnableInClassList("tool--on", gizmos.Visible);
        }
    }
}
