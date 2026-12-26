namespace Smoker.Client
{
    /// <summary>A text's hash that is the same at every start: string.GetHashCode is made anew each time the game starts on SPT 5's
    /// .NET, and an icon key saved to disk must not change (FNV-1a).</summary>
    internal static class StableHash
    {
        public static int Of(string text)
        {
            unchecked
            {
                var h = (int)2166136261;
                foreach (var c in text)
                {
                    h = (h ^ c) * 16777619;
                }

                return h;
            }
        }
    }
}
