using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the Inspector tab: the selected object's transform and scripts, with their values to read and change in place
    public class InspectorPanel {

        private readonly VisualElement page;
        private readonly VisualElement content;
        private readonly Label objectName;
        private readonly Label tag;
        private readonly Label layer;
        private readonly VisualElement sections;
        private readonly Toggle active;

        private readonly BoundFields fields = new BoundFields();
        private GameObject shown;
        private int componentsShown;

        // the box beside the name ticked or unticked
        public event System.Action<GameObject, bool> ActiveChanged;

        public InspectorPanel(VisualElement root) {
            page = root.Q("inspector");
            content = root.Q("inspector-content");
            objectName = root.Q<Label>("inspector-name");
            tag = root.Q<Label>("inspector-tag");
            layer = root.Q<Label>("inspector-layer");
            sections = root.Q("inspector-sections");

            active = root.Q<Toggle>("inspector-active");
            active.RegisterValueChangedCallback(evt => {
                shown.SetActive(evt.newValue);
                ActiveChanged?.Invoke(shown, evt.newValue);
            });
        }

        // every frame, so the values follow what happens in the scene. nothing to do while the tab is closed
        public void Show(GameObject selected) {
            if (page.ClassListContains("is-hidden")) {
                return;
            }

            content.EnableInClassList("is-hidden", selected == null);

            // rebuilt only for a different object or one that gained a component, so a field being typed in is left alone
            if (selected != shown || (selected != null && selected.GetComponentCount() != componentsShown)) {
                Build(selected);
            }
            if (selected != null) {
                active.SetValueWithoutNotify(selected.activeSelf);
            }
            fields.Refresh();
        }

        private void Build(GameObject selected) {
            shown = selected;
            sections.Clear();
            fields.Clear();
            if (selected == null) {
                return;
            }

            componentsShown = selected.GetComponentCount();
            objectName.text = selected.name;
            tag.text = selected.tag;
            layer.text = LayerMask.LayerToName(selected.layer);

            foreach (Component component in selected.GetComponents<Component>()) {
                if (component is Transform transform) {
                    AddTransform(transform);
                } else if (component is MonoBehaviour script) {
                    AddScript(script);
                } else {
                    AddSection(Nice(component.GetType().Name));
                }
            }

            // a component with no values to show has nothing to fold away
            foreach (VisualElement section in sections.Children()) {
                bool isEmpty = section.Q(className: "inspector__section-body").childCount == 0;
                section.EnableInClassList("inspector__section--empty", isEmpty);
            }
        }

        private void AddTransform(Transform transform) {
            VisualElement rows = AddSection("Transform");
            AddVector(rows, "Position", () => transform.localPosition, value => transform.localPosition = value);
            AddVector(rows, "Rotation", () => Angles.Signed(transform.localEulerAngles), value => transform.localEulerAngles = value);
            AddVector(rows, "Scale", () => transform.localScale, value => transform.localScale = value);
        }

        private void AddScript(MonoBehaviour script) {
            VisualElement rows = AddSection(Nice(script.GetType().Name) + " (Script)");

            // the box in a script's title switches it off without losing its values, as in the editor
            Toggle enabled = new Toggle();
            enabled.AddToClassList("lens__toggle");
            enabled.AddToClassList("inspector__enabled");
            enabled.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
            fields.Bind(enabled, () => script.enabled, value => script.enabled = value);
            rows.parent.Q(className: "inspector__section-head").Insert(1, enabled);

            foreach (FieldInfo field in ScriptFields.Of(script)) {
                string name = Nice(field.Name);
                if (field.FieldType == typeof(float)) {
                    AddField(rows, new FloatField(name), script, field);
                } else if (field.FieldType == typeof(int)) {
                    AddField(rows, new IntegerField(name), script, field);
                } else if (field.FieldType == typeof(string)) {
                    AddField(rows, new TextField(name), script, field);
                } else if (field.FieldType == typeof(bool)) {
                    Toggle tick = new Toggle(name);
                    tick.AddToClassList("lens__toggle");
                    AddField(rows, tick, script, field);
                } else {
                    AddShown(rows, name, field.GetValue(script));
                }
            }
        }

        // a component's title, which folds its rows away when pressed. returns the element the rows go in
        private VisualElement AddSection(string title) {
            VisualElement section = new VisualElement();
            section.AddToClassList("inspector__section");

            VisualElement head = new VisualElement();
            head.AddToClassList("inspector__section-head");
            head.Add(LensRow.Styled(new VisualElement(), "icon icon--small icon--down"));
            head.Add(LensRow.Styled(new Label(title), "inspector__section-title"));
            section.Add(head);

            VisualElement body = new VisualElement();
            body.AddToClassList("inspector__section-body");
            section.Add(body);

            head.RegisterCallback<PointerDownEvent>(evt => {
                body.ToggleInClassList("is-hidden");
                section.ToggleInClassList("inspector__section--folded");
            });

            sections.Add(section);
            return body;
        }

        private void AddField<T>(VisualElement rows, BaseField<T> input, MonoBehaviour script, FieldInfo field) {
            input.AddToClassList("field--number");
            fields.Bind(input, () => (T)field.GetValue(script), value => ScriptFields.Set(script, field, value));
            rows.Add(input);
        }

        private void AddVector(VisualElement rows, string name, System.Func<Vector3> get, System.Action<Vector3> set) {
            Vector3Field input = new Vector3Field(name);
            input.AddToClassList("field--vector");
            fields.Bind(input, get, set);
            rows.Add(input);
        }

        // a value that can't be typed in: a reference to something, or a list with a line for each element
        private void AddShown(VisualElement rows, string name, object value) {
            rows.Add(ShownRow(name, value, false));

            if (value is IList list) {
                for (int i = 0; i < list.Count; i++) {
                    rows.Add(ShownRow($"Element {i}", list[i], true));
                }
            }
        }

        private static VisualElement ShownRow(string name, object value, bool isElement) {
            VisualElement row = new VisualElement();
            row.AddToClassList("inspector__row");
            row.EnableInClassList("inspector__row--element", isElement);

            Label label = new Label(name);
            label.AddToClassList("inspector__label");
            row.Add(label);

            Label box = new Label(Text(value));
            box.AddToClassList("inspector__value");
            row.Add(box);
            return row;
        }

        private static string Text(object value) {
            switch (value) {
                case null:
                    return "None";
                case float number:
                    return number.ToString("0.##", CultureInfo.InvariantCulture);
                case string text:
                    return text;
                case Object thing:
                    return thing != null ? thing.name : "None";
                case IList list:
                    return list.Count == 1 ? "1 item" : $"{list.Count} items";
            }

            // a class of the project's own, like a state in a list, reads as its values side by side
            if (value.GetType().IsClass) {
                List<string> parts = new List<string>();
                foreach (FieldInfo field in value.GetType().GetFields()) {
                    parts.Add(Text(field.GetValue(value)));
                }
                return string.Join(", ", parts);
            }
            return value.ToString();
        }

        // "detectionRadius" to "Detection Radius"
        private static string Nice(string name) {
            StringBuilder nice = new StringBuilder();
            for (int i = 0; i < name.Length; i++) {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) {
                    nice.Append(' ');
                }
                nice.Append(i == 0 ? char.ToUpper(name[i]) : name[i]);
            }
            return nice.ToString();
        }
    }
}
