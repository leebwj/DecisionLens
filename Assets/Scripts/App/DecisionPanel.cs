using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Decision Lens tab, always about the selected object
    public class DecisionPanel {

        // passes the selected decision maker, the only kind of object the button shows for
        public event Action<GameObject> WhatIfClicked;

        private readonly VisualElement content;
        private readonly VisualElement hint;
        private readonly Label selectedName;
        private readonly Label selectedKind;
        private readonly Button whatIfButton;
        private readonly VisualElement notes;
        private readonly BehaviorView behavior;
        private readonly VisualElement decision;
        private readonly VisualElement rows;
        private readonly ConditionsView conditions;

        private GameObject shown;

        // the candidate whose conditions are listed, set by pressing its row
        private DecisionCandidate inspected;

        public DecisionPanel(VisualElement root) {
            content = root.Q("lens-content");
            hint = root.Q("lens-empty");
            selectedName = root.Q<Label>("selected-name");
            selectedKind = root.Q<Label>("selected-kind");
            whatIfButton = root.Q<Button>("what-if-open");
            whatIfButton.clicked += () => WhatIfClicked?.Invoke(shown);
            notes = root.Q("lens-notes");
            behavior = new BehaviorView(root);
            decision = root.Q("decision");
            rows = root.Q("candidate-rows");
            conditions = new ConditionsView(root);
        }

        public void Show(GameObject selected, List<Decision> decisions) {
            notes.Clear();
            rows.Clear();
            Decision own = selected != null ? decisions.Find(d => d.maker.gameObject == selected) : null;
            StateMachine machine = selected != null && selected.TryGetComponent(out StateMachine found) ? found : null;

            content.EnableInClassList("is-hidden", selected == null);
            hint.EnableInClassList("is-hidden", selected != null);
            decision.EnableInClassList("is-hidden", own == null);
            whatIfButton.EnableInClassList("is-hidden", own == null);
            shown = selected;
            behavior.Show(machine);

            if (selected == null) {
                return;
            }

            selectedName.text = selected.name;
            selectedKind.text = machine != null ? $"{machine.Description} · State machine" : Explanation.Role(selected);
            if (own != null) {
                CandidateResult listed = InspectedResult(own);
                ShowTable(own, listed);
                if (listed != null) {
                    conditions.Show(listed.candidate.name, Conditions.For(own, listed));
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
            foreach (Decision decision in decisions) {
                string line = Explanation.For(decision, selected);
                if (line != null) {
                    AddNote(line);
                }
            }
            if (notes.childCount == 0) {
                AddNote(Explanation.NotPartOfAnything(selected));
            }
        }

        private void AddNote(string text) {
            Label note = new Label(text);
            note.AddToClassList("lens__note");
            notes.Add(note);
        }

        private void AddRow(CandidateResult result, bool isTarget, CandidateResult listed) {
            VisualElement row = new VisualElement();
            row.AddToClassList("table__row");
            row.EnableInClassList("table__row--target", isTarget);
            row.EnableInClassList("table__row--listed", result == listed);
            row.RegisterCallback<PointerDownEvent>(evt => inspected = result.candidate);

            row.Add(Cell("candidate", result.candidate.name));
            row.Add(Cell("distance", result.distance.ToString("0.0", CultureInfo.InvariantCulture)));
            row.Add(Cell("sight", result.CanSee ? "Clear" : "Blocked"));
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
