using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    // what one decision maker decided, remade every frame
    public class Decision {
        public DecisionMaker maker;

        // one per candidate, in the order they were given
        public List<CandidateResult> results = new List<CandidateResult>();

        // null when no candidate passes
        public CandidateResult target;
    }

    // how one candidate did against the decision maker's rules
    public class CandidateResult {
        public DecisionCandidate candidate;
        public float distance;
        public bool inRange;

        // sight is only checked in range, so out of range nothing blocks it and it isn't seen either
        public SightObstacle blockedBy;
        public Vector3 blockedAt;

        public bool CanSee => inRange && blockedBy == null;
        public bool Passes => inRange && CanSee;

        // the higher priority wins, the nearer one on a tie
        public bool Beats(CandidateResult other) {
            if (candidate.Priority != other.candidate.Priority) {
                return candidate.Priority > other.candidate.Priority;
            }
            return distance < other.distance;
        }

        public bool IsBlockedBy(GameObject thing) => blockedBy != null && blockedBy.gameObject == thing;
        public bool Involves(GameObject thing) => candidate.gameObject == thing || IsBlockedBy(thing);
    }
}
