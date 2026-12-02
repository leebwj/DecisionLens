using UnityEngine;

namespace DecisionLens {

    // rotation angles the way the Inspector shows them, from -180 to 180 instead of 0 to 360
    public static class Angles {

        public static Vector3 Signed(Vector3 angles) {
            return new Vector3(Signed(angles.x), Signed(angles.y), Signed(angles.z));
        }

        // rounded, as a typed 45 comes back from a rotation as 45.00001
        private static float Signed(float angle) {
            return Mathf.Round(Mathf.DeltaAngle(0f, angle) * 1000f) / 1000f;
        }
    }
}
