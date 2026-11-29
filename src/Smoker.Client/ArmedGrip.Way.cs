using UnityEngine;

namespace Smoker.Client
{
    internal static partial class ArmedGrip
    {
        // The way on and off the cigarette, and the inspection, fitted on three left gloves and swept over 152 firearms' own
        // meshes (.work/pass4/approach_fit.py, sweep2.py, inspect_fit.py). V, pinch, cupped. 2026-11-29: the hand came straight
        // from the weapon to its hold, the fingers closing on the way: in every grip the glove went through the cigarette, to
        // its axis, for the last 0.2 s in and the first 0.25 s out: the "black spots" were glove showing through the paper.

        /// <summary>Where the opened hand stands off its hold (head frame, m): it comes to the cigarette from there.</summary>
        public static readonly Vector3[] Approach = { new Vector3(-0.0224f, -0.0298f, 0.0470f), new Vector3(-0.0599f, -0.0018f, 0.0022f), new Vector3(-0.0591f, -0.0001f, -0.0104f) };

        /// <summary>The same, on the way between there and the weapon (Detour).</summary>
        private static readonly Vector3[] Bow = { new Vector3(-0.10f, -0.12f, 0f), new Vector3(-0.14f, -0.02f, 0.06f), new Vector3(-0.14f, -0.02f, 0.06f) };

        /// <summary>How far toward Open the fingers are by the time the hand stands off (0: they stay just off the cigarette).</summary>
        public static readonly float[] Relaxed = { 0f, 0.5f, 0.5f };

        /// <summary>Just off the cigarette: the grip opened. [grip, digit, joint]</summary>
        public static readonly Quaternion[,,] Off =
        {
            {
                { new Quaternion(0.84881f, 0.15133f, 0.02703f, 0.50585f), new Quaternion(0.08648f, -0.00863f, 0.43236f, 0.89750f), new Quaternion(-0.00001f, -0.00001f, 0.34392f, 0.93900f) },
                { new Quaternion(0.09323f, 0.19656f, 0.35094f, 0.91077f), new Quaternion(-0.00249f, -0.00253f, 0.18681f, 0.98239f), new Quaternion(0.00332f, 0.00501f, 0.09659f, 0.99531f) },
                { new Quaternion(-0.06186f, -0.09866f, 0.35784f, 0.92649f), new Quaternion(-0.00519f, -0.00382f, 0.21176f, 0.97730f), new Quaternion(0.00032f, 0.00730f, 0.10716f, 0.99421f) },
                { new Quaternion(-0.12003f, -0.09476f, 0.46342f, 0.87284f), new Quaternion(-0.00408f, 0.00457f, 0.54463f, 0.83865f), new Quaternion(-0.00215f, 0.00168f, 0.34202f, 0.93969f) },
                { new Quaternion(-0.23379f, -0.12523f, 0.51791f, 0.81328f), new Quaternion(-0.00525f, 0.00522f, 0.57356f, 0.81913f), new Quaternion(0.00001f, 0.00000f, 0.35837f, 0.93358f) },
            },
            {
                { new Quaternion(0.68201f, 0.19764f, 0.18892f, 0.67831f), new Quaternion(0.07993f, 0.03413f, -0.05386f, 0.99476f), new Quaternion(-0.00001f, -0.00001f, 0.16747f, 0.98588f) },
                { new Quaternion(0.00597f, -0.04326f, 0.23422f, 0.97120f), new Quaternion(-0.00326f, -0.00139f, 0.54720f, 0.83700f), new Quaternion(0.00349f, 0.00490f, 0.13016f, 0.99148f) },
                { new Quaternion(-0.00746f, 0.03293f, 0.46837f, 0.88288f), new Quaternion(-0.00621f, -0.00171f, 0.54807f, 0.83641f), new Quaternion(0.00179f, 0.00708f, 0.30585f, 0.95205f) },
                { new Quaternion(-0.09785f, -0.04431f, 0.51061f, 0.85308f), new Quaternion(-0.00400f, 0.00464f, 0.55918f, 0.82902f), new Quaternion(-0.00218f, 0.00164f, 0.32557f, 0.94552f) },
                { new Quaternion(-0.18752f, -0.05469f, 0.53275f, 0.82342f), new Quaternion(-0.00525f, 0.00522f, 0.57356f, 0.81913f), new Quaternion(0.00001f, 0.00000f, 0.34202f, 0.93969f) },
            },
            {
                { new Quaternion(0.73853f, 0.34562f, 0.00644f, 0.57886f), new Quaternion(0.08333f, 0.02469f, 0.06118f, 0.99434f), new Quaternion(-0.00001f, -0.00001f, 0.27551f, 0.96130f) },
                { new Quaternion(-0.02402f, -0.10487f, 0.36384f, 0.92523f), new Quaternion(-0.00321f, -0.00151f, 0.51529f, 0.85701f), new Quaternion(0.00443f, 0.00406f, 0.33361f, 0.94269f) },
                { new Quaternion(-0.00811f, 0.04190f, 0.34390f, 0.93804f), new Quaternion(-0.00607f, -0.00216f, 0.48441f, 0.87482f), new Quaternion(0.00204f, 0.00701f, 0.34033f, 0.94028f) },
                { new Quaternion(-0.09079f, -0.05739f, 0.38791f, 0.91542f), new Quaternion(-0.00424f, 0.00442f, 0.51503f, 0.85715f), new Quaternion(-0.00212f, 0.00172f, 0.35837f, 0.93358f) },
                { new Quaternion(-0.17954f, -0.07694f, 0.42939f, 0.88174f), new Quaternion(-0.00551f, 0.00494f, 0.52990f, 0.84802f), new Quaternion(0.00001f, 0.00000f, 0.35837f, 0.93358f) },
            },
        };

        /// <summary>The inspection: the palm's place from its hold at the lips (head frame, m) and the wrist's turn there.</summary>
        public static readonly Vector3[] LookAt = { new Vector3(-0.0082f, -0.0096f, 0.1785f), new Vector3(-0.0212f, -0.0575f, 0.1373f), new Vector3(0.0101f, 0.0021f, 0.1187f) };
        public static readonly Quaternion[] LookTurn = { new Quaternion(-0.43455f, -0.00768f, -0.00423f, 0.90061f), new Quaternion(0.32191f, 0.20852f, 0.31772f, 0.86715f), new Quaternion(0.15886f, 0.45175f, 0.12506f, 0.86893f) };
    }
}
