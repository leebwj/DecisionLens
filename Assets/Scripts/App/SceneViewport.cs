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
    // and dragging one moves, turns or sizes it, depending on the tool.
    // the wheel zooms, the right button orbits and the middle button pans, as in the editor's Scene view
    public class SceneViewport {

        // a view narrower than this sees more top to bottom instead, so the sides of the scene stay in view
        private const float NARROWEST_ASPECT = 1f;

        // how far the pointer goes before a press becomes a drag, so a click to select never nudges the object
        private const float DRAG_START = 4f;
        private const float DEGREES_PER_PIXEL = 0.5f;
        private const float SCALE_PER_PIXEL = 0.005f;
        private const float SMALLEST_SCALE = 0.1f;

        private const float ORBIT_DEGREES_PER_PIXEL = 0.3f;
        private const float ZOOM_PER_NOTCH = 1.1f;
        private const float NEAREST = 3f;
        private const float FARTHEST = 150f;

        // how far the view tilts, from nearly level with the ground to straight down, so it never flips over
        private const float FLATTEST = 15f;
        private const float STEEPEST = 89f;

        private enum Looking {
            No,
            Orbit,
            Pan,
        }

        private readonly VisualElement area;
        private readonly Camera camera;

        // the scene's own camera, which the Game tab looks through. null for a split view
        private readonly Camera gameCamera;

        // how the scene's camera was set up, before any fitting or looking around
        private readonly float fieldOfView;
        private readonly Vector3 homePosition;
        private readonly Quaternion homeRotation;

        private int layers = ~0;
        private SceneViewport split;

        // the view a split one was split from, which it follows
        private SceneViewport lead;

        private SceneTool tool;
        private bool interactive = true;
        private bool game;
        private bool topDown;
        private float topDownSize;

        // where the camera was before it went above the scene, and where it then started from up there
        private Vector3 perspectivePosition;
        private Quaternion perspectiveRotation;
        private Vector3 topDownStart;

        private GameObject pressed;
        private Vector2 pressedAt;
        private Vector3 grabOffset;
        private bool dragging;

        private Looking looking;
        private Vector3 grabbedGround;

        // said over the Game tab while the scene's camera is switched off
        private readonly Label noCamera = new Label("No cameras rendering");

        // null over empty ground
        public event Action<GameObject> Clicked;

        // off in the scene view while a What If is open, so only the preview beside it changes. looking around still works
        public bool Editable { get; set; } = true;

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

        // the view looks through a camera of its own, a copy kept under holder and out of the scene,
        // so looking around never moves the camera the game is seen through
        public SceneViewport(VisualElement area, Camera gameCamera, Transform holder)
            : this(area, Copy(gameCamera, holder, "Scene Camera"), gameCamera.fieldOfView) {
            this.gameCamera = gameCamera;
            gameCamera.enabled = false;
            FitCamera();

            noCamera.AddToClassList("caption");
            noCamera.pickingMode = PickingMode.Ignore;
        }

        private SceneViewport(VisualElement area, Camera camera, float fieldOfView) {
            this.area = area;
            this.camera = camera;
            this.fieldOfView = fieldOfView;
            homePosition = camera.transform.position;
            homeRotation = camera.transform.rotation;

            // layout may already be done, and then no geometry event comes
            FitCamera();
            area.RegisterCallback<GeometryChangedEvent>(evt => FitCamera());

            area.RegisterCallback<PointerDownEvent>(Press);
            area.RegisterCallback<PointerMoveEvent>(Drag);
            area.RegisterCallback<PointerUpEvent>(Release);
            area.RegisterCallback<WheelEvent>(Scroll);
            area.RegisterCallback<PointerCaptureOutEvent>(evt => {
                pressed = null;
                looking = Looking.No;
            });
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
                if (value == topDown) {
                    return;
                }
                topDown = value;
                camera.orthographic = value;

                if (value) {
                    perspectivePosition = camera.transform.position;
                    perspectiveRotation = camera.transform.rotation;

                    // above the spot the camera was looking at, as far from it as before
                    Vector3 spot = LookedAt();
                    float distance = Vector3.Distance(camera.transform.position, spot);
                    topDownSize = distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
                    camera.transform.SetPositionAndRotation(spot + Vector3.up * distance, Quaternion.Euler(90f, 0f, 0f));
                    topDownStart = camera.transform.position;
                } else {
                    // back where it was, carried along by any panning done from above
                    Vector3 panned = camera.transform.position - topDownStart;
                    camera.transform.SetPositionAndRotation(perspectivePosition + panned, perspectiveRotation);
                }
                ViewChanged();
            }
        }

        // the Game tab: what the scene's own camera sees
        public bool Game {
            get => game;
            set {
                game = value;
                camera.enabled = !value;
                gameCamera.enabled = value;
            }
        }

        // a second view from the same place that only sees the given layers, which this one stops seeing,
        // to show a copy of the scene kept on those layers beside the real one
        public SceneViewport Split(VisualElement otherArea, int otherLayers) {
            Camera other = Copy(camera, camera.transform.parent, camera.name + " (Split)");

            layers &= ~otherLayers;
            camera.cullingMask = layers;
            gameCamera.cullingMask = layers;
            other.cullingMask = otherLayers;

            split = new SceneViewport(otherArea, other, fieldOfView);
            split.layers = otherLayers;
            split.lead = this;
            return split;
        }

        // off while the area is hidden, as the camera has nowhere to draw
        public void Show(bool showing) {
            camera.enabled = showing;
        }

        // puts something in the middle of the view. given nothing, goes back to how the scene's camera was set up.
        // the Game tab is only looked at, so there it does nothing
        public void Frame(GameObject target) {
            if (!interactive) {
                return;
            }
            if (target != null) {
                Vector3 spot = target.transform.position;
                spot.y = 0f;
                camera.transform.position += spot - LookedAt();
                ViewChanged();
                return;
            }

            bool wasTopDown = topDown;
            topDown = false;
            camera.orthographic = false;
            camera.transform.SetPositionAndRotation(homePosition, homeRotation);
            ViewChanged();
            TopDown = wasTopDown;
        }

        // every frame. the Game tab is black when the scene's camera is switched off, as in the editor
        public void Update() {
            bool nothingToSee = game && !gameCamera.gameObject.activeInHierarchy;
            if (nothingToSee == (noCamera.parent == null)) {
                area.EnableInClassList("scene__viewport--no-camera", nothingToSee);
                if (nothingToSee) {
                    area.Add(noCamera);
                } else {
                    noCamera.RemoveFromHierarchy();
                }
            }
        }

        private static Camera Copy(Camera original, Transform parent, string name) {
            Transform from = original.transform;
            Camera copy = UnityEngine.Object.Instantiate(original, from.position, from.rotation, parent);
            copy.name = name;
            copy.tag = "Untagged";
            if (copy.TryGetComponent(out AudioListener listener)) {
                UnityEngine.Object.Destroy(listener);
            }
            return copy;
        }

        private void Press(PointerDownEvent evt) {
            if (!interactive) {
                return;
            }

            // a field still being typed in would not follow what the drag changes
            area.focusController?.focusedElement?.Blur();

            // the right button or Alt orbits, the middle button or Ctrl and Alt pans.
            // from straight above there is nothing to orbit around, so there both pan
            if (evt.button != 0 || evt.altKey) {
                bool pans = topDown || evt.button == 2 || (evt.altKey && evt.actionKey);
                if (!pans || GroundPointAt(evt.localPosition, 0f, out grabbedGround)) {
                    looking = pans ? Looking.Pan : Looking.Orbit;
                    area.CapturePointer(evt.pointerId);
                }
                return;
            }

            if (!Editable) {
                return;
            }

            GameObject picked = ObjectAt(evt.localPosition);
            Clicked?.Invoke(picked);
            if (picked == null || !GroundPointAt(evt.localPosition, picked.transform.position.y, out Vector3 grabbed)) {
                return;
            }

            // remember where on the object it was grabbed, so it doesn't jump under the pointer
            pressed = picked;
            pressedAt = evt.localPosition;
            grabOffset = picked.transform.position - grabbed;
            dragging = false;
            area.CapturePointer(evt.pointerId);
        }

        private void Drag(PointerMoveEvent evt) {
            if (looking == Looking.Orbit) {
                (lead ?? this).Orbit(evt.deltaPosition);
                return;
            }
            if (looking == Looking.Pan) {
                // the ground slides along so the spot that was grabbed stays under the pointer
                if (GroundPointAt(evt.localPosition, 0f, out Vector3 under)) {
                    (lead ?? this).Slide(grabbedGround - under);
                }
                return;
            }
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
                if (GroundPointAt(evt.localPosition, height, out Vector3 point)) {
                    moved.position = new Vector3(point.x + grabOffset.x, height, point.z + grabOffset.z);
                }
            } else if (tool == SceneTool.Rotate) {
                moved.Rotate(0f, -evt.deltaPosition.x * DEGREES_PER_PIXEL, 0f, Space.World);
            } else {
                // up for bigger, down for smaller
                Vector3 scaled = moved.localScale * (1f - evt.deltaPosition.y * SCALE_PER_PIXEL);
                moved.localScale = Vector3.Max(scaled, Vector3.one * SMALLEST_SCALE);
            }
        }

        private void Release(PointerUpEvent evt) {
            if (pressed != null || looking != Looking.No) {
                pressed = null;
                looking = Looking.No;
                area.ReleasePointer(evt.pointerId);
            }
        }

        private void Scroll(WheelEvent evt) {
            if (interactive) {
                // a notch of the wheel reports more than 1, a touchpad a little at a time
                (lead ?? this).Zoom(Mathf.Clamp(evt.delta.y, -1f, 1f));
                evt.StopPropagation();
            }
        }

        // round the spot in the middle of the view
        private void Orbit(Vector2 pixels) {
            Vector3 spot = LookedAt();
            Transform view = camera.transform;
            view.RotateAround(spot, Vector3.up, pixels.x * ORBIT_DEGREES_PER_PIXEL);

            float tilt = view.eulerAngles.x;
            float turn = Mathf.Clamp(tilt + pixels.y * ORBIT_DEGREES_PER_PIXEL, FLATTEST, STEEPEST) - tilt;
            view.RotateAround(spot, view.right, turn);
            ViewChanged();
        }

        // a pointer near the horizon is over ground far away, which one move should not jump to
        private void Slide(Vector3 along) {
            camera.transform.position += Vector3.ClampMagnitude(along, FARTHEST);
            ViewChanged();
        }

        // above zero moves away, below zero moves in
        private void Zoom(float notches) {
            float factor = Mathf.Pow(ZOOM_PER_NOTCH, notches);
            float tangent = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);

            if (topDown) {
                topDownSize = Mathf.Clamp(topDownSize * factor, NEAREST * tangent, FARTHEST * tangent);
            } else {
                Vector3 spot = LookedAt();
                float distance = Mathf.Clamp(Vector3.Distance(camera.transform.position, spot) * factor, NEAREST, FARTHEST);
                camera.transform.position = spot - camera.transform.forward * distance;
            }
            ViewChanged();
        }

        // the spot on the ground in the middle of the view
        private Vector3 LookedAt() {
            Ray forward = new Ray(camera.transform.position, camera.transform.forward);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(forward, out float distance)) {
                distance = camera.farClipPlane * 0.5f;
            }
            return forward.GetPoint(distance);
        }

        private void ViewChanged() {
            FitCamera();
            if (split != null) {
                split.Follow(this);
            }
        }

        private void Follow(SceneViewport other) {
            camera.transform.SetPositionAndRotation(other.camera.transform.position, other.camera.transform.rotation);
            camera.orthographic = other.camera.orthographic;
            topDown = other.topDown;
            topDownSize = other.topDownSize;
            FitCamera();
        }

        private GameObject ObjectAt(Vector2 point) {
            if (Physics.Raycast(RayAt(point), out RaycastHit hit, Mathf.Infinity, layers)) {
                return hit.collider.transform.root.gameObject;
            }
            return null;
        }

        // where the pointer's ray crosses the flat plane at this height. false above the horizon, where it never does
        private bool GroundPointAt(Vector2 point, float height, out Vector3 spot) {
            Ray ray = RayAt(point);
            bool crosses = new Plane(Vector3.up, new Vector3(0f, height, 0f)).Raycast(ray, out float distance);
            spot = ray.GetPoint(distance);
            return crosses;
        }

        private Ray RayAt(Vector2 point) {
            Rect size = area.contentRect;
            return camera.ViewportPointToRay(new Vector3(point.x / size.width, 1f - point.y / size.height, 0f));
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
            Rect drawn = new Rect(
                view.xMin / window.width,
                1f - view.yMax / window.height,
                view.width / window.width,
                view.height / window.height);

            float stretch = Mathf.Max(1f, NARROWEST_ASPECT * view.height / view.width);
            float halfAngle = Mathf.Atan(Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * stretch);

            camera.rect = drawn;
            camera.fieldOfView = halfAngle * 2f * Mathf.Rad2Deg;
            if (topDown) {
                camera.orthographicSize = topDownSize * stretch;
            }
            if (gameCamera != null) {
                gameCamera.rect = drawn;
                gameCamera.fieldOfView = halfAngle * 2f * Mathf.Rad2Deg;
            }
        }
    }
}
