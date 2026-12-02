using UnityEngine;

namespace DecisionLens {

    // anything with a collider that blocks the line of sight. it blocks whenever it stands between the two on the
    // floor plan, however tall it is
    public class SightObstacle : MonoBehaviour {

        // whether one of its colliders stands on the floor between the two positions, sooner than within.
        // share is how far along the way the nearest one starts, from 0 to 1
        public bool Blocks(Vector3 from, Vector3 to, float within, out float share) {
            share = within;
            Vector3 across = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float length = across.magnitude;
            bool blocks = false;

            // level with each collider's middle, so a low one is hit as surely as a tall one
            foreach (Collider shape in GetComponentsInChildren<Collider>()) {
                Ray sight = new Ray(new Vector3(from.x, shape.bounds.center.y, from.z), across);
                if (shape.Raycast(sight, out RaycastHit hit, length * share)) {
                    share = hit.distance / length;
                    blocks = true;
                }
            }
            return blocks;
        }
    }
}
