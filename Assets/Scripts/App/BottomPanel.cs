using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the panel under the scene view that holds the Project and Console tabs.
    // its top edge drags to resize it, and the button on its tab strip folds it down to the tabs and back
    public class BottomPanel {

        // how much of the scene views a drag always leaves
        private const float LEAST_SCENE = 320f;

        // unfolding never opens it to less than this, however small it was dragged before
        private const float LEAST_OPEN = 80f;

        private readonly VisualElement panel;
        private readonly VisualElement tabStrip;
        private readonly VisualElement sceneViews;

        // the height to unfold to, its own until it has been folded once
        private float openHeight;

        private bool dragging;
        private float grabbedAt;
        private float heightWhenGrabbed;
        private float tallest;

        public BottomPanel(VisualElement root) {
            panel = root.Q("bottom");
            tabStrip = panel.Q(className: "tab-strip");
            sceneViews = root.Q(className: "scene__views");
            panel.RegisterCallback<GeometryChangedEvent>(evt => {
                if (!IsFolded) {
                    openHeight = evt.newRect.height;
                }
            });

            VisualElement edge = root.Q("bottom-resize");
            edge.RegisterCallback<PointerDownEvent>(evt => Grab(edge, evt));
            edge.RegisterCallback<PointerMoveEvent>(Drag);
            edge.RegisterCallback<PointerUpEvent>(evt => LetGo(edge, evt));
            edge.RegisterCallback<PointerCaptureOutEvent>(evt => dragging = false);

            root.Q("bottom-toggle").RegisterCallback<PointerDownEvent>(evt => Fold(!IsFolded));

            // a tab pressed while folded opens the panel on it
            root.Q("tab-project").RegisterCallback<PointerDownEvent>(evt => Fold(false));
            root.Q("tab-console").RegisterCallback<PointerDownEvent>(evt => Fold(false));
        }

        private bool IsFolded => panel.ClassListContains("project--folded");

        private void Fold(bool folded) {
            if (folded != IsFolded) {
                SetHeight(folded ? tabStrip.resolvedStyle.height : Mathf.Max(openHeight, LEAST_OPEN));
            }
        }

        private void Grab(VisualElement edge, PointerDownEvent evt) {
            dragging = true;
            grabbedAt = evt.position.y;
            heightWhenGrabbed = panel.resolvedStyle.height;
            tallest = heightWhenGrabbed + Mathf.Max(0f, sceneViews.resolvedStyle.height - LEAST_SCENE);
            edge.CapturePointer(evt.pointerId);
        }

        private void Drag(PointerMoveEvent evt) {
            if (dragging) {
                float height = heightWhenGrabbed + grabbedAt - evt.position.y;
                SetHeight(Mathf.Clamp(height, tabStrip.resolvedStyle.height, tallest));
            }
        }

        private void LetGo(VisualElement edge, PointerUpEvent evt) {
            if (dragging) {
                dragging = false;
                edge.ReleasePointer(evt.pointerId);
            }
        }

        // dragged all the way down counts as folded, so the button and the tabs open it again
        private void SetHeight(float height) {
            panel.EnableInClassList("project--folded", height <= tabStrip.resolvedStyle.height + 1f);
            panel.style.height = height;
        }
    }
}
