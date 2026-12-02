using System.Collections.Generic;
using UnityEngine.UIElements;

namespace DecisionLens {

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
