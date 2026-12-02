using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // keeps input fields and the values they edit in step, both ways. a field being typed in is left alone
    public class BoundFields {

        // one per field, copies the current value into it
        private readonly List<Action> refreshers = new List<Action>();

        public void Bind<T>(BaseField<T> field, Func<T> get, Action<T> set) {
            // typing applies on Enter or on leaving the field, as in the editor. dragging a label still changes it live
            if (field is TextInputBaseField<T> typed) {
                typed.isDelayed = true;
            }
            field.Query<FloatField>().ForEach(part => part.isDelayed = true);

            // Enter also leaves the field, so shortcuts like undo go to the scene again
            field.RegisterCallback<KeyDownEvent>(evt => {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) {
                    field.focusController?.focusedElement?.Blur();
                }
            });

            field.SetValueWithoutNotify(get());
            field.RegisterValueChangedCallback(evt => {
                set(evt.newValue);
                // show what was kept, like 0 after a negative radius
                field.SetValueWithoutNotify(get());
            });

            // a tick box keeps the focus after a click with nothing left to type, so it always follows its value
            refreshers.Add(() => {
                bool typing = !(field is Toggle) && IsBeingEdited(field);
                if (!typing && !EqualityComparer<T>.Default.Equals(field.value, get())) {
                    field.SetValueWithoutNotify(get());
                }
            });
        }

        // every frame
        public void Refresh() {
            foreach (Action refresh in refreshers) {
                refresh();
            }
        }

        // when the fields themselves are thrown away
        public void Clear() {
            refreshers.Clear();
        }

        private static bool IsBeingEdited(VisualElement field) {
            VisualElement focused = field.focusController?.focusedElement as VisualElement;
            return focused != null && (focused == field || field.Contains(focused));
        }
    }
}
