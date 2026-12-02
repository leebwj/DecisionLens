using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // ties the panels, the scene views and the gizmos together, and has every decision maker decide each frame
    [RequireComponent(typeof(UIDocument))]
    public class LensApp : MonoBehaviour {

        private const string ABOUT = "Decision Lens shows why a decision maker picked its target. "
            + "Select one, then press What If to try changes without touching the scene.";

        [SerializeField] private Camera sceneCamera;
        [SerializeField] private DecisionGizmos gizmos;

        private VisualElement root;
        private HierarchyPanel hierarchy;
        private InspectorPanel inspector;
        private DecisionPanel decisionPanel;
        private ConsolePanel console;
        private ProjectPanel project;
        private Tabs sideTabs;
        private Tabs bottomTabs;
        private TargetBar targetBar;
        private SceneToolbar toolbar;
        private PlayControls play;
        private WhatIfMode whatIf;
        private EditHistory history;

        private List<GameObject> sceneObjects;
        private List<DecisionMaker> makers;
        private List<DecisionCandidate> candidates;
        private List<SightObstacle> obstacles;

        // who each decision maker was targeting last frame, to log when it changes
        private readonly Dictionary<DecisionMaker, DecisionCandidate> lastTargets = new Dictionary<DecisionMaker, DecisionCandidate>();

        public GameObject Selected { get; private set; }

        // one per decision maker, remade every frame
        public List<Decision> Decisions { get; } = new List<Decision>();

        void Start() {
            root = GetComponent<UIDocument>().rootVisualElement;
            sceneObjects = SceneObjects();
            makers = FindInScene<DecisionMaker>();
            candidates = FindInScene<DecisionCandidate>();
            obstacles = FindInScene<SightObstacle>();

            hierarchy = new HierarchyPanel(root);
            hierarchy.Show(gameObject.scene.name, sceneObjects);
            hierarchy.Clicked += Select;

            inspector = new InspectorPanel(root);
            console = new ConsolePanel(root);
            project = new ProjectPanel(root, gameObject.scene);
            decisionPanel = new DecisionPanel(root);
            decisionPanel.WhatIfClicked += subject => whatIf.Open(subject.GetComponent<DecisionMaker>(), sceneObjects);

            sideTabs = new Tabs(
                new[] { root.Q<Label>("tab-inspector"), root.Q<Label>("tab-lens") },
                new[] { root.Q("inspector"), root.Q("lens") });
            bottomTabs = new Tabs(
                new[] { root.Q<Label>("tab-project"), root.Q<Label>("tab-console") },
                new[] { root.Q("project"), root.Q("console") });

            targetBar = new TargetBar(root.Q("target-strip"));
            SceneViewport viewport = new SceneViewport(root.Q("viewport"), sceneCamera);
            viewport.Clicked += Select;
            whatIf = new WhatIfMode(root, viewport, gizmos, targetBar);
            whatIf.Applied += () => console.Log($"Applied the What If for {whatIf.Subject.name} to the scene.");

            toolbar = new SceneToolbar(root, viewport, gizmos);
            play = new PlayControls(root);
            history = new EditHistory(sceneObjects);
            root.Q<Toggle>("gizmo-radius").RegisterValueChangedCallback(evt => gizmos.ShowRadius = evt.newValue);
            root.Q<Toggle>("gizmo-sight").RegisterValueChangedCallback(evt => gizmos.ShowSightLines = evt.newValue);

            AddMenus();
        }

        // null clears the selection
        public void Select(GameObject target) {
            Selected = target;
            hierarchy.SetSelected(target);
        }

        // LateUpdate so anything moved this frame is judged where it ended up
        void LateUpdate() {
            play.Update();

            // a drag holds the pointer until it is let go, and only then becomes one step to undo
            if (root.panel.GetCapturingElement(PointerId.mousePointerId) == null) {
                history.Commit();
            }

            Decisions.Clear();
            foreach (DecisionMaker maker in makers) {
                Decision decision = maker.Decide(candidates, obstacles);
                Decisions.Add(decision);
                LogIfTargetChanged(decision);

                if (maker.TryGetComponent(out StateByTarget states)) {
                    states.React(decision);
                }
            }

            inspector.Show(Selected);
            decisionPanel.Show(Selected, Decisions);
            gizmos.Draw(Selected, Decisions);

            // What If keeps both target bars on its own decision maker, whatever is selected meanwhile
            if (whatIf.IsOpen) {
                whatIf.Update(Decisions.Find(d => d.maker == whatIf.Subject));
            } else {
                targetBar.Show(Explanation.Targets(Decisions, Selected));
            }
        }

        private void LogIfTargetChanged(Decision decision) {
            DecisionCandidate target = decision.target?.candidate;
            bool seenBefore = lastTargets.TryGetValue(decision.maker, out DecisionCandidate last);
            if (seenBefore && last == target) {
                return;
            }
            lastTargets[decision.maker] = target;

            string now = target != null ? target.name : "nothing";
            string before = last != null ? last.name : "nothing";
            console.Log(seenBefore
                ? $"{decision.maker.name} now targets {now} instead of {before}."
                : $"{decision.maker.name} targets {now}.");
        }

        private void AddMenus() {
            MenuBar menus = new MenuBar(root.Q("app"));

            for (int i = 0; i < project.Scenes.Count; i++) {
                int index = i;
                menus.Add("File", "Open " + project.Scenes[i], null, () => project.Open(index), () => index != gameObject.scene.buildIndex);
            }
            menus.AddSeparator("File");
            menus.Add("File", "Exit", null, Application.Quit);

            menus.Add("Edit", "Undo", "Ctrl+Z", history.Undo, () => history.CanUndo);
            menus.Add("Edit", "Redo", "Ctrl+Y", history.Redo, () => history.CanRedo);
            menus.AddSeparator("Edit");
            menus.Add("Edit", "Play", "Ctrl+P", play.TogglePlay);
            menus.Add("Edit", "Pause", "Ctrl+Shift+P", play.TogglePause);
            menus.Add("Edit", "Step", "Ctrl+Alt+P", play.Step, () => play.Playing);

            // the editor's own entries, which have nothing to do here
            menus.Add("Assets", "Create");
            menus.Add("Assets", "Import New Asset...");
            menus.Add("GameObject", "Create Empty", "Ctrl+Shift+N");
            menus.Add("GameObject", "3D Object");
            menus.Add("Component", "Add...", "Ctrl+Shift+A");

            menus.Add("Window", "Inspector", null, () => sideTabs.Open(0));
            menus.Add("Window", "Decision Lens", null, () => sideTabs.Open(1));
            menus.AddSeparator("Window");
            menus.Add("Window", "Project", null, () => bottomTabs.Open(0));
            menus.Add("Window", "Console", null, () => bottomTabs.Open(1));

            menus.Add("Help", "About Decision Lens", null, () => {
                bottomTabs.Open(1);
                console.Log(ABOUT);
            });

            menus.AddShortcut("W", () => toolbar.Use(SceneTool.Move));
            menus.AddShortcut("E", () => toolbar.Use(SceneTool.Rotate));
            menus.AddShortcut("R", () => toolbar.Use(SceneTool.Scale));
            menus.AddShortcut("2", toolbar.ToggleTopDown);
            menus.AddShortcut("Ctrl+Shift+Z", history.Redo);
        }

        // everything in the scene except this app object
        private List<GameObject> SceneObjects() {
            List<GameObject> objects = new List<GameObject>(gameObject.scene.GetRootGameObjects());
            objects.Remove(gameObject);
            return objects;
        }

        // in hierarchy order, which FindObjectsByType doesn't promise
        private List<T> FindInScene<T>() where T : Component {
            List<T> found = new List<T>();
            foreach (GameObject sceneObject in gameObject.scene.GetRootGameObjects()) {
                found.AddRange(sceneObject.GetComponentsInChildren<T>());
            }
            return found;
        }
    }
}
