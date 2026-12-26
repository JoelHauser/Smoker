using UnityEngine;

namespace Smoker.Client
{
    internal static partial class ArmedGrip
    {
        // Fitted on the LEFT glove of three hands meshes, as drawn at FOV 65 (.work/lab/left_opt.py): from the mirror of each
        // right-hand grip, skin 0.1..1.8 mm into the shaft or at most 1.0 mm off it on every one. V, pinch, cupped.
        // Point: the cigarette's grip point (TrueLength.GripZ) in the palm; Shaft: the way it points there; Palm: the palm in
        // the head's frame with the cigarette at home (before the turn that lines the shaft up); Fingers: local rotations.
        // Then a cigar's own two (For): the robusto and the panetela, finger and thumb over the band, on the same three gloves (GripZ there: theirs).
        private static readonly Vector3[] Point = { new Vector3 { x = -0.14196f, y = -0.00934f, z = 0.02169f }, new Vector3 { x = -0.13150f, y = -0.07979f, z = 0.02786f }, new Vector3 { x = -0.12537f, y = -0.07261f, z = 0.04732f }, new Vector3 { x = -0.14953f, y = -0.05683f, z = 0.03137f }, new Vector3 { x = -0.13866f, y = -0.07261f, z = 0.03210f } };
        private static readonly Vector3[] Shaft = { new Vector3 { x = -0.42510f, y = 0.89657f, z = 0.12432f }, new Vector3 { x = 0.36527f, y = -0.02382f, z = -0.93060f }, new Vector3 { x = 0.73344f, y = -0.67970f, z = -0.00806f }, new Vector3 { x = 0.06317f, y = -0.17813f, z = -0.98198f }, new Vector3 { x = -0.02724f, y = -0.05823f, z = -0.99793f } };
        private static readonly Quaternion[] Palm = { new Quaternion(0.55917f, -0.51804f, -0.64713f, -0.01323f), new Quaternion(-0.62332f, 0.73350f, -0.26005f, 0.07625f), new Quaternion(0.31785f, -0.52797f, 0.77958f, -0.11170f), new Quaternion(0.67871f, -0.57993f, 0.40883f, -0.18948f), new Quaternion(0.73271f, -0.56343f, 0.34643f, -0.16021f) };

