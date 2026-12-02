using System;
using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    // keeps a state machine in the state that goes with what its decision maker is targeting. with no reactions
    // set up, the machine gets a state for each candidate, which it is in while targeting that one
    [RequireComponent(typeof(StateMachine))]
    public class StateByTarget : MonoBehaviour {

        [Serializable]
        public class Reaction {
            public DecisionCandidate target;
            public string state;
        }

        [SerializeField] private List<Reaction> reactions = new List<Reaction>();

        private StateMachine machine;

        // the candidates the machine's states were last made for, so they are only remade when those change
        private string followed;

        void Awake() {
            machine = GetComponent<StateMachine>();
        }

        // the resting state when there is no target, or no reaction for it with a state the machine has
        public void React(Decision decision) {
            if (reactions.Count == 0) {
                FollowCandidates(decision);
            }

            string state = StateFor(decision.target);
            if (state == machine.Active) {
                return;
            }

            // states only lead to and from rest, so going from one to another passes through it
            machine.SwitchTo(machine.RestingState);
            machine.SwitchTo(state);
        }

        private void FollowCandidates(Decision decision) {
            string now = string.Join("|", decision.results.ConvertAll(result => result.candidate.name));
            if (now == followed) {
                return;
            }
            followed = now;

            machine.SetStates(decision.results.ConvertAll(result => new StateMachine.State {
                name = Targeting(result.candidate),
                endsWhen = $"{result.candidate.name} lost",
            }));
        }

        private static string Targeting(DecisionCandidate candidate) {
            return $"Targets {candidate.name}";
        }

        private string StateFor(CandidateResult target) {
            if (target != null) {
                if (reactions.Count == 0) {
                    return Targeting(target.candidate);
                }
                Reaction reaction = reactions.Find(r => r.target == target.candidate);
                if (reaction != null && machine.HasState(reaction.state)) {
                    return reaction.state;
                }
            }
            return machine.RestingState;
        }
    }
}
