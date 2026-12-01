using System.Collections.Generic;
using UnityEngine.UIElements;

namespace DecisionLens {

    // one rule a candidate was checked against, as the lens shows it
    public readonly struct Condition {
        public readonly string name;
        public readonly string detail;
        public readonly bool passed;

        public Condition(string name, string detail, bool passed) {
            this.name = name;
            this.detail = detail;
            this.passed = passed;
        }
    }

    // how one candidate did against each condition, under the candidates table
    public class ConditionsView {

        private readonly Label title;
        private readonly VisualElement rows;

        public ConditionsView(VisualElement root) {
            title = root.Q<Label>("conditions-title");
            rows = root.Q("condition-rows");
        }

        public void Show(string candidate, IEnumerable<Condition> conditions) {
            title.text = $"{candidate} · Conditions";
            rows.Clear();

            foreach (Condition condition in conditions) {
                rows.Add(LensRow.New(condition.name,
                    condition.passed ? "Passed" : "Failed",
                    condition.detail,
                    condition.passed ? "is-passed" : "is-failed"));
            }
        }
    }
}
