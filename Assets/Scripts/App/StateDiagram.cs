using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the resting state on top with the other states in a row under it. dashed elbow lines, like the scene's
    // gizmos, run down from rest into each state and back up into rest, the transition taken last in blue
    [UxmlElement]
    public partial class StateDiagram : VisualElement {

        private const float DASH = 4f;
        private const float GAP = 3f;
        private const float LINE_WIDTH = 1f;
        private const float ARROW_LENGTH = 4f;
        private const float ARROW_HALF_WIDTH = 4f;

        // how far in from a state's outer edge its line back to rest starts, as a share of its width
        private const float BACK_INSET = 0.15f;

        private static readonly CustomStyleProperty<Color> LineColorProperty = new CustomStyleProperty<Color>("--line-color");
        private static readonly CustomStyleProperty<Color> TakenLineColorProperty = new CustomStyleProperty<Color>("--taken-line-color");

        private struct Line {
            public string from;
            public string to;
            public Vector2[] points;

            public Line(string from, string to, params Vector2[] points) {
                this.from = from;
                this.to = to;
                this.points = points;
            }
        }

        private readonly VisualElement restRow;
        private readonly VisualElement stateRow;
        private readonly Dictionary<string, VisualElement> nodes = new Dictionary<string, VisualElement>();
        private readonly List<string> rowStates = new List<string>();
        private string resting;
        private string active;
        private string previous;

        // the token colors until the stylesheet resolves
        private Color lineColor = new Color32(0xBD, 0xBD, 0xBD, 0xFF);
        private Color takenLineColor = new Color32(0x7B, 0xAE, 0xFA, 0xFF);

        public StateDiagram() {
            AddToClassList("state-diagram");

            restRow = new VisualElement();
            restRow.AddToClassList("state-diagram__rest");
            Add(restRow);

            stateRow = new VisualElement();
            stateRow.AddToClassList("state-diagram__states");
            Add(stateRow);

            generateVisualContent += DrawLines;
            RegisterCallback<CustomStyleResolvedEvent>(evt => ReadLineColors(evt.customStyle));
            // lines are worked out from where the states sit, so a resize redraws them
            RegisterCallback<GeometryChangedEvent>(evt => MarkDirtyRepaint());
        }

        // only when the states themselves change, Mark is the one to call every frame
        public void Build(string restingState, IEnumerable<string> states) {
            restRow.Clear();
            stateRow.Clear();
            nodes.Clear();
            rowStates.Clear();
            resting = restingState;
            active = null;
            previous = null;

            restRow.Add(NewNode(restingState));
            foreach (string state in states) {
                rowStates.Add(state);
                stateRow.Add(NewNode(state));
            }
            MarkDirtyRepaint();
        }

        public void Mark(string activeState, string previousState) {
            if (activeState == active && previousState == previous) {
                return;
            }
            active = activeState;
            previous = previousState;

            foreach (KeyValuePair<string, VisualElement> node in nodes) {
                bool isActive = node.Key == active;
                bool isPrevious = !isActive && node.Key == previous;

                node.Value.EnableInClassList("state-node--active", isActive);
                node.Value.EnableInClassList("state-node--previous", isPrevious);
                node.Value.Q<Label>(className: "state-node__note-text").text =
                    isActive ? "Current state" : isPrevious ? "Previous state" : "";
            }
            MarkDirtyRepaint();
        }

        private VisualElement NewNode(string state) {
            VisualElement node = new VisualElement();
            node.AddToClassList("state-node");

            Label name = new Label(state);
            name.AddToClassList("state-node__name");
            node.Add(name);

            VisualElement note = new VisualElement();
            note.AddToClassList("state-node__note");
            node.Add(note);

            VisualElement dot = new VisualElement();
            dot.AddToClassList("state-node__dot");
            note.Add(dot);

            Label noteText = new Label();
            noteText.AddToClassList("state-node__note-text");
            note.Add(noteText);

            nodes[state] = node;
            return node;
        }

        private void ReadLineColors(ICustomStyle style) {
            if (style.TryGetValue(LineColorProperty, out Color color)) {
                lineColor = color;
            }
            if (style.TryGetValue(TakenLineColorProperty, out Color taken)) {
                takenLineColor = taken;
            }
            MarkDirtyRepaint();
        }

        private void DrawLines(MeshGenerationContext context) {
            if (resting == null || stateRow.childCount == 0) {
                return;
            }

            Rect rest = LocalRect(restRow[0]);
            Rect[] states = new Rect[stateRow.childCount];
            for (int i = 0; i < states.Length; i++) {
                states[i] = LocalRect(stateRow[i]);
            }

            List<Line> lines = new List<Line>();
            AddLinesDown(rest, states, lines);
            AddLinesBack(rest, states, lines);

            Painter2D painter = context.painter2D;
            painter.lineWidth = LINE_WIDTH;
            painter.lineCap = LineCap.Butt;

            // the taken line last so it sits on top of any it crosses
            foreach (Line line in lines) {
                if (!IsTaken(line)) {
                    Draw(painter, line, lineColor);
                }
            }
            foreach (Line line in lines) {
                if (IsTaken(line)) {
                    Draw(painter, line, takenLineColor);
                }
            }
        }

        private bool IsTaken(Line line) {
            return previous != null && line.from == previous && line.to == active;
        }

        // leaves rest's bottom at a point of its own for each state, then across and down into the state's top
        private void AddLinesDown(Rect rest, Rect[] states, List<Line> lines) {
            for (int i = 0; i < states.Length; i++) {
                Rect state = states[i];
                float startX = rest.xMin + rest.width * (i + 0.5f) / states.Length;
                float middleY = (rest.yMax + state.yMin) / 2f;

                lines.Add(new Line(resting, rowStates[i],
                    new Vector2(startX, rest.yMax),
                    new Vector2(startX, middleY),
                    new Vector2(state.center.x, middleY),
                    new Vector2(state.center.x, state.yMin)));
            }
        }

        // up from near a state's outer edge and across into rest's side, or straight up into rest's bottom when it
        // starts under rest. several on one side enter at different heights, the outermost highest, so none cross
        private void AddLinesBack(Rect rest, Rect[] states, List<Line> lines) {
            float[] startX = new float[states.Length];
            List<int> left = new List<int>();
            List<int> right = new List<int>();

            for (int i = 0; i < states.Length; i++) {
                Rect state = states[i];
                float inset = state.width * BACK_INSET;
                startX[i] = state.center.x > rest.center.x ? state.xMax - inset : state.xMin + inset;

                if (startX[i] < rest.xMin) {
                    left.Add(i);
                } else if (startX[i] > rest.xMax) {
                    right.Add(i);
                } else {
                    lines.Add(new Line(rowStates[i], resting,
                        new Vector2(startX[i], state.yMin),
                        new Vector2(startX[i], rest.yMax)));
                }
            }

            left.Sort((a, b) => startX[a].CompareTo(startX[b]));
            right.Sort((a, b) => startX[b].CompareTo(startX[a]));
            AddSideLines(left, rest, rest.xMin, states, startX, lines);
            AddSideLines(right, rest, rest.xMax, states, startX, lines);
        }

        private void AddSideLines(List<int> side, Rect rest, float edgeX, Rect[] states, float[] startX, List<Line> lines) {
            for (int j = 0; j < side.Count; j++) {
                int i = side[j];
                float y = rest.yMin + rest.height * (j + 1) / (side.Count + 1);

                lines.Add(new Line(rowStates[i], resting,
                    new Vector2(startX[i], states[i].yMin),
                    new Vector2(startX[i], y),
                    new Vector2(edgeX, y)));
            }
        }

        private static void Draw(Painter2D painter, Line line, Color color) {
            painter.strokeColor = color;

            painter.BeginPath();
            AddDashes(painter, line.points);
            painter.Stroke();

            DrawArrow(painter, line.points);
        }

        // the dash pattern carries on round corners so it stays even along the whole line
        private static void AddDashes(Painter2D painter, Vector2[] points) {
            float phase = 0f;

            for (int i = 1; i < points.Length; i++) {
                Vector2 from = points[i - 1];
                Vector2 step = points[i] - from;
                float length = step.magnitude;
                Vector2 direction = length > 0f ? step / length : Vector2.zero;

                float along = 0f;
                while (along < length) {
                    bool inDash = phase < DASH;
                    float run = Mathf.Min((inDash ? DASH : DASH + GAP) - phase, length - along);

                    if (inDash) {
                        painter.MoveTo(from + direction * along);
                        painter.LineTo(from + direction * (along + run));
                    }
                    along += run;
                    phase = (phase + run) % (DASH + GAP);
                }
            }
        }

        // an open arrowhead on the last point, pointing the way the last segment with any length goes
        private static void DrawArrow(Painter2D painter, Vector2[] points) {
            Vector2 tip = points[points.Length - 1];
            Vector2 direction = Vector2.zero;
            for (int i = points.Length - 1; i > 0 && direction == Vector2.zero; i--) {
                direction = (points[i] - points[i - 1]).normalized;
            }
            if (direction == Vector2.zero) {
                return;
            }

            Vector2 back = tip - direction * ARROW_LENGTH;
            Vector2 side = new Vector2(-direction.y, direction.x) * ARROW_HALF_WIDTH;

            painter.lineJoin = LineJoin.Miter;
            painter.BeginPath();
            painter.MoveTo(back + side);
            painter.LineTo(tip);
            painter.LineTo(back - side);
            painter.Stroke();
        }

        private Rect LocalRect(VisualElement element) {
            return this.WorldToLocal(element.worldBound);
        }
    }
}
