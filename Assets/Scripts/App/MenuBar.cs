using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the menus across the top. an item runs its action, shows its shortcut and is greyed out while it can't run
    public class MenuBar {

        private class Item {
            public string menu;
            public string name;
            public string shortcut;
            public Action run;
            public Func<bool> enabled;

            public bool CanRun => run != null && (enabled == null || enabled());
        }

        private readonly VisualElement window;
        private readonly VisualElement list;
        private readonly List<Item> items = new List<Item>();
        private Label open;

        // what each title or other opener shows, by the menu name its items are added under
        private readonly Dictionary<Label, string> menuOf = new Dictionary<Label, string>();

        // window is the element that fills the app, which the open menu is laid over
        public MenuBar(VisualElement window) {
            this.window = window;

            list = new VisualElement();
            list.AddToClassList("menu");
            list.AddToClassList("is-hidden");
            window.Add(list);

            foreach (Label title in window.Query<Label>(className: "menu-bar__item").ToList()) {
                menuOf[title] = title.text;
                title.RegisterCallback<PointerDownEvent>(evt => Show(open == title ? null : title));
                // with one menu open, moving along the bar opens the others
                title.RegisterCallback<PointerEnterEvent>(evt => {
                    if (open != null) {
                        Show(title);
                    }
                });
            }

            // a press anywhere else closes it
            window.RegisterCallback<PointerDownEvent>(CloseIfOutside, TrickleDown.TrickleDown);

            // keys go to the panel when nothing has the keyboard. the panel outlives the scene, so stop listening
            // when the scene goes, or the next scene's keys would still run this one's actions
            VisualElement panel = window.panel.visualTree;
            panel.RegisterCallback<KeyDownEvent>(RunShortcut, TrickleDown.TrickleDown);
            window.RegisterCallback<DetachFromPanelEvent>(
                evt => panel.UnregisterCallback<KeyDownEvent>(RunShortcut, TrickleDown.TrickleDown));
        }

        // no action leaves the item greyed out for good. menu is the title it goes under
        public void Add(string menu, string name, string shortcut = null, Action run = null, Func<bool> enabled = null) {
            items.Add(new Item { menu = menu, name = name, shortcut = shortcut, run = run, enabled = enabled });
        }

        // a line between groups of items
        public void AddSeparator(string menu) {
            Add(menu, null);
        }

        // something outside the bar that opens one of its menus under itself, like the + over the hierarchy
        public void AddOpener(Label opener, string menu) {
            menuOf[opener] = menu;
            opener.RegisterCallback<PointerDownEvent>(evt => Show(open == opener ? null : opener));
        }

        // a key that does something without being listed in a menu, like the tool keys
        public void AddShortcut(string shortcut, Action run) {
            Add(null, null, shortcut, run);
        }

        // null closes whichever is open
        private void Show(Label title) {
            if (open != null) {
                open.RemoveFromClassList("menu-bar__item--open");
            }
            open = title;
            list.EnableInClassList("is-hidden", title == null);
            if (title == null) {
                return;
            }

            title.AddToClassList("menu-bar__item--open");
            list.style.left = title.worldBound.xMin - window.worldBound.xMin;
            list.style.top = title.worldBound.yMax - window.worldBound.yMin;

            list.Clear();
            foreach (Item item in items) {
                if (item.menu == menuOf[title]) {
                    list.Add(item.name != null ? Row(item) : LensRow.Styled(new VisualElement(), "menu__separator"));
                }
            }
        }

        private VisualElement Row(Item item) {
            VisualElement row = new VisualElement();
            row.AddToClassList("menu__item");
            row.EnableInClassList("menu__item--off", !item.CanRun);
            row.Add(new Label(item.name));

            Label shortcut = new Label(item.shortcut);
            shortcut.AddToClassList("menu__shortcut");
            row.Add(shortcut);

            row.RegisterCallback<PointerDownEvent>(evt => {
                if (item.CanRun) {
                    Show(null);
                    item.run();
                }
            });
            return row;
        }

        private void CloseIfOutside(PointerDownEvent evt) {
            VisualElement pressed = evt.target as VisualElement;
            if (open != null && pressed != null && !list.Contains(pressed) && !(pressed is Label label && menuOf.ContainsKey(label))) {
                Show(null);
            }
        }

        private void RunShortcut(KeyDownEvent evt) {
            // keys typed into a field belong to the field
            if (evt.target is TextElement) {
                return;
            }

            foreach (Item item in items) {
                if (item.shortcut != null && item.CanRun && Matches(item.shortcut, evt)) {
                    item.run();
                    evt.StopPropagation();
                    return;
                }
            }
        }

        // "Ctrl+Shift+Z" against the key that went down and what was held with it
        private static bool Matches(string shortcut, KeyDownEvent evt) {
            string[] parts = shortcut.Split('+');
            string key = parts[parts.Length - 1];
            if (key.Length == 1 && char.IsDigit(key[0])) {
                key = "Alpha" + key;
            }

            return evt.keyCode.ToString() == key
                && evt.actionKey == shortcut.Contains("Ctrl")
                && evt.shiftKey == shortcut.Contains("Shift")
                && evt.altKey == shortcut.Contains("Alt");
        }
    }
}
