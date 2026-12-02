using UnityEngine.UIElements;

namespace DecisionLens {

    // the bar under a scene view: who is being targeted, and what was edited on that side
    public class TargetBar {

        private readonly VisualElement info;
        private readonly Label target;
        private readonly Label edits;

        public TargetBar(VisualElement bar) {
            info = bar.Q(className: "scene__target-info");
            target = bar.Q<Label>(className: "scene__target-name");
            edits = bar.Q<Label>(className: "scene__edits");
        }

        // null blanks the bar, which keeps its height so the scene above never resizes
        public void Show(string targets, string edited = "", bool changed = false) {
            info.EnableInClassList("is-blank", targets == null);
            target.text = targets;
            target.EnableInClassList("is-changed", changed);
            edits.text = edited;
        }
    }
}
