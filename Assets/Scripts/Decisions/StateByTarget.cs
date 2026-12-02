using System;
using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    // keeps a state machine in the state that goes with what its decision maker is targeting
    [RequireComponent(typeof(StateMachine))]
    public class StateByTarget : MonoBehaviour {

        [Serializable]
        public class Reaction {
            public DecisionCandidate target;
            public string state;
        }

        [SerializeField] private List<Reaction> reactions = new List<Reaction>();

        private StateMachine machine;

        void Awake() {
            machine = GetComponent<StateMachine>();
        }

        // the resting state when there is no target, or no reaction for it with a state the machine has
        public void React(Decision decision) {
            string state = StateFor(decision.target);
            if (state == machine.Active) {
                return;
            }

            // states only lead to and from rest, so going from one to another passes through it
            machine.SwitchTo(machine.RestingState);
            machine.SwitchTo(state);
        }

        private string StateFor(CandidateResult target) {
            if (target != null) {
                Reaction reaction = reactions.Find(r => r.target == target.candidate);
                if (reaction != null && machine.HasState(reaction.state)) {
                    return reaction.state;
                }
            }
            return machine.RestingState;
        }
    }
}
