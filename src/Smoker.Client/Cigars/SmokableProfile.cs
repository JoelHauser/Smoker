namespace Smoker.Client
{
    /// <summary>The size of something smoked and where the lips, the fingers and the fire meet it, in metres along its axis (local +Z
    /// from the mouth end, 0, to the lit end). Plain values, no Unity calls: tests and tools/art read it. Cigars are built from
    /// one (CigarShape); the cigarette's (Cigarette) describes the parts PropLayout builds, which stay as they are.</summary>
    internal sealed partial class SmokableProfile
    {
        public string Id;
        public float Length;
        public float Radius;

        /// <summary>How far the mouth end goes into the lips, and where the fingers hold it.</summary>
        public float LipDepth;
        public float GripZ;

        /// <summary>Where the ash and coal sit, and where the smoke leaves.</summary>
        public float EmberZ => Length;
        public float SmokeZ => Length + 0.0021f;

        // --- a cigar's own shape (0 on a cigarette) ---------------------------------------------------------------------
        /// <summary>The rounded head: this long, its cap's edge at CapZ; cut at CutZ before smoking.</summary>
        public float HeadLength, CapZ, CutZ;

        /// <summary>The paper band: its middle along the axis, half its height round the back and at the medallion.</summary>
        public float BandZ, BandHalf, MedallionHalf;

        /// <summary>The wrapper leaf's tint over the natural leaf texture (RGB 0..1).</summary>
        public float[] Wrapper = { 1f, 1f, 1f };

        // --- how it burns (CigaretteBurn) -------------------------------------------------------------------------------
        /// <summary>The part that burns: from here, this long, down to MaxBurn of it by the end of the smoke (clear of the fingers).</summary>
        public float BurnStart, BurnLength, MaxBurn;

        /// <summary>Its own ash: gained per unit burnt, and where it falls by itself (in the cigarette's ash length x TipScale). 0: a
        /// cigarette's (CigaretteBurn.Reset).</summary>
        public float AshGrowth, AshBreakFrom, AshBreakTo;

        /// <summary>The burning part's share of the wrapper's map, along it: where it starts, how much.</summary>
        public float BurnV => IsCigar ? (BurnStart - CapZ) / (Length - CapZ) : 0f;
        public float BurnVLength => IsCigar ? BurnLength / (Length - CapZ) : 1f;

        public bool IsCigar => HeadLength > 0f;

        /// <summary>5 x 50, the classic robusto: 124 mm, 50/64 of an inch across.</summary>
        public static readonly SmokableProfile Robusto = new SmokableProfile
        {
            Id = "robusto", Length = 0.124f, Radius = 0.00992f, LipDepth = 0.010f, GripZ = 0.052f,
            HeadLength = 0.0105f, CapZ = 0.0105f, CutZ = 0.0022f, BandZ = 0.031f, BandHalf = 0.0052f, MedallionHalf = 0.0092f,
            BurnStart = 0.064f, BurnLength = 0.060f, MaxBurn = 0.78f, AshGrowth = 7.2f, AshBreakFrom = 3.2f, AshBreakTo = 4.2f,      // (ash falls at 23-30 mm)
        };

        /// <summary>A slim, dark panetela for the travel case: 4 1/2 x 38.</summary>
        public static readonly SmokableProfile Panetela = new SmokableProfile
        {
            Id = "panetela", Length = 0.114f, Radius = 0.00754f, LipDepth = 0.009f, GripZ = 0.048f,
            HeadLength = 0.0085f, CapZ = 0.0085f, CutZ = 0.0018f, BandZ = 0.028f, BandHalf = 0.0040f, MedallionHalf = 0.0070f,
            BurnStart = 0.060f, BurnLength = 0.054f, MaxBurn = 0.76f, AshGrowth = 8.5f, AshBreakFrom = 3.4f, AshBreakTo = 4.6f,      // (18-25 mm)
            Wrapper = new[] { 0.60f, 0.50f, 0.45f },
        };
    }
}
