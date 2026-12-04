using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the What If mode: a copy of the scene in a second view beside the real one. the panel's fields and dragging
    // in that view change the copy, the panel shows how its decision differs, and Apply writes the copy into the scene
    public class WhatIfMode {

        private const string INACTIVE = "Inactive";

        private readonly WhatIfPanel panel;
        private readonly VisualElement view;
        private readonly SceneViewport sceneView;
        private readonly SceneViewport preview;
        private readonly DecisionGizmos gizmos;
        private readonly TargetBar sceneBar;
        private readonly TargetBar previewBar;

        private readonly BoundFields fields = new BoundFields();
        private WhatIfScene scene;

        // the copy of the decision maker it is open for
        private DecisionMaker copy;

        // the copy last picked in the preview, outlined beside the decision maker so it is clear what a drag moves
        private GameObject picked;

        // after the copy has been written into the scene
        public event Action Applied;

        public bool IsOpen => scene != null;

        // the decision maker it is open for, in the real scene
        public DecisionMaker Subject { get; private set; }

        // sceneBar is the card over the real scene view, which keeps showing the scene's own target while this is open
        public WhatIfMode(VisualElement root, SceneViewport sceneView, DecisionGizmos gizmos, TargetBar sceneBar) {
            this.sceneView = sceneView;
            this.gizmos = gizmos;
            this.sceneBar = sceneBar;
            view = root.Q("what-if-view");
            previewBar = new TargetBar(root.Q("what-if-target-strip"));

            preview = sceneView.Split(root.Q("what-if-viewport"), 1 << WhatIfScene.LAYER);
            preview.Show(false);
            preview.Clicked += thing => picked = thing;

            panel = new WhatIfPanel(root);
            panel.Applied += Apply;
            panel.Cancelled += Close;
        }

        public void Open(DecisionMaker subject, IReadOnlyList<GameObject> sceneObjects) {
            Subject = subject;
            picked = null;
            sceneView.Editable = false;
            scene = new WhatIfScene(sceneObjects);
            copy = scene.CopyOf(subject.gameObject).GetComponent<DecisionMaker>();
            panel.Open(copy.name);

            // everything the decision could involve, candidates first. inactive ones too, as they can be made active here
            List<GameObject> candidates = new List<GameObject>();
            List<GameObject> obstacles = new List<GameObject>();
            foreach (GameObject thing in scene.Copies) {
                if (thing == copy.gameObject) {
                    continue;
                }
                if (Roles.Has(thing, DecisionRole.Candidate)) {
                    candidates.Add(thing);
                } else if (Roles.Has(thing, DecisionRole.SightObstacle)) {
                    obstacles.Add(thing);
                }
            }

            FloatField radius = panel.AddNumber("Detection Radius", copy.DetectionRadius);
            fields.Bind(radius, () => copy.DetectionRadius, value => copy.DetectionRadius = value);
            foreach (GameObject thing in candidates) {
                DecisionCandidate candidate = thing.GetComponent<DecisionCandidate>();
                IntegerField priority = panel.AddPriority(candidate.name, candidate.Priority);
                fields.Bind(priority, () => candidate.Priority, value => candidate.Priority = value);
            }

            AddPosition(copy.transform);
            foreach (GameObject thing in candidates.Concat(obstacles)) {
                AddPosition(thing.transform);
                Toggle active = panel.AddActive(thing.name, thing.activeSelf);
                fields.Bind(active, () => thing.activeSelf, value => thing.SetActive(value));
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

            sceneBar.Show(Explanation.TargetName(original));
            previewBar.Show(Explanation.TargetName(whatIf), TargetName(whatIf) != TargetName(original));

            // always the decision maker's own lines, whatever is selected in the real scene
            gizmos.Draw(copy.gameObject, new List<Decision> { whatIf }, WhatIfScene.LAYER, picked);
        }

        // closes without applying, like the panel's own close button
        public void Cancel() {
            panel.Close();
            Close();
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
            sceneView.Editable = true;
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

        // the same conditions before and after, each candidate against its own copy.
        // one that is only active on one side has nothing to compare on the other
        private List<Change> ConditionChanges(Decision original, Decision whatIf) {
            List<Change> changes = new List<Change>();
            List<CandidateResult> onlyInCopy = new List<CandidateResult>(whatIf.results);

            foreach (CandidateResult before in original.results) {
                DecisionCandidate twin = scene.CopyOf(before.candidate);
                CandidateResult after = whatIf.results.Find(result => result.candidate == twin);
                onlyInCopy.Remove(after);

                Condition range = Named(before, Conditions.InRange(original, before));
                Condition sight = Named(before, Conditions.LineOfSight(before));
                if (after == null) {
                    changes.Add(new Change(range.name, range.detail, INACTIVE, ToneOf(range)));
                    changes.Add(new Change(sight.name, sight.detail, INACTIVE, ToneOf(sight)));
                } else {
                    changes.Add(Compare(range, Named(after, Conditions.InRange(whatIf, after))));
                    changes.Add(Compare(sight, Named(after, Conditions.LineOfSight(after))));
                }
            }
            foreach (CandidateResult after in onlyInCopy) {
                Condition range = Named(after, Conditions.InRange(whatIf, after));
                Condition sight = Named(after, Conditions.LineOfSight(after));
                changes.Add(new Change(range.name, INACTIVE, range.detail, Tone.Plain, ToneOf(range)));
                changes.Add(new Change(sight.name, INACTIVE, sight.detail, Tone.Plain, ToneOf(sight)));
            }

            if (original.results.Count > 0 || whatIf.results.Count > 0) {
                string priorities = Priorities(original);
                string newPriorities = Priorities(whatIf);
                changes.Add(new Change("Priority", priorities, newPriorities != priorities ? newPriorities : null));
            }
            return changes;
        }

        private static Condition Named(CandidateResult result, Condition condition) {
            return new Condition($"{result.candidate.name} · {condition.name}", condition.detail, condition.verdict);
        }

        // verdict colors only when the verdict changes, any other new value is just highlighted
        private static Change Compare(Condition before, Condition after) {
            if (before.detail == after.detail) {
                return new Change(before.name, before.detail);
            }
            if (before.verdict == after.verdict) {
                return new Change(before.name, before.detail, after.detail);
            }
            return new Change(before.name, before.detail, after.detail, ToneOf(before), ToneOf(after));
        }

        private static Tone ToneOf(Condition condition) {
            switch (condition.verdict) {
                case Verdict.Passed: return Tone.Passed;
                case Verdict.Failed: return Tone.Failed;
                default: return Tone.Quiet;
            }
        }

        // "Player 2 · Creature 1". non-breaking spaces inside each entry and before each dot, so a long list
        // only wraps between entries
        private static string Priorities(Decision decision) {
            const char KEEP = '\u00A0';
            List<string> entries = decision.results.ConvertAll(result => $"{result.candidate.name} {result.candidate.Priority}".Replace(' ', KEEP));
            return string.Join(KEEP + "· ", entries);
        }
    }
}
