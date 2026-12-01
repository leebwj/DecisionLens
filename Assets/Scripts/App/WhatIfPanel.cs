using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // how a value on the second page reads: plain values that change are highlighted, the rest keep their verdict color
    public enum Tone {
        Plain,
        Passed,
        Failed,
    }

    // a value on the second page of What If, before and after, or only before when it stays the same
    public readonly struct Change {
        public readonly string name;
        public readonly string before;
        public readonly string after;
        public readonly Tone beforeTone;
        public readonly Tone afterTone;

        public bool Changed => after != null;

        public Change(string name, string before, string after = null, Tone beforeTone = Tone.Plain, Tone afterTone = Tone.Plain) {
            this.name = name;
            this.before = before;
            this.after = after;
            this.beforeTone = beforeTone;
            this.afterTone = afterTone;
        }
    }

    // the What If mode, an inset panel over the lens: settings to try on the first page, then how they change the
    // decision on the second. it only shows what it's given, working out the what if is left to whoever opens it:
    // fill the first page after Open, the second when ViewingChanges fires, and write it into the scene on Applied
    public class WhatIfPanel {

        // just before the second page shows, so it can be filled in
        public event Action ViewingChanges;

        // after the panel has closed
        public event Action Applied;

        // after the panel has closed from its close button, without applying
        public event Action Cancelled;

        private readonly VisualElement panel;
        private readonly VisualElement settingsPage;
        private readonly VisualElement changesPage;
        private readonly UQueryState<Label> subjectLabels;
        private readonly Label settingsTitle;
        private readonly VisualElement settingRows;
        private readonly VisualElement positionRows;
        private readonly VisualElement computedRows;
        private readonly VisualElement whatIfCard;
        private readonly Label originalTarget;
        private readonly Label whatIfTarget;
        private readonly VisualElement editedRows;
        private readonly VisualElement conditionRows;

        public bool IsOpen => !panel.ClassListContains("is-hidden");

        public WhatIfPanel(VisualElement root) {
            panel = root.Q("what-if");
            settingsPage = root.Q("what-if-settings");
            changesPage = root.Q("what-if-changes");
            subjectLabels = root.Query<Label>(className: "what-if__subject").Build();
            settingsTitle = root.Q<Label>("what-if-settings-title");
            settingRows = root.Q("what-if-setting-rows");
            positionRows = root.Q("what-if-position-rows");
            computedRows = root.Q("what-if-computed-rows");
            whatIfCard = root.Q("what-if-card");
            originalTarget = root.Q<Label>("original-target");
            whatIfTarget = root.Q<Label>("what-if-target");
            editedRows = root.Q("what-if-edited-rows");
            conditionRows = root.Q("what-if-condition-rows");

            root.Q<Button>("what-if-view-changes").clicked += ViewChanges;
            root.Q<Button>("what-if-back").clicked += () => ShowPage(settingsPage);
            root.Q<Button>("what-if-apply").clicked += Apply;
            root.Q<Button>("what-if-close").clicked += Cancel;
        }

        // on the first page with nothing in it, settingsTitle heads the numbers, like a component in the Inspector
        public void Open(string subject, string settingsTitle) {
            subjectLabels.ForEach(label => label.text = subject);
            this.settingsTitle.text = settingsTitle;
            settingRows.Clear();
            positionRows.Clear();
            computedRows.Clear();

            ShowPage(settingsPage);
            panel.RemoveFromClassList("is-hidden");
        }

        public void Close() {
            panel.AddToClassList("is-hidden");
        }

        // first page. the fields come back so their values can be read and watched

        public FloatField AddNumber(string label, float value) {
            return AddSetting(new FloatField(label) { value = value });
        }

        public IntegerField AddWholeNumber(string label, int value) {
            return AddSetting(new IntegerField(label) { value = value });
        }

        public Vector3Field AddPosition(string label, Vector3 value) {
            Vector3Field field = new Vector3Field(label) { value = value };
            field.AddToClassList("what-if__position");
            positionRows.Add(FieldRow(field));
            return field;
        }

        // replaces what was there, so it can be called again whenever a setting changes
        public void ShowComputed(IEnumerable<Condition> conditions, string target) {
            computedRows.Clear();
            foreach (Condition condition in conditions) {
                computedRows.Add(LensRow.New(condition.name,
                    condition.passed ? "Passed" : "Failed",
                    condition.detail,
                    condition.passed ? "is-passed" : "is-failed"));
            }
            computedRows.Add(LensRow.New("Target", target ?? "None", valueClass: "lens__badge"));
        }

        // second page

        public void ShowComparison(string original, string whatIf, IEnumerable<Change> edited, IEnumerable<Change> conditions) {
            originalTarget.text = original ?? "None";
            whatIfTarget.text = whatIf ?? "None";
            whatIfCard.EnableInClassList("what-if__card--changed", original != whatIf);

            FillChanges(editedRows, edited);
            FillChanges(conditionRows, conditions);
        }

        private T AddSetting<T>(T field) where T : VisualElement {
            field.AddToClassList("what-if__number");
            settingRows.Add(FieldRow(field));
            return field;
        }

        private static VisualElement FieldRow(VisualElement field) {
            VisualElement row = new VisualElement();
            row.AddToClassList("lens__row");
            row.AddToClassList("lens__row--field");
            row.Add(field);
            return row;
        }

        private static void FillChanges(VisualElement rows, IEnumerable<Change> changes) {
            rows.Clear();
            foreach (Change change in changes) {
                Label badge = LensRow.Styled(new Label(change.Changed ? "Changed" : "Unchanged"),
                    change.Changed ? "lens__badge lens__badge--changed" : "lens__badge lens__badge--quiet");
                rows.Add(LensRow.New(change.name, badge, ChangeDetail(change)));
            }
        }

        // "before → after", the after highlighted unless it has a verdict color of its own
        private static VisualElement ChangeDetail(Change change) {
            VisualElement detail = new VisualElement();
            detail.AddToClassList("what-if__change");
            detail.Add(LensRow.Styled(new Label(change.before), "caption " + ToneClass(change.beforeTone)));

            if (change.Changed) {
                detail.Add(LensRow.Styled(new Label("→"), "caption what-if__arrow"));
                string afterClass = change.afterTone == Tone.Plain ? "is-changed" : ToneClass(change.afterTone);
                detail.Add(LensRow.Styled(new Label(change.after), "caption " + afterClass));
            }
            return detail;
        }

        private static string ToneClass(Tone tone) {
            switch (tone) {
                case Tone.Passed: return "is-passed";
                case Tone.Failed: return "is-failed";
                default: return null;
            }
        }

        private void ViewChanges() {
            ViewingChanges?.Invoke();
            ShowPage(changesPage);
        }

        private void Apply() {
            Close();
            Applied?.Invoke();
        }

        private void Cancel() {
            Close();
            Cancelled?.Invoke();
        }

        private void ShowPage(VisualElement page) {
            settingsPage.EnableInClassList("is-hidden", page != settingsPage);
            changesPage.EnableInClassList("is-hidden", page != changesPage);
        }
    }
}
