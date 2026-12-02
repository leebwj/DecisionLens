using System;
using UnityEngine.UIElements;

namespace DecisionLens {

    // a line in the lens with text on the left and a value on the right, ruled off like the table rows
    public static class LensRow {

        // detail goes under the text in small grey type. classes are space separated, as in UXML
        public static VisualElement New(string text, string value, string detail = null, string valueClass = null) {
            Label detailLabel = detail != null ? Styled(new Label(detail), "caption") : null;
            return New(text, Styled(new Label(value), valueClass), detailLabel);
        }

        // a condition with its verdict on the right, green or red, or quiet when it wasn't checked
        public static VisualElement New(Condition condition) {
            switch (condition.verdict) {
                case Verdict.Passed:
                    return New(condition.name, "Passed", condition.detail, "is-passed");
                case Verdict.Failed:
                    return New(condition.name, "Failed", condition.detail, "is-failed");
                default:
                    return New(condition.name, "Not checked", condition.detail, "is-quiet");
            }
        }

        public static VisualElement New(string text, VisualElement value, VisualElement detail = null) {
            VisualElement row = new VisualElement();
            row.AddToClassList("lens__row");

            VisualElement textColumn = new VisualElement();
            textColumn.AddToClassList("lens__row-text");
            row.Add(textColumn);
            textColumn.Add(new Label(text));

            if (detail != null) {
                detail.AddToClassList("lens__row-detail");
                textColumn.Add(detail);
            }

            value.AddToClassList("lens__row-value");
            row.Add(value);
            return row;
        }

        public static T Styled<T>(T element, string classes) where T : VisualElement {
            if (classes != null) {
                foreach (string name in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
                    element.AddToClassList(name);
                }
            }
            return element;
        }
    }
}
