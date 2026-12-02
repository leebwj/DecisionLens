using System.Collections.Generic;
using System.Globalization;

namespace DecisionLens {

    public enum Verdict {
        Passed,
        Failed,
        NotChecked,
    }

    // one rule a candidate was checked against, as the lens shows it
    public readonly struct Condition {
        public readonly string name;
        public readonly string detail;
        public readonly Verdict verdict;

        public Condition(string name, string detail, Verdict verdict) {
            this.name = name;
            this.detail = detail;
            this.verdict = verdict;
        }

        public Condition(string name, string detail, bool passed) : this(name, detail, passed ? Verdict.Passed : Verdict.Failed) {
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
            return new Condition("Range", $"{distance} away, radius {radius}", result.inRange);
        }

        public static Condition LineOfSight(CandidateResult result) {
            if (!result.inRange) {
                return new Condition("Sight", "Out of range", Verdict.NotChecked);
            }
            string detail = result.CanSee ? "Clear" : $"Blocked by {result.blockedBy.name}";
            return new Condition("Sight", detail, result.CanSee);
        }

        // against the best of the other candidates in range and in sight, as only those can be picked instead
        public static Condition Priority(Decision decision, CandidateResult result) {
            int priority = result.candidate.Priority;
            CandidateResult rival = Rival(decision, result);
            if (rival == null) {
                return new Condition("Priority", $"{priority}, no other candidate in range and in sight", true);
            }

            string rivalName = rival.candidate.name;
            int rivalPriority = rival.candidate.Priority;
            if (priority != rivalPriority) {
                bool higher = priority > rivalPriority;
                return new Condition("Priority", $"{priority}, {(higher ? "higher" : "lower")} than {rivalName}'s {rivalPriority}", higher);
            }

            bool closer = result.distance < rival.distance;
            string tie = closer ? "but closer" : "which is closer";
            return new Condition("Priority", $"{priority}, same as {rivalName}, {tie}", closer);
        }

        // the best of the other candidates in range and in sight, null when there is none
        public static CandidateResult Rival(Decision decision, CandidateResult result) {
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
