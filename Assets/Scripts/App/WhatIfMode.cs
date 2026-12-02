using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the What If mode: a copy of the scene in a second view beside the real one. the panel's fields and dragging
    // in that view change the copy, the panel shows how its decision differs, and Apply writes the copy into the scene
    public class WhatIfMode {

        private readonly WhatIfPanel panel;
        private readonly VisualElement view;
        private readonly SceneViewport preview;
        private readonly DecisionGizmos gizmos;
        private readonly TargetBar sceneBar;
        private readonly TargetBar previewBar;

        private readonly BoundFields fields = new BoundFields();
        private WhatIfScene scene;

        // the copy of the decision maker it is open for
        private DecisionMaker copy;

        // after the copy has been written into the scene
        public event Action Applied;

        public bool IsOpen => scene != null;

        // the decision maker it is open for, in the real scene
        public DecisionMaker Subject { get; private set; }

        // sceneBar is the bar under the real scene view, which names the scene's side of each edit while this is open
        public WhatIfMode(VisualElement root, SceneViewport sceneView, DecisionGizmos gizmos, TargetBar sceneBar) {
            this.gizmos = gizmos;
            this.sceneBar = sceneBar;
            view = root.Q("what-if-view");
            previewBar = new TargetBar(root.Q("what-if-target-strip"));

            preview = sceneView.Split(root.Q("what-if-viewport"), 1 << WhatIfScene.LAYER);
            preview.Show(false);

            panel = new WhatIfPanel(root);
            panel.Applied += Apply;
            panel.Cancelled += Close;
        }

        public void Open(DecisionMaker subject, IReadOnlyList<GameObject> sceneObjects) {
            Subject = subject;
            scene = new WhatIfScene(sceneObjects);
            copy = scene.CopyOf(subject.gameObject).GetComponent<DecisionMaker>();
            panel.Open(copy.name, "Decision Maker (Script)");

            FloatField radius = panel.AddNumber("Detection Radius", copy.DetectionRadius);
            fields.Bind(radius, () => copy.DetectionRadius, value => copy.DetectionRadius = value);
            foreach (DecisionCandidate candidate in scene.Candidates) {
                IntegerField priority = panel.AddWholeNumber($"Priority · {candidate.name}", candidate.Priority);
                fields.Bind(priority, () => candidate.Priority, value => candidate.Priority = value);
            }

            AddPosition(copy.transform);
            foreach (DecisionCandidate candidate in scene.Candidates) {
                AddPosition(candidate.transform);
            }
            foreach (SightObstacle obstacle in scene.Obstacles) {
                AddPosition(obstacle.transform);
            }

            view.RemoveFromClassList("is-hidden");
            preview.Show(true);
        }

        // every frame while open, with what the real decision maker decided
        public void Update(Decision original) {
            fields.Refresh();

            Decision whatIf = copy.Decide(scene.Candidates, scene.Obstacles);
            List<Change> edits = scene.Edits();

            panel.ShowComputed(Computed(whatIf), TargetName(whatIf));
            panel.ShowComparison(TargetName(original), TargetName(whatIf), edits, ConditionChanges(original, whatIf));

            // each bar names its own side of every edit
            string before = string.Join(",  ", edits.ConvertAll(edit => $"{edit.name} {edit.before}"));
            string after = string.Join(",  ", edits.ConvertAll(edit => $"{edit.name} {edit.after}"));
            sceneBar.Show(Explanation.TargetName(original), before);
            previewBar.Show(Explanation.TargetName(whatIf), after, TargetName(whatIf) != TargetName(original));

            // always the decision maker's own lines, whatever is selected in the real scene
            gizmos.Draw(copy.gameObject, new List<Decision> { whatIf }, WhatIfScene.LAYER);
        }

        private void Apply() {
            scene.Apply();
            Close();
            Applied?.Invoke();
        }

        private void Close() {
            scene.Close();
            scene = null;
            fields.Clear();

            gizmos.Clear(WhatIfScene.LAYER);
            preview.Show(false);
            view.AddToClassList("is-hidden");
        }

        private void AddPosition(Transform transform) {
            Vector3Field position = panel.AddPosition(transform.name, transform.position);
            fields.Bind(position, () => transform.position, value => transform.position = value);
        }

        // null without a target, which the panel words itself
        private static string TargetName(Decision decision) {
            return decision.target?.candidate.name;
        }

        // range and sight for every candidate, as the copy stands now
        private static List<Condition> Computed(Decision whatIf) {
            List<Condition> computed = new List<Condition>();
            foreach (CandidateResult result in whatIf.results) {
                computed.Add(Named(result, Conditions.InRange(whatIf, result)));
                computed.Add(Named(result, Conditions.LineOfSight(result)));
            }
            return computed;
        }

        // the same conditions before and after. both decisions list their candidates in scene order
        private static List<Change> ConditionChanges(Decision original, Decision whatIf) {
            List<Change> changes = new List<Change>();
            for (int i = 0; i < original.results.Count; i++) {
                CandidateResult before = original.results[i];
                CandidateResult after = whatIf.results[i];

                changes.Add(Compare(Named(before, Conditions.InRange(original, before)), Named(after, Conditions.InRange(whatIf, after))));
                changes.Add(Compare(Named(before, Conditions.LineOfSight(before)), Named(after, Conditions.LineOfSight(after))));
            }

            if (original.results.Count > 0) {
                string priorities = Priorities(original);
                string newPriorities = Priorities(whatIf);
                changes.Add(new Change("Priority", priorities, newPriorities != priorities ? newPriorities : null));
            }
            return changes;
        }

        private static Condition Named(CandidateResult result, Condition condition) {
            return new Condition($"{result.candidate.name} · {condition.name}", condition.detail, condition.passed);
        }

        // verdict colors only when the verdict flips, any other new value is just highlighted
        private static Change Compare(Condition before, Condition after) {
            if (before.detail == after.detail) {
                return new Change(before.name, before.detail);
            }
            if (before.passed == after.passed) {
                return new Change(before.name, before.detail, after.detail);
            }
            return new Change(before.name, before.detail, after.detail, ToneOf(before), ToneOf(after));
        }

        private static Tone ToneOf(Condition condition) {
            return condition.passed ? Tone.Passed : Tone.Failed;
        }

        // "Player 2 · Creature 1"
        private static string Priorities(Decision decision) {
            return string.Join(" · ", decision.results.ConvertAll(result => $"{result.candidate.name} {result.candidate.Priority}"));
        }
    }
}