        /// <summary>[grip, digit 1..5, joint 1..3]</summary>
        public static readonly Quaternion[,,] Fingers =
        {
            {
                { new Quaternion(0.84612f, 0.16840f, 0.01440f, 0.50549f), new Quaternion(0.08658f, -0.00754f, 0.42100f, 0.90289f), new Quaternion(-0.00001f, -0.00001f, 0.34392f, 0.93900f) },
                { new Quaternion(0.03425f, 0.07299f, 0.23613f, 0.96837f), new Quaternion(-0.00249f, -0.00253f, 0.18747f, 0.98226f), new Quaternion(0.00332f, 0.00501f, 0.09659f, 0.99531f) },
                { new Quaternion(-0.02960f, -0.02837f, 0.23697f, 0.97065f), new Quaternion(-0.00517f, -0.00384f, 0.20831f, 0.97804f), new Quaternion(0.00032f, 0.00730f, 0.10716f, 0.99421f) },
                { new Quaternion(-0.11978f, -0.09508f, 0.46112f, 0.87406f), new Quaternion(-0.00408f, 0.00457f, 0.54463f, 0.83865f), new Quaternion(-0.00215f, 0.00168f, 0.34202f, 0.93969f) },
                { new Quaternion(-0.23346f, -0.12585f, 0.51576f, 0.81465f), new Quaternion(-0.00525f, 0.00522f, 0.57356f, 0.81913f), new Quaternion(0.00001f, 0.00000f, 0.35837f, 0.93358f) },
            },
            {
                { new Quaternion(0.67560f, 0.17220f, 0.21428f, 0.68410f), new Quaternion(0.08003f, 0.03389f, -0.05084f, 0.99492f), new Quaternion(-0.00001f, -0.00001f, 0.16747f, 0.98588f) },
                { new Quaternion(0.00428f, -0.04567f, 0.25855f, 0.96491f), new Quaternion(-0.00327f, -0.00138f, 0.55147f, 0.83419f), new Quaternion(0.00349f, 0.00490f, 0.13016f, 0.99148f) },
                { new Quaternion(-0.00296f, 0.04139f, 0.46874f, 0.88236f), new Quaternion(-0.00621f, -0.00173f, 0.54482f, 0.83853f), new Quaternion(0.00179f, 0.00708f, 0.30585f, 0.95205f) },
                { new Quaternion(-0.09792f, -0.04414f, 0.51206f, 0.85221f), new Quaternion(-0.00400f, 0.00464f, 0.55918f, 0.82902f), new Quaternion(-0.00218f, 0.00164f, 0.32557f, 0.94552f) },
                { new Quaternion(-0.18762f, -0.05437f, 0.53415f, 0.82251f), new Quaternion(-0.00525f, 0.00522f, 0.57356f, 0.81913f), new Quaternion(0.00001f, 0.00000f, 0.34202f, 0.93969f) },
            },
            {
                { new Quaternion(0.74227f, 0.33659f, 0.01394f, 0.57927f), new Quaternion(0.08351f, 0.02408f, 0.06841f, 0.99386f), new Quaternion(-0.00001f, -0.00001f, 0.27551f, 0.96130f) },
                { new Quaternion(-0.00132f, -0.04585f, 0.37412f, 0.92625f), new Quaternion(-0.00321f, -0.00152f, 0.51420f, 0.85766f), new Quaternion(0.00443f, 0.00406f, 0.33361f, 0.94269f) },
                { new Quaternion(-0.00863f, 0.04059f, 0.34276f, 0.93851f), new Quaternion(-0.00607f, -0.00216f, 0.48537f, 0.87429f), new Quaternion(0.00204f, 0.00701f, 0.34033f, 0.94028f) },
                { new Quaternion(-0.09083f, -0.05734f, 0.38847f, 0.91518f), new Quaternion(-0.00424f, 0.00442f, 0.51503f, 0.85715f), new Quaternion(-0.00212f, 0.00172f, 0.35837f, 0.93358f) },
                { new Quaternion(-0.17959f, -0.07683f, 0.42993f, 0.88148f), new Quaternion(-0.00551f, 0.00494f, 0.52990f, 0.84802f), new Quaternion(0.00001f, 0.00000f, 0.35837f, 0.93358f) },
            },
            {
                { new Quaternion(0.82631f, 0.14443f, 0.10802f, 0.53355f), new Quaternion(0.08345f, 0.02426f, 0.06625f, 0.99401f), new Quaternion(-0.00000f, -0.00001f, -0.04213f, 0.99911f) },
                { new Quaternion(0.00762f, -0.07858f, 0.10664f, 0.99116f), new Quaternion(-0.00309f, -0.00175f, 0.44904f, 0.89350f), new Quaternion(0.00425f, 0.00425f, 0.29236f, 0.95629f) },
                { new Quaternion(0.00048f, 0.04150f, 0.54030f, 0.84045f), new Quaternion(-0.00574f, -0.00292f, 0.36886f, 0.92946f), new Quaternion(0.00155f, 0.00714f, 0.27445f, 0.96157f) },
                { new Quaternion(-0.09868f, -0.04243f, 0.52685f, 0.84314f), new Quaternion(-0.00439f, 0.00427f, 0.48480f, 0.87460f), new Quaternion(-0.00226f, 0.00152f, 0.27480f, 0.96150f) },
                { new Quaternion(-0.17959f, -0.07683f, 0.42993f, 0.88148f), new Quaternion(-0.00577f, 0.00464f, 0.48480f, 0.87460f), new Quaternion(0.00001f, 0.00000f, 0.27480f, 0.96150f) },
            },
            {
                { new Quaternion(0.76722f, 0.20441f, 0.13997f, 0.59160f), new Quaternion(0.08047f, 0.03284f, -0.03786f, 0.99550f), new Quaternion(-0.00000f, -0.00001f, -0.08064f, 0.99674f) },
                { new Quaternion(-0.00043f, -0.06396f, 0.25553f, 0.96468f), new Quaternion(-0.00303f, -0.00185f, 0.41928f, 0.90785f), new Quaternion(0.00383f, 0.00463f, 0.20064f, 0.97965f) },
                { new Quaternion(-0.00560f, 0.04112f, 0.41127f, 0.91057f), new Quaternion(-0.00625f, -0.00158f, 0.56459f, 0.82535f), new Quaternion(0.00206f, 0.00700f, 0.34311f, 0.93927f) },
                { new Quaternion(-0.09868f, -0.04243f, 0.52685f, 0.84314f), new Quaternion(-0.00439f, 0.00427f, 0.48480f, 0.87460f), new Quaternion(-0.00226f, 0.00152f, 0.27480f, 0.96150f) },
                { new Quaternion(-0.17959f, -0.07683f, 0.42993f, 0.88148f), new Quaternion(-0.00577f, 0.00464f, 0.48480f, 0.87460f), new Quaternion(0.00001f, 0.00000f, 0.27480f, 0.96150f) },
            },
        };

        /// <summary>The hand loosely open, off the weapon's grip and not yet on the cigarette. [digit, joint]</summary>
        public static readonly Quaternion[,] Open =
        {
            { new Quaternion(0.65304f, 0.22740f, -0.01111f, 0.72229f), new Quaternion(-0.00361f, -0.08311f, 0.00514f, 0.99652f), new Quaternion(-0.00668f, -0.00447f, 0.09018f, 0.99589f) },
            { new Quaternion(0.01265f, -0.15538f, 0.21379f, 0.96436f), new Quaternion(-0.00133f, -0.00150f, 0.25882f, 0.96592f), new Quaternion(-0.00096f, -0.00160f, 0.17365f, 0.98481f) },
            { new Quaternion(-0.01470f, -0.14086f, 0.21426f, 0.96646f), new Quaternion(-0.02800f, -0.02704f, 0.25862f, 0.96519f), new Quaternion(0.01143f, -0.00864f, 0.17363f, 0.98471f) },
            { new Quaternion(-0.08604f, -0.16162f, 0.21278f, 0.95979f), new Quaternion(-0.04685f, -0.04409f, 0.25828f, 0.96392f), new Quaternion(-0.08452f, -0.06101f, 0.17270f, 0.97944f) },
            { new Quaternion(-0.15362f, -0.24261f, 0.20732f, 0.93518f), new Quaternion(-0.00974f, 0.00521f, 0.25880f, 0.96587f), new Quaternion(-0.07313f, 0.11361f, 0.17206f, 0.97578f) },
        };
    }
}
