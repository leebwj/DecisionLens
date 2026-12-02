using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    // picks a target from every candidate but itself. range and sight are judged on the floor plan, like the ring
    // drawn on the floor: in range, then in view, then the highest priority wins and the nearer one on a tie
    public class DecisionMaker : MonoBehaviour {

        [SerializeField, Min(0f)] private float detectionRadius = 15f;
        [SerializeField, Min(0f)] private float eyeHeight = 1f;

        public float DetectionRadius {
            get => detectionRadius;
            set => detectionRadius = Mathf.Max(0f, value);
        }

        // where its lines of sight are drawn from
        public Vector3 Eye => transform.position + Vector3.up * eyeHeight;

        // for one given the role at run time, whose default height may be above a short body: it looks from
        // where it is seen as a candidate, or else from the middle of its body
        public void FitEyeToBody() {
            if (TryGetComponent(out DecisionCandidate candidate)) {
                eyeHeight = candidate.SightPoint.y - transform.position.y;
                return;
            }
            Renderer body = GetComponentInChildren<Renderer>();
            if (body != null) {
                eyeHeight = Mathf.Max(0f, body.bounds.center.y - transform.position.y);
            }
        }

        public Decision Decide(List<DecisionCandidate> candidates, List<SightObstacle> obstacles) {
            // colliders don't follow objects moved this frame until synced
            Physics.SyncTransforms();

            Decision decision = new Decision();
            decision.maker = this;

            foreach (DecisionCandidate candidate in candidates) {
                if (candidate.gameObject == gameObject) {
                    continue;
                }
                CandidateResult result = Check(candidate, obstacles);
                decision.results.Add(result);

                if (result.Passes && (decision.target == null || result.Beats(decision.target))) {
                    decision.target = result;
                }
            }
            return decision;
        }

        private CandidateResult Check(DecisionCandidate candidate, List<SightObstacle> obstacles) {
            CandidateResult result = new CandidateResult();
            result.candidate = candidate;
            Vector3 across = candidate.transform.position - transform.position;
            result.distance = new Vector2(across.x, across.z).magnitude;
            result.inRange = result.distance <= detectionRadius;
            if (!result.inRange) {
                return result;
            }

            // each hit shortens the line, so the nearest obstacle ends up as the blocker.
            // the two ends of the line can be obstacles themselves, and don't block their own line
            float nearest = 1f;
            foreach (SightObstacle obstacle in obstacles) {
                if (obstacle.gameObject == gameObject || obstacle.gameObject == candidate.gameObject) {
                    continue;
                }
                if (obstacle.Blocks(transform.position, candidate.transform.position, nearest, out float share)) {
                    nearest = share;
                    result.blockedBy = obstacle;
                }
            }

            // as far along the drawn line as the obstacle stands along the floor, so the line turns red there
            if (result.blockedBy != null) {
                result.blockedAt = Vector3.Lerp(Eye, candidate.SightPoint, nearest);
            }
            return result;
        }
    }
}
