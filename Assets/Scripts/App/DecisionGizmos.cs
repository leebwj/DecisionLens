using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DecisionLens {

    // dashed scene lines like Unity's gizmos, made from line renderers since real gizmos only draw in the editor
    public class DecisionGizmos : MonoBehaviour {

        private const int CIRCLE_POINTS = 96;
        private const float GROUND_LIFT = 0.03f;
        private const float RING_MARGIN = 0.25f;
        private const float NO_BODY_REACH = 0.25f;

        // when the selection decides too, each other decision maker's lines arc this much higher at their middle than
        // the last, so lines along the same path stay apart while both ends stay on the bodies.
        // sight is judged on the floor plan, so the height is only for show
        public const float ARC_HEIGHT = 0.5f;
        private const int ARC_POINTS = 24;

        [SerializeField] private Material dashedLine;
        [SerializeField] private float width = 0.05f;
        [SerializeField] private float selectionSpin = 15f;

        [Header("Colors")]
        [SerializeField] private Color radiusColor = new Color32(0x7B, 0xAE, 0xFA, 0xFF);
        [SerializeField] private Color clearColor = new Color32(0x9B, 0xC5, 0xA6, 0xFF);
        [SerializeField] private Color seenByOthersColor = new Color32(0x4F, 0xC1, 0xE9, 0xFF);
        [SerializeField] private Color blockedColor = new Color32(0xE9, 0xA2, 0x9C, 0xFF);
        [SerializeField] private Color behindWallColor = new Color32(0x8C, 0x8C, 0x8C, 0xFF);
        [SerializeField] private Color selectionColor = new Color32(0xEE, 0xEE, 0xEE, 0xFF);

        // the lines on one layer, so a copy of the scene kept on another layer gets lines of its own
        private class LineSet {
            public int layer;
            public LineRenderer radius;
            public LineRenderer selection;
            public LineRenderer picked;
            public readonly List<LineRenderer> sightLines = new List<LineRenderer>();
            public int sightLinesUsed;
        }

        private readonly Dictionary<int, LineSet> sets = new Dictionary<int, LineSet>();

        // the set being drawn
        private LineSet lines;

        // Visible is the scene toolbar's Gizmos switch, which leaves only the selection ring. the lens has the other two
        public bool Visible { get; set; } = true;
        public bool ShowRadius { get; set; } = true;
        public bool ShowSightLines { get; set; } = true;

        // the Game tab shows the scene with nothing of the editor drawn over it, not even the selection ring
        public bool InGameView { get; set; }

        public void Draw(GameObject selected, List<Decision> decisions) {
            Draw(selected, decisions, gameObject.layer);
        }

        // only what the selection is part of: as a decision maker its radius and its sight lines, as a candidate
        // the lines to it, as an obstacle the lines it blocks. an object with several roles gets each of these,
        // every line once. a candidate out of range has none, as it isn't looked at
        // picked gets an outline of its own beside the selection's, like the object being moved in the What If Preview
        // while its decision maker stays selected
        public void Draw(GameObject selected, List<Decision> decisions, int layer, GameObject picked = null) {
            if (InGameView) {
                selected = null;
                picked = null;
            }
            lines = SetFor(layer);
            lines.radius.enabled = false;
            lines.sightLinesUsed = 0;

            if (selected != null && Visible) {
                bool selectedDecides = decisions.Exists(d => d.maker.gameObject == selected);
                int arched = 0;
                foreach (Decision decision in decisions) {
                    bool isOthers = decision.maker.gameObject != selected;
                    bool involved = decision.results.Exists(r => r.inRange && r.Involves(selected));
                    float arc = selectedDecides && isOthers && involved ? ARC_HEIGHT * ++arched : 0f;
                    DrawDecision(decision, selected, arc);
                }
            }

            for (int i = lines.sightLinesUsed; i < lines.sightLines.Count; i++) {
                lines.sightLines[i].enabled = false;
            }
            DrawSelection(lines.selection, selected);
            DrawSelection(lines.picked, picked != selected ? picked : null);
        }

        public void Clear(int layer) {
            Draw(null, null, layer);
        }

        private LineSet SetFor(int layer) {
            if (!sets.TryGetValue(layer, out LineSet set)) {
                set = new LineSet();
                set.layer = layer;
                sets[layer] = set;

                lines = set;
                set.radius = NewCircle("Detection Radius");
                set.selection = NewCircle("Selection");
                set.picked = NewCircle("Picked");
            }
            return set;
        }

        // green is only ever the selection's own view. another decision maker's clear line to it is blue,
        // so it doesn't read as the selection looking back
        private void DrawDecision(Decision decision, GameObject selected, float arc) {
            DecisionMaker maker = decision.maker;
            bool ownDecision = maker.gameObject == selected;

            if (ownDecision && ShowRadius) {
                lines.radius.enabled = true;
                SetCircle(lines.radius, maker.transform.position, Vector2.one * maker.DetectionRadius, radiusColor);
            }
            if (!ShowSightLines) {
                return;
            }

            Color clear = ownDecision ? clearColor : seenByOthersColor;
            foreach (CandidateResult result in decision.results) {
                if (result.inRange && (ownDecision || result.Involves(selected))) {
                    DrawSight(maker, result, result == decision.target, clear, arc);
                }
            }
        }

        // green when clear, red up to the obstacle and grey behind it when blocked. the target's is twice as wide
        private void DrawSight(DecisionMaker maker, CandidateResult result, bool isTarget, Color clear, float arc) {
            Vector3 eye = maker.Eye;
            Vector3 end = result.candidate.SightPoint;

            if (result.CanSee) {
                AddLine(eye, end, 0f, 1f, arc, clear, isTarget ? width * 2f : width);
            } else {
                float blockedShare = Vector3.Distance(eye, result.blockedAt) / Mathf.Max(Vector3.Distance(eye, end), 0.0001f);
                AddLine(eye, end, 0f, blockedShare, arc, blockedColor, width);
                AddLine(eye, end, blockedShare, 1f, arc, behindWallColor, width);
            }
        }

        // a ring round the selection that follows its shape, so a long wall gets a long ring, and a single box
        // collider gets a rectangle round its footprint. something with no collider gets a small ring where it stands
        private void DrawSelection(LineRenderer outline, GameObject selected) {
            outline.enabled = selected != null && selected.activeInHierarchy;
            if (!outline.enabled) {
                return;
            }

            Vector3 center = selected.transform.position;
            Vector2 reach = Vector2.one * NO_BODY_REACH;
            float turn = Time.unscaledTime * selectionSpin;

            Collider[] parts = selected.GetComponentsInChildren<Collider>();
            if (parts.Length == 1 && parts[0] is BoxCollider box) {
                SetBox(outline, box, center.y, turn);
                return;
            }
            if (parts.Length > 0) {
                Bounds bounds = parts[0].bounds;
                foreach (Collider part in parts) {
                    bounds.Encapsulate(part.bounds);
                }

                center = new Vector3(bounds.center.x, center.y, bounds.center.z);
                // an ellipse through the corners of a box reaches this much further than its sides
                reach = new Vector2(bounds.extents.x, bounds.extents.z) * Mathf.Sqrt(2f);
            }

            SetCircle(outline, center, reach + Vector2.one * RING_MARGIN, selectionColor, turn);
        }

        // the part of the line from eye to end between the two shares of its length, straight when arc is 0,
        // otherwise bowed up by arc at the middle of the whole line
        private void AddLine(Vector3 eye, Vector3 end, float fromShare, float toShare, float arc, Color color, float lineWidth) {
            if (lines.sightLinesUsed == lines.sightLines.Count) {
                lines.sightLines.Add(NewLine("Sight Line"));
            }

            LineRenderer line = lines.sightLines[lines.sightLinesUsed++];
            line.enabled = true;
            line.startColor = color;
            line.endColor = color;
            line.widthMultiplier = lineWidth;
            line.positionCount = arc > 0f ? ARC_POINTS : 2;
            for (int i = 0; i < line.positionCount; i++) {
                float share = Mathf.Lerp(fromShare, toShare, i / (line.positionCount - 1f));
                line.SetPosition(i, Vector3.Lerp(eye, end, share) + Vector3.up * (arc * 4f * share * (1f - share)));
            }
        }

        // lifted a little so the floor doesn't hide it
        private void SetCircle(LineRenderer circle, Vector3 center, Vector2 reach, Color color, float turn = 0f) {
            circle.startColor = color;
            circle.endColor = color;
            circle.positionCount = CIRCLE_POINTS;

            for (int i = 0; i < CIRCLE_POINTS; i++) {
                float angle = turn * Mathf.Deg2Rad + i * 2f * Mathf.PI / CIRCLE_POINTS;
                circle.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * reach.x, GROUND_LIFT, Mathf.Sin(angle) * reach.y));
            }
        }

        // the box's footprint grown by the ring's margin, at the given height. the line starts at a point that goes
        // round the outline as the ring turns and takes the corners in order from there, so its dashes crawl the same way
        private void SetBox(LineRenderer outline, BoxCollider box, float height, float turn) {
            outline.startColor = selectionColor;
            outline.endColor = selectionColor;

            Transform body = box.transform;
            Vector3 middle = body.TransformPoint(box.center);
            Vector3 across = body.TransformVector(box.size.x / 2f, 0f, 0f);
            Vector3 along = body.TransformVector(0f, 0f, box.size.z / 2f);
            across += across.normalized * RING_MARGIN;
            along += along.normalized * RING_MARGIN;

            Vector3[] corners = { middle - across - along, middle + across - along, middle + across + along, middle - across + along };
            float perimeter = 0f;
            for (int i = 0; i < corners.Length; i++) {
                corners[i].y = height + GROUND_LIFT;
            }
            for (int i = 0; i < corners.Length; i++) {
                perimeter += Vector3.Distance(corners[i], corners[(i + 1) % corners.Length]);
            }

            float travelled = Mathf.Repeat(turn / 360f, 1f) * perimeter;
            int first = 0;
            float side = Vector3.Distance(corners[0], corners[1]);
            while (travelled > side && first < corners.Length - 1) {
                travelled -= side;
                first++;
                side = Vector3.Distance(corners[first], corners[(first + 1) % corners.Length]);
            }

            outline.positionCount = corners.Length + 1;
            outline.SetPosition(0, Vector3.MoveTowards(corners[first], corners[(first + 1) % corners.Length], travelled));
            for (int i = 1; i <= corners.Length; i++) {
                outline.SetPosition(i, corners[(first + i) % corners.Length]);
            }
        }

        private LineRenderer NewLine(string lineName) {
            GameObject holder = new GameObject(lineName);
            holder.layer = lines.layer;
            holder.transform.SetParent(transform, false);

            LineRenderer line = holder.AddComponent<LineRenderer>();
            line.sharedMaterial = dashedLine;
            line.textureMode = LineTextureMode.Tile;
            line.widthMultiplier = width;
            line.positionCount = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        // lies flat on the ground instead of turning to face the camera
        private LineRenderer NewCircle(string circleName) {
            LineRenderer circle = NewLine(circleName);
            circle.loop = true;
            circle.alignment = LineAlignment.TransformZ;
            circle.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            return circle;
        }
    }
}
