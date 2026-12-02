using System;
using System.Collections.Generic;
using UnityEngine;

namespace DecisionLens {

    public enum DecisionRole {
        DecisionMaker,
        Candidate,
        SightObstacle,
    }

    // the three parts an object can play in a decision. a role is one script: switched on it is in play,
    // switched off it keeps its settings for next time. an object can play any of them at once
    public static class Roles {

        public static readonly DecisionRole[] ALL = { DecisionRole.DecisionMaker, DecisionRole.Candidate, DecisionRole.SightObstacle };

        public static string Name(DecisionRole role) {
            switch (role) {
                case DecisionRole.DecisionMaker: return "Decision Maker";
                case DecisionRole.Candidate: return "Candidate";
                default: return "Sight Obstacle";
            }
        }

        public static bool Has(GameObject thing, DecisionRole role) {
            return thing.GetComponent(Script(role)) is Behaviour script && script.enabled;
        }

        public static bool HasAny(GameObject thing) {
            return Array.Exists(ALL, role => Has(thing, role));
        }

        // why something can't take a role, null when it can. a decision maker and a candidate have to be seen,
        // a sight obstacle needs a collider for the line of sight to hit
        public static string WhyNot(GameObject thing, DecisionRole role) {
            if (OnlyShowsTheScene(thing)) {
                return "Not for cameras or lights";
            }
            if (role == DecisionRole.SightObstacle) {
                return IsSolid(thing) ? null : "Needs a collider";
            }
            return IsVisible(thing) ? null : "Needs a visible body";
        }

        // returns the script when it had to be added, null when one was already there
        public static Behaviour Set(GameObject thing, DecisionRole role, bool on) {
            if (thing.GetComponent(Script(role)) is Behaviour script) {
                script.enabled = on;
                return null;
            }
            if (!on) {
                return null;
            }

            Behaviour added = (Behaviour)thing.AddComponent(Script(role));
            if (added is DecisionMaker maker) {
                maker.FitEyeToBody();
            }
            return added;
        }

        // the scripts that count right now, in hierarchy order: switched on, on objects that are active
        public static List<T> InPlay<T>(IEnumerable<GameObject> roots) where T : Behaviour {
            List<T> inPlay = new List<T>();
            foreach (GameObject root in roots) {
                foreach (T script in root.GetComponentsInChildren<T>(true)) {
                    if (script.enabled && script.gameObject.activeInHierarchy) {
                        inPlay.Add(script);
                    }
                }
            }
            return inPlay;
        }

        private static bool OnlyShowsTheScene(GameObject thing) {
            return thing.GetComponent<Camera>() != null || thing.GetComponent<Light>() != null;
        }

        private static bool IsSolid(GameObject thing) {
            return thing.GetComponentInChildren<Collider>(true) != null;
        }

        private static bool IsVisible(GameObject thing) {
            return thing.GetComponentInChildren<Renderer>(true) != null;
        }

        private static Type Script(DecisionRole role) {
            switch (role) {
                case DecisionRole.DecisionMaker: return typeof(DecisionMaker);
                case DecisionRole.Candidate: return typeof(DecisionCandidate);
                default: return typeof(SightObstacle);
            }
        }
    }
}
