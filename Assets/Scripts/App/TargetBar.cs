using UnityEngine.UIElements;

namespace DecisionLens {

    // the card over a scene view's bottom corner: who is being targeted
    public class TargetBar {

        private readonly VisualElement card;
        private readonly Label target;

        public TargetBar(VisualElement card) {
            this.card = card;
            target = card.Q<Label>(className: "scene__target-name");
        }

        // null hides the card. it floats over the scene, so the view never resizes
        public void Show(string targets, bool changed = false) {
            card.EnableInClassList("is-hidden", targets == null);
            target.text = targets;
            target.EnableInClassList("is-changed", changed);
        }
    }
}
