using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Decision Lens tab: about the selected object, or with nothing selected, every decision in the scene
    public class DecisionPanel {

        // passes the selected decision maker, the only kind of object the button shows for
        public event Action<GameObject> WhatIfClicked;

        // a role ticked or unticked for the selected object
        public event Action<GameObject, DecisionRole, bool> RoleChanged;

        // a decision maker pressed in the list shown while nothing is selected
        public event Action<GameObject> Picked;

        private readonly VisualElement content;
        private readonly Label selectedName;
        private readonly Label selectedKind;
        private readonly VisualElement footer;
        private readonly VisualElement notes;
        private readonly BehaviorView behavior;
        private readonly VisualElement decision;
        private readonly VisualElement rows;
        private readonly ConditionsView conditions;
        private readonly VisualElement sceneKey;
        private readonly VisualElement radiusSwitch;
        private readonly VisualElement overview;
        private readonly VisualElement overviewRows;
        private readonly VisualElement overviewEmpty;

        // one of each per role, in the order of Roles.ALL
        private readonly List<VisualElement> roleRows = new List<VisualElement>();
        private readonly List<Toggle> roleBoxes = new List<Toggle>();
        private readonly List<Label> roleDetails = new List<Label>();

        private GameObject shown;

        // who targets what in the overview as it was last built, so it is only rebuilt when that changes
        private string overviewShown;

        // the candidate whose conditions are listed, set by pressing its row
        private DecisionCandidate inspected;

        public DecisionPanel(VisualElement root) {
            content = root.Q("lens-content");
            selectedName = root.Q<Label>("selected-name");
            selectedKind = root.Q<Label>("selected-kind");
            footer = root.Q("lens-footer");
            root.Q<Button>("what-if-open").clicked += () => WhatIfClicked?.Invoke(shown);
            notes = root.Q("lens-notes");
            behavior = new BehaviorView(root);
            decision = root.Q("decision");
            rows = root.Q("candidate-rows");
            conditions = new ConditionsView(root);
            sceneKey = root.Q("scene-key");
            radiusSwitch = root.Q("gizmo-radius");
            overview = root.Q("lens-overview");
            overviewRows = root.Q("overview-rows");
            overviewEmpty = root.Q("overview-empty");

            VisualElement roles = root.Q("role-rows");
            foreach (DecisionRole role in Roles.ALL) {
                roles.Add(RoleRow(role));
            }
        }

        public void Show(GameObject selected, List<Decision> decisions) {
            notes.Clear();
            rows.Clear();
            Decision own = selected != null ? decisions.Find(d => d.maker.gameObject == selected) : null;

            // only a decision maker in play has a state machine to show, whatever scripts the object carries
            StateMachine machine = own != null && selected.TryGetComponent(out StateMachine found) ? found : null;

            content.EnableInClassList("is-hidden", selected == null);
            overview.EnableInClassList("is-hidden", selected != null);
            decision.EnableInClassList("is-hidden", own == null);
            footer.EnableInClassList("is-hidden", own == null);
            shown = selected;
            behavior.Show(machine);

            if (selected == null) {
                ShowOverview(decisions);
                return;
            }

            selectedName.text = selected.name;
            selectedKind.text = Explanation.Role(selected);
            ShowRoles(selected);
            ShowSceneKey(selected, own != null);
            if (own != null) {
                AddNote(Explanation.Summary(own));
                AddNotesFromOthers(selected, decisions);
                CandidateResult listed = InspectedResult(own);
                ShowTable(own, listed);
                if (listed != null) {
                    conditions.Show(listed.candidate.name, listed == own.target, Conditions.For(own, listed));
                }
            } else {
                ShowNotes(selected, decisions);
            }
        }

        // the pressed candidate. until one is pressed, the one that would win if range and sight didn't count,
        // since that is the one to ask about when it isn't the target
        private CandidateResult InspectedResult(Decision decision) {
            CandidateResult listed = decision.results.Find(r => r.candidate == inspected);
            if (listed != null) {
                return listed;
            }

            foreach (CandidateResult result in decision.results) {
                if (listed == null || result.Beats(listed)) {
                    listed = result;
                }
            }
            return listed;
        }

        // a decision maker gets its candidates, target first
        private void ShowTable(Decision decision, CandidateResult listed) {
            if (decision.target != null) {
                AddRow(decision.target, true, listed);
            }
            foreach (CandidateResult result in decision.results) {
                if (result != decision.target) {
                    AddRow(result, false, listed);
                }
            }
        }

        // anything else gets a line for each decision it is part of
        private void ShowNotes(GameObject selected, List<Decision> decisions) {
            if (!selected.activeInHierarchy) {
                AddNote(Explanation.Inactive(selected));
                return;
            }
            AddNotesFromOthers(selected, decisions);

            // with no role, the "No role" under its name already says it
            if (notes.childCount == 0 && Roles.HasAny(selected)) {
                AddNote(Explanation.NotPartOfAnything(selected));
            }
        }

        // a line for each decision someone else makes that it is a candidate or an obstacle in
        private void AddNotesFromOthers(GameObject selected, List<Decision> decisions) {
            foreach (Decision decision in decisions) {
                string line = decision.maker.gameObject != selected ? Explanation.For(decision, selected) : null;
                if (line != null) {
                    AddNote(line);
                }
            }
        }

        private void AddNote(string text) {
            Label note = new Label(text);
            note.AddToClassList("lens__note");
            notes.Add(note);
        }

        // the line switches and every line color for anything with a role. the radius is only a decision maker's
        private void ShowSceneKey(GameObject selected, bool decides) {
            sceneKey.EnableInClassList("is-hidden", !Roles.HasAny(selected) || !selected.activeInHierarchy);
            radiusSwitch.EnableInClassList("is-hidden", !decides);
        }

        // a box for each role, greyed out with why when the object can't take it
        private VisualElement RoleRow(DecisionRole role) {
            Toggle box = new Toggle();
            box.name = "role-" + Roles.Name(role).ToLowerInvariant().Replace(' ', '-');
            box.AddToClassList("lens__toggle");
            box.RegisterValueChangedCallback(evt => RoleChanged?.Invoke(shown, role, evt.newValue));

            Label detail = LensRow.Styled(new Label(), "caption");
            VisualElement row = LensRow.New(Roles.Name(role), box, detail);
            roleRows.Add(row);
            roleBoxes.Add(box);
            roleDetails.Add(detail);
            return row;
        }

        private void ShowRoles(GameObject selected) {
            for (int i = 0; i < Roles.ALL.Length; i++) {
                DecisionRole role = Roles.ALL[i];
                bool has = Roles.Has(selected, role);
                string whyNot = Roles.WhyNot(selected, role);

                // a role it somehow has can always be taken away again
                bool canChange = has || whyNot == null;
                roleBoxes[i].SetValueWithoutNotify(has);
                roleBoxes[i].SetEnabled(canChange);
                roleRows[i].EnableInClassList("lens__row--off", !canChange);
                roleDetails[i].text = whyNot;
                roleDetails[i].EnableInClassList("is-hidden", whyNot == null);
            }
        }

        // every decision maker with its target, pressed to select it
        private void ShowOverview(List<Decision> decisions) {
            string now = string.Join("|", decisions.ConvertAll(d => $"{d.maker.GetInstanceID()}:{Explanation.TargetName(d)}"));
            overviewEmpty.EnableInClassList("is-hidden", decisions.Count > 0);
            if (now == overviewShown && overviewRows.childCount == decisions.Count) {
                return;
            }
            overviewShown = now;

            overviewRows.Clear();
            foreach (Decision decision in decisions) {
                GameObject maker = decision.maker.gameObject;
                VisualElement row = LensRow.New(maker.name, Explanation.TargetName(decision), null, "lens__badge");
                row.AddToClassList("lens__row--link");
                row.RegisterCallback<PointerDownEvent>(evt => Picked?.Invoke(maker));
                overviewRows.Add(row);
            }
        }

        private void AddRow(CandidateResult result, bool isTarget, CandidateResult listed) {
            VisualElement row = new VisualElement();
            row.AddToClassList("table__row");
            row.EnableInClassList("table__row--target", isTarget);
            row.EnableInClassList("table__row--listed", result == listed);
            row.RegisterCallback<PointerDownEvent>(evt => inspected = result.candidate);

            row.Add(Cell("candidate", result.candidate.name));
            row.Add(Cell("distance", result.distance.ToString("0.0", CultureInfo.InvariantCulture)));
            row.Add(Cell("sight", !result.inRange ? "–" : result.CanSee ? "Clear" : "Blocked"));
            row.Add(Cell("priority", result.candidate.Priority.ToString(CultureInfo.InvariantCulture)));
            row.Add(Cell("result", isTarget ? "Target" : "Rejected"));
            rows.Add(row);
        }

        private static Label Cell(string column, string text) {
            Label cell = new Label(text);
            cell.AddToClassList("table__cell");
            cell.AddToClassList("table__cell--" + column);
            return cell;
        }
    }
}
