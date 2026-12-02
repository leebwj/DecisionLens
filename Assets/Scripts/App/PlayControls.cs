using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // play, pause and step, like the editor's. the scene stands still until Play is pressed,
    // but decisions are worked out either way
    public class PlayControls {

        private readonly VisualElement play;
        private readonly VisualElement pause;

        // the frame a step ends on, -1 when not stepping
        private int stepEnds = -1;

        public bool Playing { get; private set; }
        public bool Paused { get; private set; }

        public PlayControls(VisualElement root) {
            play = root.Q("play");
            pause = root.Q("pause");
            play.RegisterCallback<PointerDownEvent>(evt => TogglePlay());
            pause.RegisterCallback<PointerDownEvent>(evt => TogglePause());
            root.Q("step").RegisterCallback<PointerDownEvent>(evt => Step());
            Apply();
        }

        // stopping puts every animation back at its start. pause pressed beforehand makes it start paused
        public void TogglePlay() {
            Playing = !Playing;
            if (!Playing) {
                Paused = false;
                foreach (Animator animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)) {
                    animator.Rebind();
                    animator.Update(0f);
                }
            }
            Apply();
        }

        public void TogglePause() {
            Paused = !Paused;
            Apply();
        }

        // one frame forward, then paused
        public void Step() {
            if (!Playing) {
                return;
            }
            Paused = true;
            Apply();
            Time.timeScale = 1f;
            stepEnds = Time.frameCount + 1;
        }

        // every frame, after animations have moved
        public void Update() {
            if (stepEnds >= 0 && Time.frameCount >= stepEnds) {
                stepEnds = -1;
                Apply();
            }
        }

        private void Apply() {
            Time.timeScale = Playing && !Paused ? 1f : 0f;
            play.EnableInClassList("toolbar__button--on", Playing);
            pause.EnableInClassList("toolbar__button--on", Paused);
        }
    }
}
