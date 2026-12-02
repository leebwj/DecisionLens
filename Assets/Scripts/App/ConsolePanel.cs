using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Console tab: a line with the time for each thing that happened, newest last.
    // a line about an object selects it when pressed, and the tab counts the lines not looked at yet
    public class ConsolePanel {

        private const int MOST_LINES = 200;
        private const string TITLE = "Console";

        private readonly VisualElement page;
        private readonly Label tab;
        private readonly ScrollView lines;
        private readonly Label count;
        private int unseen;

        public event Action<GameObject> Clicked;

        public ConsolePanel(VisualElement root) {
            page = root.Q("console");
            tab = root.Q<Label>("tab-console");
            lines = root.Q<ScrollView>("console-lines");
            count = root.Q<Label>("console-count");
            root.Q<Button>("console-clear").clicked += Clear;

            // the newest line stays in view, as lines come in and when the tab is opened after some have
            lines.contentContainer.RegisterCallback<GeometryChangedEvent>(
                evt => lines.scrollOffset = new Vector2(0f, lines.contentContainer.layout.height));
        }

        public void Log(string text, GameObject about = null) {
            Label line = new Label($"[{DateTime.Now:HH:mm:ss}]  {text}");
            line.AddToClassList("console__line");
            if (about != null) {
                line.AddToClassList("console__line--link");
                line.RegisterCallback<PointerDownEvent>(evt => Clicked?.Invoke(about));
            }

            lines.Add(line);
            if (lines.contentContainer.childCount > MOST_LINES) {
                lines.contentContainer.RemoveAt(0);
            }
            if (IsClosed) {
                unseen++;
            }

            ShowCounts();
        }

        public void Clear() {
            lines.Clear();
            unseen = 0;
            ShowCounts();
        }

        // every frame, as the tab can be opened from a menu as well as by pressing it
        public void Update() {
            if (unseen > 0 && !IsClosed) {
                unseen = 0;
                ShowCounts();
            }
        }

        private bool IsClosed => page.ClassListContains("is-hidden");

        private void ShowCounts() {
            int logged = lines.contentContainer.childCount;
            count.text = logged == 1 ? "1 message" : $"{logged} messages";
            tab.text = unseen > 0 ? $"{TITLE} ({unseen})" : TITLE;
        }
    }
}
