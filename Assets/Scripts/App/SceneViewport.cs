using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // what dragging an object in a scene view does to it
    public enum SceneTool {
        Move,
        Rotate,
        Scale,
    }

    // a view of the scene: its camera draws inside the area, a click picks an object
    // and dragging one moves, turns or sizes it, depending on the tool
    public class SceneViewport {

        // a view narrower than this sees more top to bottom instead, so the sides of the scene stay in view
        private const float NARROWEST_ASPECT = 1f;

        // how far the pointer goes before a press becomes a drag, so a click to select never nudges the object
        private const float DRAG_START = 4f;
        private const float DEGREES_PER_PIXEL = 0.5f;
        private const float SCALE_PER_PIXEL = 0.005f;
        private const float SMALLEST_SCALE = 0.1f;

        private readonly VisualElement area;
        private readonly Camera camera;

        // how the camera was set up in the scene, before any fitting or looking down
        private readonly float fieldOfView;
        private readonly Vector3 position;
        private readonly Quaternion rotation;

        private int layers = ~0;
        private SceneViewport split;
        private SceneTool tool;
        private bool interactive = true;
        private bool topDown;
        private float topDownSize;

        private GameObject pressed;
        private Vector2 pressedAt;
        private Vector3 grabOffset;
        private bool dragging;

        // null over empty ground
        public event Action<GameObject> Clicked;

        // off in the Game tab, where the scene is only looked at
        public bool Interactive {
            get => interactive;
            set {
                interactive = value;
                if (split != null) {
                    split.Interactive = value;
                }
            }
        }

        public SceneViewport(VisualElement area, Camera camera) : this(area, camera, camera.fieldOfView) {
        }

        private SceneViewport(VisualElement area, Camera camera, float fieldOfView) {
            this.area = area;
            this.camera = camera;
            this.fieldOfView = fieldOfView;
            position = camera.transform.position;
            rotation = camera.transform.rotation;

            // layout may already be done, and then no geometry event comes
            FitCamera();
            area.RegisterCallback<GeometryChangedEvent>(evt => FitCamera());

            area.RegisterCallback<PointerDownEvent>(Press);
            area.RegisterCallback<PointerMoveEvent>(Drag);
            area.RegisterCallback<PointerUpEvent>(Release);
            area.RegisterCallback<PointerCaptureOutEvent>(evt => pressed = null);
        }

        public SceneTool Tool {
            get => tool;
            set {
                tool = value;
                if (split != null) {
                    split.Tool = value;
                }
            }
        }

        // looks straight down on the same stretch of ground, like the Scene view's 2D button
        public bool TopDown {
            get => topDown;
            set {
                topDown = value;
                Aim();
                FitCamera();
                if (split != null) {
                    split.TopDown = value;
                }
            }
        }

        // a second view from the same place that only sees the given layers, which this one stops seeing,
        // to show a copy of the scene kept on those layers beside the real one
        public SceneViewport Split(VisualElement otherArea, int otherLayers) {
            Camera other = UnityEngine.Object.Instantiate(camera, camera.transform.parent);
            other.name = camera.name + " (Split)";
            other.tag = "Untagged";
            if (other.TryGetComponent(out AudioListener listener)) {
                UnityEngine.Object.Destroy(listener);
            }

            layers &= ~otherLayers;
            camera.cullingMask = layers;
            other.cullingMask = otherLayers;

            split = new SceneViewport(otherArea, other, fieldOfView);
            split.layers = otherLayers;
            return split;
        }

        // off while the area is hidden, as the camera has nowhere to draw
        public void Show(bool showing) {
            camera.enabled = showing;
        }

        private void Press(PointerDownEvent evt) {
            if (!interactive) {
                return;
            }

            // a field still being typed in would not follow what the drag changes
            area.focusController?.focusedElement?.Blur();

            GameObject picked = ObjectAt(evt.localPosition);
            Clicked?.Invoke(picked);
            if (picked == null || evt.button != 0) {
                return;
            }

            // remember where on the object it was grabbed, so it doesn't jump under the pointer
            pressed = picked;
            pressedAt = evt.localPosition;
            grabOffset = picked.transform.position - GroundPointAt(evt.localPosition, picked.transform.position.y);
            dragging = false;
            area.CapturePointer(evt.pointerId);
        }

        private void Drag(PointerMoveEvent evt) {
            if (pressed == null) {
                return;
            }
            if (!dragging && Vector2.Distance(evt.localPosition, pressedAt) < DRAG_START) {
                return;
            }
            dragging = true;

            Transform moved = pressed.transform;
            if (tool == SceneTool.Move) {
                // height is copied over exactly so rounding never lifts or sinks the object
                float height = moved.position.y;
                Vector3 point = GroundPointAt(evt.localPosition, height) + grabOffset;
                moved.position = new Vector3(point.x, height, point.z);
            } else if (tool == SceneTool.Rotate) {
                moved.Rotate(0f, -evt.deltaPosition.x * DEGREES_PER_PIXEL, 0f, Space.World);
            } else {
                // up for bigger, down for smaller
                Vector3 scaled = moved.localScale * (1f - evt.deltaPosition.y * SCALE_PER_PIXEL);
                moved.localScale = Vector3.Max(scaled, Vector3.one * SMALLEST_SCALE);
            }
        }

        private void Release(PointerUpEvent evt) {
            if (pressed != null) {
                pressed = null;
                area.ReleasePointer(evt.pointerId);
            }
        }

        private GameObject ObjectAt(Vector2 point) {
            if (Physics.Raycast(RayAt(point), out RaycastHit hit, Mathf.Infinity, layers)) {
                return hit.collider.transform.root.gameObject;
            }
            return null;
        }

        // where the pointer's ray crosses the flat plane at this height
        private Vector3 GroundPointAt(Vector2 point, float height) {
            Ray ray = RayAt(point);
            new Plane(Vector3.up, new Vector3(0f, height, 0f)).Raycast(ray, out float distance);
            return ray.GetPoint(distance);
        }

        private Ray RayAt(Vector2 point) {
            Rect size = area.contentRect;
            return camera.ViewportPointToRay(new Vector3(point.x / size.width, 1f - point.y / size.height, 0f));
        }

        private void Aim() {
            camera.orthographic = topDown;
            camera.transform.SetPositionAndRotation(position, rotation);
            if (!topDown) {
                return;
            }

            // above the spot the camera was looking at, as far from it as before
            Ray forward = new Ray(position, rotation * Vector3.forward);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(forward, out float distance)) {
                distance = camera.farClipPlane * 0.5f;
            }
            camera.transform.SetPositionAndRotation(forward.GetPoint(distance) + Vector3.up * distance, Quaternion.Euler(90f, 0f, 0f));
            topDownSize = distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        // keeps the 3D view inside this area instead of behind the whole window
        private void FitCamera() {
            if (area.panel == null) {
                return;
            }

            Rect view = area.worldBound;
            Rect window = area.panel.visualTree.worldBound;

            // sizes are NaN before the first layout, and NaN > 0 is false
            bool laidOut = view.width > 0f && view.height > 0f;
            if (!laidOut) {
                return;
            }

            // ui y goes down, camera y goes up
            camera.rect = new Rect(
                view.xMin / window.width,
                1f - view.yMax / window.height,
                view.width / window.width,
                view.height / window.height);

            float stretch = Mathf.Max(1f, NARROWEST_ASPECT * view.height / view.width);
            float halfAngle = Mathf.Atan(Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * stretch);
            camera.fieldOfView = halfAngle * 2f * Mathf.Rad2Deg;
            if (topDown) {
                camera.orthographicSize = topDownSize * stretch;
            }
        }
    }
}
