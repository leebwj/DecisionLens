using System.Collections.Generic;
using UnityEngine.UIElements;

namespace DecisionLens {

    // the state machine part of the lens: the diagram, the active state and each state's way back to rest
    public class BehaviorView {

        private readonly VisualElement section;
        private readonly Label stateCount;
        private readonly StateDiagram diagram;
        private readonly Label activeState;
        private readonly VisualElement transitionRows;
        private StateMachine shown;
        private IReadOnlyList<StateMachine.State> shownStates;

        public BehaviorView(VisualElement root) {
            section = root.Q("behavior");
            stateCount = root.Q<Label>("state-count");
            diagram = root.Q<StateDiagram>("state-diagram");
            activeState = root.Q<Label>("active-state");
            transitionRows = root.Q("transition-rows");
        }

        // null hides it. rebuilt only for a different machine or new states, the active state is updated every call
        public void Show(StateMachine machine) {
            section.EnableInClassList("is-hidden", machine == null);
            if (machine != shown || (machine != null && machine.States != shownStates)) {
                shown = machine;
                if (machine != null) {
                    Build(machine);
                }
            }
            if (machine == null) {
                return;
            }

            diagram.Mark(machine.Active, machine.Previous);
            activeState.text = machine.Active;
        }

        private void Build(StateMachine machine) {
            shownStates = machine.States;
            stateCount.text = machine.StateCount == 1 ? "1 state" : $"{machine.StateCount} states";

            List<string> names = new List<string>();
            transitionRows.Clear();
            foreach (StateMachine.State state in machine.States) {
                names.Add(state.name);
                transitionRows.Add(LensRow.New($"{state.name} → {machine.RestingState}", state.endsWhen, valueClass: "caption"));
            }
            diagram.Build(machine.RestingState, names);
        }
    }
}
