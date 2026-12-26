namespace Smoker.Client
{
    /// <summary>What one of the game's first-person snack clips is for, by its name: the state our clip replaces it in.</summary>
    internal enum ClipRole { None, LightUp, Smoking, Discard, Lowered, Released, Empty }

    internal static class ClipRoles
    {
        /// <summary>item_..._start is the light-up, _use_1 the smoking, _use_2 the discard, _abort_3 the empty hands after
        /// the discard, any other _abort the hands lowered with the cigarette still held (_abort_1 a cancelled light-up, _abort_2 a cancelled
        /// smoke; or that one the hand leaving a cigar in the lips, weapon up: nothing else cancels to it in that smoke).
        /// Third-person clips (_3rd) and anything not an item clip stay the game's.</summary>
        public static ClipRole RoleOf(string gameClip)
        {
            if (string.IsNullOrEmpty(gameClip) || !gameClip.StartsWith("item_") || gameClip.Contains("_3rd"))
            {
                return ClipRole.None;
            }

            if (gameClip.EndsWith("_use_1"))
            {
                return ClipRole.Smoking;
            }

            if (gameClip.EndsWith("_use_2"))
            {
                return ClipRole.Discard;
            }

            if (gameClip.EndsWith("_start"))
            {
                return ClipRole.LightUp;
            }

            if (gameClip.EndsWith("_abort_2"))
            {
                return ClipRole.Released;
            }

            if (gameClip.EndsWith("_abort_3"))
            {
                return ClipRole.Empty;
            }

            return gameClip.Contains("_abort") ? ClipRole.Lowered : ClipRole.None;
        }
    }
}
