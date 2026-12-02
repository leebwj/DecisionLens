using System;
using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    // which behavior state something is in. it starts in the resting state and can switch from there to any
    // other state and back, the only transitions the lens draws. what makes it switch is up to whoever calls SwitchTo
    public class StateMachine : MonoBehaviour {

        [Serializable]
        public class State {
            public string name;
            [Tooltip("What sends it back to the resting state, shown in the lens")]
            public string endsWhen;
        }

        [SerializeField] private string restingState = "Idle";
        [SerializeField] private List<State> states = new List<State>();

        public string RestingState => restingState;

        // every state but the resting one
        public IReadOnlyList<State> States => states;
        public int StateCount => states.Count + 1;

        public string Active { get; private set; }

        // the state it switched from last, null until the first switch
        public string Previous { get; private set; }

        void Awake() {
            Active = restingState;
        }

        // false, and nothing changes, when there is no transition from the active state to this one
        public bool SwitchTo(string state) {
            if (!HasState(state)) {
                throw new ArgumentException($"{name} has no state called {state}", nameof(state));
            }
            if (state == Active) {
                return true;
            }
            if (Active != restingState && state != restingState) {
                return false;
            }

            Previous = Active;
            Active = state;
            return true;
        }

        // every state but the resting one, as a new list so whoever shows them can tell they changed.
        // an active state that is gone goes back to rest
        public void SetStates(IEnumerable<State> replacements) {
            states = new List<State>(replacements);
            if (!HasState(Active)) {
                Previous = Active;
                Active = restingState;
            }
        }

        public bool HasState(string state) {
            return state == restingState || states.Exists(s => s.name == state);
        }
    }
}
