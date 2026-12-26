namespace Smoker.Client
{
    internal sealed partial class SmokableProfile
    {
        /// <summary>The cigarette as PropLayout and the clips have it (read from them, never the other way round).</summary>
        public static readonly SmokableProfile Cigarette = new SmokableProfile
        {
            Id = "cigarette", Length = PropLayout.TipZ, Radius = PropLayout.Radius, LipDepth = 0.006f, GripZ = TrueLength.GripZ,
            BurnStart = PropLayout.PaperStart, BurnLength = PropLayout.PaperLength, MaxBurn = CigaretteBurn.MaxBurn,
        };

        /// <summary>The coal's, char's and ash's meshes are the cigarette's, this many times the size.</summary>
        public float TipScale => Radius / PropLayout.Radius;
    }
}
