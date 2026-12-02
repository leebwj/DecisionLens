using System.Collections.Generic;
using System.Globalization;

namespace DecisionLens {

    // one rule a candidate was checked against, as the lens shows it
    public readonly struct Condition {
        public readonly string name;
        public readonly string detail;
        public readonly bool passed;

        public Condition(string name, string detail, bool passed) {
            this.name = name;
            this.detail = detail;
            this.passed = passed;
        }
    }

    // how a candidate did against each rule of a decision, in the lens's words
    public static class Conditions {

        public static List<Condition> For(Decision decision, CandidateResult result) {
            return new List<Condition> {
                InRange(decision, result),
                LineOfSight(result),
                Priority(decision, result),
            };
        }

        public static Condition InRange(Decision decision, CandidateResult result) {
            string distance = result.distance.ToString("0.0", CultureInfo.InvariantCulture);
            string radius = decision.maker.DetectionRadius.ToString("0.#", CultureInfo.InvariantCulture);
            string side = result.inRange ? "within" : "beyond";
            return new Condition("In Range", $"{distance} {side} {radius}", result.inRange);
        }

        public static Condition LineOfSight(CandidateResult result) {
            string detail = result.CanSee ? "Clear" : $"Blocked by {result.blockedBy.name}";
            return new Condition("Line Of Sight", detail, result.CanSee);
        }

        // against the best of the other candidates in range and in sight, as only those can be picked instead
        public static Condition Priority(Decision decision, CandidateResult result) {
            int priority = result.candidate.Priority;
            CandidateResult rival = Rival(decision, result);
            if (rival == null) {
                return new Condition("Priority", $"{priority} · no rival in range and sight", true);
            }

            string rivalName = $"{rival.candidate.name} {rival.candidate.Priority}";
            if (priority != rival.candidate.Priority) {
                bool above = priority > rival.candidate.Priority;
                return new Condition("Priority", $"{priority} · {(above ? "above" : "below")} {rivalName}", above);
            }

            bool closer = result.distance < rival.distance;
            string tie = closer ? "but closer" : "which is closer";
            return new Condition("Priority", $"{priority} · ties {rivalName}, {tie}", closer);
        }

        private static CandidateResult Rival(Decision decision, CandidateResult result) {
            CandidateResult rival = null;
            foreach (CandidateResult other in decision.results) {
                if (other != result && other.Passes && (rival == null || other.Beats(rival))) {
                    rival = other;
                }
            }
            return rival;
        }
    }
}
