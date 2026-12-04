using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // ties the panels, the scene views and the gizmos together, and has every decision maker decide each frame
    [RequireComponent(typeof(UIDocument))]
    public class LensApp : MonoBehaviour {

        private const string ABOUT = "Decision Lens shows why a decision maker picked its target. "
            + "Select one, then press What If to try changes without touching the scene.";
        private const string VIEW_CONTROLS = "Scene view: scroll to zoom, drag with the right button or Alt to orbit, "
            + "with the middle button or Ctrl+Alt to pan. F puts the selection in the middle, or resets the view with nothing selected.";

        [SerializeField] private Camera sceneCamera;
        [SerializeField] private DecisionGizmos gizmos;

        // for objects made from the GameObject menu, as the built-in default material doesn't draw in this pipeline
        [SerializeField] private Material newObjectMaterial;

        private VisualElement root;
        private HierarchyPanel hierarchy;
        private InspectorPanel inspector;
        private DecisionPanel decisionPanel;
        private ConsolePanel console;
        private ProjectPanel project;
        private Tabs sideTabs;
        private Tabs bottomTabs;
        private TargetBar targetBar;
        private SceneViewport viewport;
        private SceneToolbar toolbar;
        private PlayControls play;
        private WhatIfMode whatIf;
        private EditHistory history;

        private List<GameObject> sceneObjects;

        // whether the Game tab was open when Play was pressed, which Stop goes back to
        private bool gameViewBeforePlay;

        // who each decision maker was targeting last frame, to log when it changes
        private readonly Dictionary<DecisionMaker, DecisionCandidate> lastTargets = new Dictionary<DecisionMaker, DecisionCandidate>();

        public GameObject Selected { get; private set; }

        // one per decision maker, remade every frame
        public List<Decision> Decisions { get; } = new List<Decision>();

        void Start() {
            root = GetComponent<UIDocument>().rootVisualElement;
            sceneObjects = SceneObjects();

            hierarchy = new HierarchyPanel(root);
            hierarchy.Show(gameObject.scene.name, sceneObjects);
            hierarchy.Clicked += Select;
            hierarchy.DoubleClicked += thing => viewport.Frame(thing);

            console = new ConsolePanel(root);
            console.Clicked += Select;
            inspector = new InspectorPanel(root);
            inspector.ActiveChanged += (thing, active) =>
                console.Log(active ? $"{thing.name} is active again." : $"{thing.name} is now inactive.", thing);
            project = new ProjectPanel(root, gameObject.scene, sceneObjects);
            project.ScriptOpened += script => hierarchy.Search("t:" + script);
            decisionPanel = new DecisionPanel(root);
            decisionPanel.WhatIfClicked += subject => whatIf.Open(subject.GetComponent<DecisionMaker>(), sceneObjects);
            decisionPanel.RoleChanged += SetRole;
            decisionPanel.Picked += Select;

            sideTabs = new Tabs(
                new[] { root.Q<Label>("tab-inspector"), root.Q<Label>("tab-lens") },
                new[] { root.Q("inspector"), root.Q("lens") });
            bottomTabs = new Tabs(
                new[] { root.Q<Label>("tab-project"), root.Q<Label>("tab-console") },
                new[] { root.Q("project"), root.Q("console") });
            new BottomPanel(root);

            targetBar = new TargetBar(root.Q("target-strip"));
            viewport = new SceneViewport(root.Q("viewport"), sceneCamera, transform);
            viewport.Clicked += Select;
            whatIf = new WhatIfMode(root, viewport, gizmos, targetBar);
            whatIf.Applied += () => console.Log($"Applied the What If for {whatIf.Subject.name} to the scene.");

            toolbar = new SceneToolbar(root, viewport, gizmos);
            play = new PlayControls(root);
            history = new EditHistory(sceneObjects);
            play.Started += StartPlaying;
            play.Stopped += StopPlaying;
            root.Q<Toggle>("gizmo-radius").RegisterValueChangedCallback(evt => gizmos.ShowRadius = evt.newValue);
            root.Q<Toggle>("gizmo-sight").RegisterValueChangedCallback(evt => gizmos.ShowSightLines = evt.newValue);

            AddMenus();
        }

        // null clears the selection. a console line can still name an object that has since been deleted
        public void Select(GameObject target) {
            if (target != null && !sceneObjects.Contains(target)) {
                return;
            }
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

            // found again every frame, as roles and whole objects can be switched on and off at any time
            List<DecisionMaker> makers = Roles.InPlay<DecisionMaker>(sceneObjects);
            List<DecisionCandidate> candidates = Roles.InPlay<DecisionCandidate>(sceneObjects);
            List<SightObstacle> obstacles = Roles.InPlay<SightObstacle>(sceneObjects);

            Decisions.Clear();
            foreach (DecisionMaker maker in makers) {
                Decision decision = maker.Decide(candidates, obstacles);
                Decisions.Add(decision);
                LogIfTargetChanged(decision);

                // one given a role from the lens has no state machine yet
                if (!maker.TryGetComponent(out StateByTarget states)) {
                    states = maker.gameObject.AddComponent<StateByTarget>();
                }
                states.React(decision);
            }
            ForgetTargetsOfOthers(makers);

            // undo can take out an object made since
            if (Selected != null && !sceneObjects.Contains(Selected)) {
                Select(null);
            }
            hierarchy.Refresh();
            inspector.Show(Selected);
            decisionPanel.Show(Selected, Decisions);
            console.Update();
            viewport.Update();

            if (!whatIf.IsOpen) {
                gizmos.Draw(Selected, Decisions);
                targetBar.Show(Explanation.Targets(Decisions, Selected));
                return;
            }

            // What If keeps both views and both target cards on its own decision maker, whatever is selected meanwhile,
            // so the scene view draws exactly what the preview draws for its copy.
            // it has nothing to compare with once that decision maker stops deciding
            Decision original = Decisions.Find(d => d.maker == whatIf.Subject);
            if (original != null) {
                gizmos.Draw(whatIf.Subject.gameObject, new List<Decision> { original });
                whatIf.Update(original);
            } else {
                console.Log($"Closed the What If, as {whatIf.Subject.name} is no longer deciding.", whatIf.Subject.gameObject);
                whatIf.Cancel();
            }
        }

        private void LogIfTargetChanged(Decision decision) {
            DecisionCandidate target = decision.target?.candidate;
            bool seenBefore = lastTargets.TryGetValue(decision.maker, out DecisionCandidate last);
            if (seenBefore && last == target) {
                return;
            }
            lastTargets[decision.maker] = target;
            console.Log(Explanation.TargetChange(decision, last, seenBefore), decision.maker.gameObject);
        }

        // so one that stops deciding and starts again is logged like a new one
        private void ForgetTargetsOfOthers(List<DecisionMaker> makers) {
            if (lastTargets.Count == makers.Count) {
                return;
            }
            foreach (DecisionMaker known in new List<DecisionMaker>(lastTargets.Keys)) {
                if (!makers.Contains(known)) {
                    lastTargets.Remove(known);
                }
            }
        }

        // like the editor, playing shows the Game tab and nothing changed while playing is kept
        private void StartPlaying() {
            gameViewBeforePlay = toolbar.ShowingGameView;
            toolbar.ShowGameView(true);
            history.Mark();
        }

        private void StopPlaying() {
            toolbar.ShowGameView(gameViewBeforePlay);
            history.ReturnToMark();
        }

        private void SetRole(GameObject thing, DecisionRole role, bool on) {
            if (Roles.Set(thing, role, on) is MonoBehaviour added) {
                history.Track(added);
            }

            string name = Roles.Name(role).ToLowerInvariant();
            console.Log(on ? $"{thing.name} is now a {name}." : $"{thing.name} is no longer a {name}.", thing);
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
            menus.Add("Edit", "Duplicate", "Ctrl+D", Duplicate, CanChangeSelected);
            menus.Add("Edit", "Delete", "Delete", Delete, CanChangeSelected);
            menus.AddSeparator("Edit");
            menus.Add("Edit", "Frame Selected", "F", () => viewport.Frame(Selected), () => viewport.Interactive);
            menus.AddSeparator("Edit");
            menus.Add("Edit", "Play", "Ctrl+P", play.TogglePlay);
            menus.Add("Edit", "Pause", "Ctrl+Shift+P", play.TogglePause);
            menus.Add("Edit", "Step", "Ctrl+Alt+P", play.Step, () => play.Playing);

            menus.Add("GameObject", "Create Empty", "Ctrl+Shift+N", () => Create(null), CanChangeScene);
            menus.AddSeparator("GameObject");
            foreach (PrimitiveType shape in new[] { PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Capsule, PrimitiveType.Cylinder }) {
                menus.Add("GameObject", shape.ToString(), null, () => Create(shape), CanChangeScene);
            }
            menus.AddOpener(root.Q<Label>("hierarchy-add"), "GameObject");

            // the editor's own entries, which have nothing to do here
            menus.Add("Assets", "Create");
            menus.Add("Assets", "Import New Asset...");
            menus.Add("Component", "Add...", "Ctrl+Shift+A");

            menus.Add("Window", "Inspector", null, () => sideTabs.Open(0));
            menus.Add("Window", "Decision Lens", null, () => sideTabs.Open(1));
            menus.AddSeparator("Window");
            menus.Add("Window", "Project", null, () => bottomTabs.Open(0));
            menus.Add("Window", "Console", null, () => bottomTabs.Open(1));

            menus.Add("Help", "About Decision Lens", null, () => Tell(ABOUT));
            menus.Add("Help", "Scene View Controls", null, () => Tell(VIEW_CONTROLS));

            menus.AddShortcut("W", () => toolbar.Use(SceneTool.Move));
            menus.AddShortcut("E", () => toolbar.Use(SceneTool.Rotate));
            menus.AddShortcut("R", () => toolbar.Use(SceneTool.Scale));
            menus.AddShortcut("2", toolbar.ToggleTopDown);
            menus.AddShortcut("Ctrl+Shift+Z", history.Redo);

            // a Mac keyboard's delete key is Backspace, and the editor there deletes with Cmd+Backspace
            menus.AddShortcut("Backspace", Delete);
            menus.AddShortcut("Ctrl+Backspace", Delete);
        }

        // the What If's copy of the scene is made when it opens, so the scene keeps its objects until it closes
        private bool CanChangeScene() {
            return !whatIf.IsOpen;
        }

        private bool CanChangeSelected() {
            return Selected != null && CanChangeScene();
        }

        // where the scene view is looking, standing on the ground, as the editor puts a new object at the view's pivot.
        // null makes an empty one
        private void Create(PrimitiveType? shape) {
            GameObject made = shape.HasValue ? GameObject.CreatePrimitive(shape.Value) : new GameObject();
            made.name = FreeName(shape.HasValue ? shape.Value.ToString() : "GameObject");

            Vector3 spot = viewport.LookedAt();
            if (made.TryGetComponent(out Renderer body)) {
                body.sharedMaterial = newObjectMaterial;
                spot.y = body.bounds.extents.y;
            }
            made.transform.position = spot;
            AddToScene(made);
        }

        // in the same place, numbered like the editor's copies
        private void Duplicate() {
            if (!CanChangeSelected()) {
                return;
            }
            Transform original = Selected.transform;
            GameObject copy = Instantiate(Selected, original.position, original.rotation);
            copy.name = FreeName(Regex.Replace(Selected.name, @" \(\d+\)$", ""));
            AddToScene(copy);
        }

        // taken out of the scene and switched off rather than destroyed, so undo can put it back
        private void Delete() {
            if (!CanChangeSelected()) {
                return;
            }
            GameObject deleted = Selected;
            Select(null);
            sceneObjects.Remove(deleted);
            deleted.SetActive(false);
        }

        private void AddToScene(GameObject made) {
            sceneObjects.Add(made);
            history.Track(made);
            Select(made);
        }

        // the name, or with the first number after it that no object in the scene has yet
        private string FreeName(string name) {
            string free = name;
            for (int number = 1; sceneObjects.Exists(thing => thing.name == free); number++) {
                free = $"{name} ({number})";
            }
            return free;
        }

        // in the Console, opened so it is seen
        private void Tell(string text) {
            bottomTabs.Open(1);
            console.Log(text);
        }

        // everything in the scene except this app object
        private List<GameObject> SceneObjects() {
            List<GameObject> objects = new List<GameObject>(gameObject.scene.GetRootGameObjects());
            objects.Remove(gameObject);
            return objects;
        }
    }
}
