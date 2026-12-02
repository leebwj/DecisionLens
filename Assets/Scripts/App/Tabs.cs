using UnityEngine.UIElements;

namespace DecisionLens {

    // a row of tabs, each one showing its own page and hiding the rest
    public class Tabs {

        private readonly Label[] tabs;
        private readonly VisualElement[] pages;

        public Tabs(Label[] tabs, VisualElement[] pages) {
            this.tabs = tabs;
            this.pages = pages;

            for (int i = 0; i < tabs.Length; i++) {
                int index = i;
                tabs[i].RegisterCallback<PointerDownEvent>(evt => Open(index));
            }
        }

        public void Open(int index) {
            for (int i = 0; i < tabs.Length; i++) {
                tabs[i].EnableInClassList("tab--active", i == index);
                pages[i].EnableInClassList("is-hidden", i != index);
            }
        }
    }
}
