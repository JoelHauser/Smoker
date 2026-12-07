using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Where the props' parts sit, in metres (plain values only: no Unity engine calls, so tests can read it). The single source of these numbers: PropKit builds the props from
    /// them, TrueLength, CigaretteBurn and the thrown cigarette measure against them, and tools/clips/proplayout.py mirrors
    /// them for the clip pipeline's previews (PropLayoutTests checks the two agree). The clips animate the props by these
    /// names, so a renamed part stops moving.</summary>
    internal static class PropLayout
    {
        public const string Cigarette = "SmokerCigarette";
        public const string Lighter = "SmokerLighter";
        public const string Exhale = "SmokerExhale";
        public const string Flame = "Flame";
        public const string SmokePoint = "SmokePoint";

        public const float Radius = 0.0039f;

        /// <summary>The cigarette's parts along its axis (local +Z), from the mouth end (0) to the coal, each a ring or
        /// cylinder of Radius centred on Start + Length / 2.</summary>
        public static readonly Part[] CigaretteParts =
        {
            new Part("FilterStain", 0f, 0.004f),
            new Part("Filter", 0.004f, 0.023f),
            new Part("Band", 0.027f, 0.0012f),
            new Part("Paper", PaperStart, PaperLength),
            new Part("Scorch", PaperStart + PaperLength, 0.0025f),
            new Part("Ash", PaperStart + PaperLength + 0.0025f, AshLength),
            new Part("Ember", TipZ, 0.0016f),
        };

        public const float PaperStart = 0.0282f;
        public const float PaperLength = 0.049f;
        public const float PaperEnd = PaperStart + PaperLength;
        public const float AshLength = 0.0028f;

        /// <summary>Where the lit tip is, unburnt (the ash's far end).</summary>
        public const float TipZ = PaperEnd + 0.0025f + AshLength;

        /// <summary>Where the tip smoke leaves, just past the coal.</summary>
        public const float SmokeZ = TipZ + 0.0021f;

        /// <summary>The cigarette on its carrier bone: its axis along the carrier's -Y.</summary>
        public static readonly Quaternion CigaretteRotation = new Quaternion(-0.70710678f, 0f, 0f, 0.70710678f);     // -90 deg about X

        /// <summary>The disposable lighter's flame root, on its nozzle, in the held lighter's frame (the model is the
        /// Crickent's 11.3 cm loot model held at LighterScale: a real 8.5 cm lighter).</summary>
        public static readonly Vector3 FlamePosition = UMath.Mul(new Vector3 { x = 0.0075f, y = 0f, z = -0.0566f }, LighterScale);

        /// <summary>The flame points along its local +Z; turned over, that is up out of the nozzle.</summary>
        public static readonly Quaternion FlameRotation = new Quaternion(1f, 0f, 0f, 0f);                            // 180 deg about X

        public static readonly Vector3 FlameScale = UMath.Mul(UMath.Vector3One, 1.4f);

        public const float LighterScale = 0.75f;

        /// <summary>The plain exhale's emitter under the first-person camera bone, below and in front of the mouth, pointing
        /// out and down a little (SmokeEvents moves it to the mouth for each breath).</summary>
        public static readonly Vector3 ExhalePosition = new Vector3 { x = 0f, y = -0.1f, z = -0.075f };
        public static readonly Quaternion ExhaleRotation = new Quaternion(0.7882f, 0f, 0f, 0.6154f);                 // 104 deg about X

        public readonly struct Part
        {
            public Part(string name, float start, float length)
            {
                Name = name;
                Start = start;
                Length = length;
            }

            public string Name { get; }
            public float Start { get; }
            public float Length { get; }
            public float Centre => Start + Length * 0.5f;
        }
    }
}
