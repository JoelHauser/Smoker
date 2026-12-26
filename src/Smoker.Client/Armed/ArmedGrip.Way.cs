using UnityEngine;

namespace Smoker.Client
{
    internal static partial class ArmedGrip
    {
        // The way on and off the cigarette, and the inspection, fitted on three left gloves and swept over 152 firearms' own
        // meshes (.work/pass4/approach_fit.py, sweep2.py, inspect_fit.py). V, pinch, cupped. 2026-11-29: the hand came straight
        // from the weapon to its hold, the fingers closing on the way: in every grip the glove went through the cigarette, to
        // its axis, for the last 0.2 s in and the first 0.25 s out. Pinch and cupped refitted 2026-11-29 with the hand rolled about
        // the shaft (Fits' Palm): it covered a third of the view at the lips, now 11% and 17%.

        // A cigar's two (robusto, panetela) after those, swept over the same 152 firearms: no forearm past 150 deg, nothing touched.

        /// <summary>How the left hand holds this: a cigarette in the session's grip (0 V, 1 pinch, 2 cupped), a cigar in its own.</summary>
        public static int For(SmokableProfile kind, int grip) => !kind.IsCigar ? grip : kind.Id == SmokableProfile.Panetela.Id ? 4 : 3;

        /// <summary>Where the opened hand stands off its hold (head frame, m): it comes to the cigarette from there.</summary>
        public static readonly Vector3[] Approach = { new Vector3 { x = -0.0341f, y = -0.0300f, z = 0.0392f }, new Vector3 { x = -0.0472f, y = -0.0250f, z = 0.0273f }, new Vector3 { x = -0.0712f, y = -0.0089f, z = 0.0456f }, new Vector3 { x = -0.05971f, y = -0.00550f, z = 0.00210f }, new Vector3 { x = -0.05804f, y = 0.01375f, z = 0.00652f } };

        /// <summary>The same, on the way between there and the weapon (Detour).</summary>
        private static readonly Vector3[] Bow = { new Vector3 { x = -0.1000f, y = 0.0300f, z = 0.0500f }, new Vector3 { x = -0.1600f, y = -0.1000f, z = 0.0200f }, new Vector3 { x = -0.1400f, y = -0.0200f, z = 0.0600f }, new Vector3 { x = -0.16000f, y = -0.10000f, z = 0.02000f }, new Vector3 { x = -0.16000f, y = -0.10000f, z = 0.02000f } };

        /// <summary>The palm half way between the weapon and the mouth (head frame), where the shortest turn is the wrong way round (Turned);
        /// zero: the shortest turn is right (V and pinch: the forearm stays under 150 deg on every firearm). Fitted over 154 firearms'
        /// own grips (.work/pass12/via2.py).</summary>
        private static readonly Quaternion[] Via = { new Quaternion(0f, 0f, 0f, 0f), new Quaternion(0f, 0f, 0f, 0f), new Quaternion(0.44775f, -0.67445f, -0.08667f, -0.58063f), new Quaternion(0f, 0f, 0f, 0f), new Quaternion(0f, 0f, 0f, 0f) };

        /// <summary>Where the elbow goes while the hand is at the cigarette, from the shoulder (head frame); zero: the weapon's own place.
        /// The V lies on its side since 2026-12-03 (Joel: its two fingers stood up in the view): the palm turned 32 deg about the
        /// cigarette, the way there with it; with this elbow the wrist stays under 60 deg all the way. Past 35 deg the elbow flips over
        /// on the way and the sleeve swings across the view.</summary>
        public static readonly Vector3[] Elbow = { new Vector3 { x = -0.20f, y = -0.50f, z = -0.40f }, UMath.Vector3Zero, UMath.Vector3Zero, UMath.Vector3Zero, UMath.Vector3Zero };

        /// <summary>The pinch's and the cupped grip's elbow while the hand is out for a look (Elbow is zero for them: the weapon's own goal,
        /// at the handguard). With that goal the arm lifts the hand to the face with the elbow forward, and the wrist folds to present the
        /// cigarette (Joel 2026-12-04: "bent almost 90 degrees"; cupped: flex 42 / deviation 36 toward the handguard, 66 out to the side).
        /// This is the bend direction the look poses were fitted with (.work/pass10/inspect_fit3.py, hint (-0.4, -0.9, 0.2)): down and a
        /// little out, the forearm doing the turning; the wrist at the fitted look is pinch 6 / 13 / 46 (twist), cupped -2 / 18 / 9
        /// (.work/pass15/elbow15_1.log, _2.log). Blended in on the way out and back (ArmedSmoke.SteerElbow).</summary>
        public static readonly Vector3[] LookElbow = { UMath.Vector3Zero, new Vector3 { x = -0.20f, y = -0.45f, z = 0.10f }, new Vector3 { x = -0.20f, y = -0.45f, z = 0.10f }, new Vector3 { x = -0.20000f, y = -0.45000f, z = 0.10000f }, new Vector3 { x = -0.20000f, y = -0.45000f, z = 0.10000f } };

