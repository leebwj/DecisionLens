using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    // every sentence the lens shows, in one place so the wording is easy to change
    public static class Explanation {

        // two sentences for under a decision maker's name: what it targets, then what settled it
        public static string Summary(Decision decision) {
            string maker = decision.maker.name;
            if (decision.target == null) {
                return $"{maker} has no target. {WhyNoTarget(decision)}";
            }
            return $"{maker} is targeting {decision.target.candidate.name}. {WhyThisTarget(decision)}";
        }

        public static string NotPartOfAnything(GameObject thing) {
            return $"{thing.name} is not part of any decision.";
        }

        public static string Inactive(GameObject thing) {
            return $"{thing.name} is inactive, so decisions ignore it.";
        }


        // for the console: who a decision maker targets, and once that changes, what changed it
        public static string TargetChange(Decision decision, DecisionCandidate before, bool seenBefore) {
            string maker = decision.maker.name;
            string now = decision.target != null ? decision.target.candidate.name : "nothing";
            if (!seenBefore) {
                return $"{maker} targets {now}.";
            }

            string was = before != null ? before.name : "nothing";
            return $"{maker} now targets {now} instead of {was}: {WhyChanged(decision, before)}.";
        }

        private static string WhyChanged(Decision decision, DecisionCandidate before) {
            CandidateResult target = decision.target;
            if (before == null) {
                return $"{target.candidate.name} came into range and sight";
            }

            CandidateResult old = decision.results.Find(r => r.candidate == before);
            if (old == null) {
                return before.gameObject.activeInHierarchy ? $"{before.name} is no longer a candidate" : $"{before.name} is inactive";
            }
            if (!old.inRange) {
                return $"{before.name} went out of range";
            }
            if (!old.CanSee) {
                return $"{old.blockedBy.name} blocks its view of {before.name}";
            }
            if (target.candidate.Priority > before.Priority) {
                return $"{target.candidate.name} has a higher priority";
            }
            return $"{target.candidate.name} is closer";
        }

        // the roles it plays, for under its name
        public static string Role(GameObject thing) {
            List<string> roles = new List<string>();
            foreach (DecisionRole role in Roles.ALL) {
                if (!Roles.Has(thing, role)) {
                    continue;
                }
                roles.Add(Roles.Name(role));
                if (role == DecisionRole.Candidate) {
                    roles.Add($"Priority {thing.GetComponent<DecisionCandidate>().Priority}");
                }
            }
            return roles.Count > 0 ? string.Join(" · ", roles) : "No role";
        }

        public static string TargetName(Decision decision) {
            return decision.target != null ? decision.target.candidate.name : "None";
        }

        // for the card over the scene: a decision maker's own target, or for anything else the target of each
        // decision maker it matters to, so moving a wall shows who ends up targeting what.
        // null when there is nothing to say
        public static string Targets(List<Decision> decisions, GameObject thing) {
            if (thing == null) {
                return null;
            }

            List<string> targets = new List<string>();
            foreach (Decision decision in decisions) {
                if (decision.maker.gameObject == thing) {
                    return TargetName(decision);
                }
                if (For(decision, thing) != null) {
                    targets.Add($"{decision.maker.name} → {TargetName(decision)}");
                }
            }
            return targets.Count > 0 ? string.Join(",  ", targets) : null;
        }

        // how something fits into someone else's decision, null if it isn't part of it. a candidate that also
        // blocks others says so too, but isn't told it blocks nothing on top of its own line
        public static string For(Decision decision, GameObject thing) {
            CandidateResult result = decision.results.Find(r => r.candidate.gameObject == thing);
            bool isObstacle = Roles.Has(thing, DecisionRole.SightObstacle);
            if (result == null) {
                return isObstacle ? ForObstacle(decision, thing) : null;
            }

            string line = ForCandidate(decision, result);
            if (isObstacle && decision.results.Exists(r => r.IsBlockedBy(thing))) {
                line += " " + ForObstacle(decision, thing);
            }
            return line;
        }

        private static string ForCandidate(Decision decision, CandidateResult result) {
            string maker = decision.maker.name;
            string name = result.candidate.name;
            CandidateResult target = decision.target;

            if (result == target) {
                return $"{maker} is targeting {name}.";
            }
            if (!result.inRange) {
                return $"{name} is out of {maker}'s range.";
            }
            if (!result.CanSee) {
                return $"{maker} can't see {name}: {result.blockedBy.name} blocks the view.";
            }
            if (target.candidate.Priority > result.candidate.Priority) {
                return $"{maker} prefers {target.candidate.name}, which has a higher priority.";
            }
            return $"{maker} prefers {target.candidate.name}, which is closer.";
        }

        private static string ForObstacle(Decision decision, GameObject obstacle) {
            List<string> hidden = new List<string>();
            foreach (CandidateResult result in decision.results) {
                if (result.IsBlockedBy(obstacle)) {
                    hidden.Add(result.candidate.name);
                }
            }

            if (hidden.Count == 0) {
                return $"{obstacle.name} is not blocking {decision.maker.name}'s view.";
            }
            return $"{obstacle.name} blocks {decision.maker.name}'s view of {JoinNames(hidden)}.";
        }

        // with no target, every candidate failed on range or sight
        private static string WhyNoTarget(Decision decision) {
            List<CandidateResult> results = decision.results;
            if (results.Count == 0) {
                return "There are no candidates in the scene.";
            }
            if (results.Count > 1) {
                return $"None of the {results.Count} candidates is in range and in sight.";
            }

            CandidateResult only = results[0];
            if (!only.inRange) {
                return $"{only.candidate.name} is out of range.";
            }
            return $"{only.blockedBy.name} blocks its view of {only.candidate.name}.";
        }

        // a candidate that would have won if range and sight didn't count is named first, as that is what surprises.
        // otherwise the best of the others that could have been picked instead
        private static string WhyThisTarget(Decision decision) {
            CandidateResult target = decision.target;
            CandidateResult better = null;
            foreach (CandidateResult result in decision.results) {
                if (result.Beats(target) && (better == null || result.Beats(better))) {
                    better = result;
                }
            }

            if (better != null) {
                string name = better.candidate.name;
                string lead = better.candidate.Priority > target.candidate.Priority ? $"{name} has a higher priority" : $"{name} is closer";
                string reason = better.inRange ? $"{better.blockedBy.name} blocks {decision.maker.name}'s view of it" : "it is out of range";
                return $"{lead}, but {reason}.";
            }

            CandidateResult rival = Conditions.Rival(decision, target);
            if (rival != null) {
                return rival.candidate.Priority == target.candidate.Priority
                    ? $"It is closer than {rival.candidate.name}, which has the same priority."
                    : $"It has a higher priority than {rival.candidate.name}.";
            }
            return decision.results.Count == 1 ? "It is the only candidate." : "It is the only candidate in range and in sight.";
        }

        // "A", "A and B", "A, B and C"
        private static string JoinNames(List<string> names) {
            if (names.Count == 1) {
                return names[0];
            }
            return string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
        }
    }
}
