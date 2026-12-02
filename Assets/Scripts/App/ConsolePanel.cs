using System;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Console tab: a line with the time for each thing that happened, newest last
    public class ConsolePanel {

        private const int MOST_LINES = 200;

        private readonly ScrollView lines;
        private readonly VisualElement empty;

        public ConsolePanel(VisualElement root) {
            lines = root.Q<ScrollView>("console-lines");
            empty = root.Q("console-empty");
            root.Q<Button>("console-clear").clicked += Clear;
        }

        public void Log(string text) {
            Label line = new Label($"[{DateTime.Now:HH:mm:ss}]  {text}");
            line.AddToClassList("console__line");
            lines.Add(line);
            if (lines.contentContainer.childCount > MOST_LINES) {
                lines.contentContainer.RemoveAt(0);
            }

            empty.AddToClassList("is-hidden");
            // once it has a place in the layout, so the newest line is the one in view
            lines.schedule.Execute(() => lines.ScrollTo(line));
        }

        public void Clear() {
            lines.Clear();
            empty.RemoveFromClassList("is-hidden");
        }
    }
}