        /// <summary>How far toward Open the fingers are by the time the hand stands off (0: they stay just off the cigarette).</summary>
        public static readonly float[] Relaxed = { 0f, 0.5f, 0.5f, 0.5f, 0.5f };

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
                { new Quaternion(0.67039f, 0.19306f, 0.19302f, 0.68996f), new Quaternion(0.07996f, 0.03404f, -0.05278f, 0.99482f), new Quaternion(-0.00001f, -0.00001f, 0.16747f, 0.98588f) },
                { new Quaternion(0.00500f, -0.04736f, 0.23388f, 0.97110f), new Quaternion(-0.00327f, -0.00137f, 0.55188f, 0.83391f), new Quaternion(0.00349f, 0.00490f, 0.13016f, 0.99148f) },
                { new Quaternion(-0.00388f, 0.03945f, 0.47145f, 0.88100f), new Quaternion(-0.00621f, -0.00173f, 0.54568f, 0.83797f), new Quaternion(0.00179f, 0.00708f, 0.30585f, 0.95205f) },
                { new Quaternion(-0.09810f, -0.04375f, 0.51547f, 0.85015f), new Quaternion(-0.00400f, 0.00464f, 0.55918f, 0.82902f), new Quaternion(-0.00218f, 0.00164f, 0.32557f, 0.94552f) },
                { new Quaternion(-0.18783f, -0.05362f, 0.53744f, 0.82037f), new Quaternion(-0.00525f, 0.00522f, 0.57356f, 0.81913f), new Quaternion(0.00001f, 0.00000f, 0.34202f, 0.93969f) },
            },
            {
                { new Quaternion(0.73696f, 0.34781f, 0.00528f, 0.57957f), new Quaternion(0.08346f, 0.02424f, 0.06656f, 0.99399f), new Quaternion(-0.00001f, -0.00001f, 0.27551f, 0.96130f) },
                { new Quaternion(-0.02270f, -0.10158f, 0.36372f, 0.92568f), new Quaternion(-0.00320f, -0.00153f, 0.51062f, 0.85980f), new Quaternion(0.00443f, 0.00406f, 0.33361f, 0.94269f) },
                { new Quaternion(-0.00828f, 0.04221f, 0.33697f, 0.94053f), new Quaternion(-0.00606f, -0.00219f, 0.48042f, 0.87701f), new Quaternion(0.00204f, 0.00701f, 0.34033f, 0.94028f) },
                { new Quaternion(-0.09097f, -0.05712f, 0.39069f, 0.91423f), new Quaternion(-0.00424f, 0.00442f, 0.51503f, 0.85715f), new Quaternion(-0.00212f, 0.00172f, 0.35837f, 0.93358f) },
                { new Quaternion(-0.17978f, -0.07639f, 0.43206f, 0.88043f), new Quaternion(-0.00551f, 0.00494f, 0.52990f, 0.84802f), new Quaternion(0.00001f, 0.00000f, 0.35837f, 0.93358f) },
            },
            {
                { new Quaternion(0.75695f, 0.33671f, -0.00404f, 0.56004f), new Quaternion(0.08409f, 0.02196f, 0.09359f, 0.99181f), new Quaternion(-0.00000f, -0.00001f, 0.01120f, 0.99994f) },
                { new Quaternion(0.01138f, -0.06254f, 0.07364f, 0.99526f), new Quaternion(-0.00308f, -0.00177f, 0.44488f, 0.89559f), new Quaternion(0.00427f, 0.00423f, 0.29767f, 0.95465f) },
                { new Quaternion(0.00397f, 0.04517f, 0.56007f, 0.82721f), new Quaternion(-0.00575f, -0.00291f, 0.37025f, 0.92891f), new Quaternion(0.00155f, 0.00714f, 0.27445f, 0.96157f) },
                { new Quaternion(-0.09867f, -0.04244f, 0.52673f, 0.84322f), new Quaternion(-0.00439f, 0.00427f, 0.48480f, 0.87460f), new Quaternion(-0.00226f, 0.00152f, 0.27480f, 0.96150f) },
                { new Quaternion(-0.17958f, -0.07686f, 0.42980f, 0.88154f), new Quaternion(-0.00577f, 0.00464f, 0.48480f, 0.87460f), new Quaternion(0.00001f, 0.00000f, 0.27480f, 0.96150f) },
            },
            {
                { new Quaternion(0.78107f, 0.03773f, 0.27792f, 0.55791f), new Quaternion(0.07945f, 0.03524f, -0.06765f, 0.99392f), new Quaternion(-0.00000f, -0.00001f, -0.08530f, 0.99636f) },
                { new Quaternion(0.00700f, -0.03874f, 0.23589f, 0.97098f), new Quaternion(-0.00300f, -0.00190f, 0.40661f, 0.91359f), new Quaternion(0.00392f, 0.00455f, 0.22073f, 0.97532f) },
                { new Quaternion(-0.00404f, 0.04285f, 0.42863f, 0.90245f), new Quaternion(-0.00625f, -0.00158f, 0.56545f, 0.82476f), new Quaternion(0.00206f, 0.00700f, 0.34311f, 0.93927f) },
                { new Quaternion(-0.09843f, -0.04301f, 0.52186f, 0.84624f), new Quaternion(-0.00439f, 0.00427f, 0.48480f, 0.87460f), new Quaternion(-0.00226f, 0.00152f, 0.27480f, 0.96150f) },
                { new Quaternion(-0.17913f, -0.07789f, 0.42471f, 0.88400f), new Quaternion(-0.00577f, 0.00464f, 0.48480f, 0.87460f), new Quaternion(0.00001f, 0.00000f, 0.27480f, 0.96150f) },
            },
        };

        /// <summary>The inspection: the palm's place from its hold at the lips (head frame, m) and the wrist's turn there. Refitted
        /// 2026-11-29 evening (.work/pass5/inspect_fit2.py) with the whole cigarette and the fingers holding it in the lower
        /// foreground: before, the V's filter and hand were below the screen and the cupped filter off its left edge.
        /// Refitted 2026-12-02 (.work/pass10/inspect_fit3.py): further from the face (21-24 cm from the eye) with the wrist near rest
        /// (28 / 14 deg at most), clear of 152 firearms' own meshes but for what the fit's log names.</summary>
        public static readonly Vector3[] LookAt = { new Vector3 { x = -0.0220f, y = -0.0125f, z = 0.2033f }, new Vector3 { x = 0.0385f, y = -0.0715f, z = 0.1749f }, new Vector3 { x = -0.0640f, y = -0.0467f, z = 0.1475f }, new Vector3 { x = -0.04696f, y = 0.00458f, z = 0.13678f }, new Vector3 { x = -0.05866f, y = 0.01451f, z = 0.13322f } };
        public static readonly Quaternion[] LookTurn = { new Quaternion(-0.45604f, -0.35593f, 0.03169f, 0.81507f), new Quaternion(0.11445f, 0.28008f, 0.30212f, 0.90398f), new Quaternion(0.34351f, 0.27710f, 0.24804f, 0.86238f), new Quaternion(0.40230f, 0.57981f, -0.03622f, 0.70757f), new Quaternion(0.32078f, 0.60545f, -0.14016f, 0.71476f) };

        /// <summary>The drag taken out of the lips for the exhale (it was played wholly below the screen in every grip).</summary>
        public static readonly Vector3[] OutAt = { new Vector3 { x = -0.0151f, y = -0.0319f, z = 0.1918f }, new Vector3 { x = 0.0306f, y = -0.1042f, z = 0.1548f }, new Vector3 { x = -0.0562f, y = -0.0581f, z = 0.1306f }, new Vector3 { x = -0.05310f, y = -0.00586f, z = 0.10615f }, new Vector3 { x = -0.06919f, y = 0.01208f, z = 0.11229f } };
        public static readonly Quaternion[] OutTurn = { new Quaternion(-0.47736f, -0.45386f, -0.06115f, 0.74993f), new Quaternion(0.15298f, 0.28691f, 0.33948f, 0.88263f), new Quaternion(0.39585f, 0.33555f, 0.18608f, 0.83432f), new Quaternion(0.36788f, 0.59745f, -0.09961f, 0.70554f), new Quaternion(0.29835f, 0.59368f, -0.20360f, 0.71908f) };
    }
}
