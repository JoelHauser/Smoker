using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Keeps the first-person cigarette its true length whichever way it points.
    ///
    /// The game squashes the first-person hands prefab along its own local Z, about the view axis, to suit the FOV
    /// (Player.RibcageScaleCurrent: 1 at FOV 50, 0.79 at 65, 0.65 at 75), and the cigarette is under it. Held across
    /// the view it kept its length; pointing into the view, as it does in the lips, it lost up to a fifth of it (6.6
    /// of its 8.25 cm at FOV 65, measured on the clips' own poses), so it looked short in the mouth and grew as the
    /// hand took it away. The cigarette can't leave the prefab (the clips bind its curves by path), so each frame its
    /// local scale is set per axis to undo the squash for its current direction.
    ///
    /// What stays put while it is rescaled (its anchor): in a hand, the grip point (GripZ), so it never slides in the
    /// fingers; alone in the lips during a light-up (the clips' SmokerLips events), the lit tip, where the clip put it
    /// for the flame, so tip and flame meet at any FOV. The clips (tools/clips: preview.cig_local) are authored with
    /// this model at the game's squash for FOV 65 (AuthoredSquash), where the two anchors give the same cigarette, so a
    /// hand taking it from the lips moves nothing; at other FOVs the cigarette eases along its own axis by up to about a
    /// centimetre over Blend seconds as the hand takes it.</summary>
    internal static class TrueLength
    {
        /// <summary>Filter end to the V grip's hold (the fingers touch ~1.3 to 3.4 cm since the 2026-11-27 grip refit, was
        /// 0.014): preview.CIG_ANCHOR. The DLL and the bundle built with it go together.</summary>
        public const float GripZ = 0.029f;

        /// <summary>Filter end to the lit end: style_classic.LIT.</summary>
        public const float TipZ = 0.0825f;

        /// <summary>The hands prefab's squash the clips are authored with: preview.SQUASH (the game's at FOV 65).</summary>
        public const float AuthoredSquash = 0.79f;

        /// <summary>Seconds to move from one anchor to the other.</summary>
        public const float Blend = 0.25f;

        /// <summary>Per-axis local scale that undoes a squash of the root's local Z by `squash` for a cigarette whose
        /// rotation in the root's frame is `inRoot` (pure, for tests): each axis's true length over its drawn length.</summary>
        public static Vector3 Factors(Quaternion inRoot, float squash)
        {
            return new Vector3(Factor(inRoot * Vector3.right, squash), Factor(inRoot * Vector3.up, squash),
                               Factor(inRoot * Vector3.forward, squash));
        }

        private static float Factor(Vector3 axis, float squash)
        {
            var drawn = new Vector3(axis.x, axis.y, axis.z * squash).magnitude;
            return drawn > 1e-4f ? 1f / drawn : 1f;
        }

        /// <summary>The cigarette's local position along its axis (in its own units) for the anchor blend `lips`
        /// (0: the grip stays put; 1: the tip stays where the authored model put it). Pure, for tests.</summary>
        public static float Offset(float kz, float authoredKz, float lips)
        {
            var grip = GripZ * (1f - kz);
            var tip = GripZ + authoredKz * (TipZ - GripZ) - kz * TipZ;
            return Mathf.Lerp(grip, tip, Mathf.Clamp01(lips));
        }

        /// <summary>Puts the cigarette at its carrier with its true length (every frame, after the animation). `root`:
        /// the squashed hands prefab (the animator's object); `baseScale`: the template's local scale.</summary>
        public static void Apply(Transform cigarette, Transform root, Vector3 baseScale, float lips)
        {
            var parent = cigarette.parent;
            var lossy = root != null ? root.lossyScale : Vector3.one;
            if (parent == null || Mathf.Abs(lossy.x) < 1e-5f)
            {
                cigarette.localPosition = Vector3.zero;
                cigarette.localRotation = Quaternion.identity;
                cigarette.localScale = baseScale;
                return;
            }

            var squash = lossy.z / lossy.x;
            var inRoot = Quaternion.Inverse(root.rotation) * parent.rotation;
            var k = Factors(inRoot, squash);
            var authoredKz = Factor(inRoot * Vector3.forward, AuthoredSquash);
            cigarette.localRotation = Quaternion.identity;
            cigarette.localScale = Vector3.Scale(baseScale, k);
            cigarette.localPosition = new Vector3(0f, 0f, baseScale.z * Offset(k.z, authoredKz, lips));
        }

        /// <summary>The size a transform is really drawn at, per axis of its own. Transform.lossyScale can't say it under a
        /// parent squashed along another axis: it gave back the local scale (z 1.25: the stretch that undoes the squash), so
        /// the thrown and the armed copies, which leave the squashed hands, came out up to a quarter too big.</summary>
        public static Vector3 DrawnScale(Transform t) => new Vector3(t.TransformVector(Vector3.right).magnitude,
            t.TransformVector(Vector3.up).magnitude, t.TransformVector(Vector3.forward).magnitude);

        /// <summary>The way it is drawn pointing (the squash turns it, Transform.rotation doesn't show that).</summary>
        public static Quaternion DrawnRotation(Transform t) =>
            Quaternion.LookRotation(t.TransformVector(Vector3.forward), t.TransformVector(Vector3.up));

        /// <summary>Debug: the cigarette's drawn length (filter end to lit end, cm).</summary>
        public static float DrawnCm(Transform cigarette) =>
            Vector3.Distance(cigarette.TransformPoint(Vector3.zero), cigarette.TransformPoint(new Vector3(0f, 0f, TipZ))) * 100f;
    }
}
