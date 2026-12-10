using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>Engine calls EFT 1.3.5 may not have (SPT 5): each "ICall ... was not resolved" turns its call into a no-op
    /// (setters) or its fallback (getters) for the rest of the session, logged once. Only for cosmetic settings: the
    /// particle, light and probe tuning, property-block copies, lighting reads.</summary>
    internal static class EngineSafe
    {
        private static readonly HashSet<string> Missing = new HashSet<string>();

        public static void Set(string what, Action set)
        {
            if (Missing.Contains(what))
            {
                return;
            }

            try
            {
                set();
            }
            catch (Exception ex) when (IsMissing(ex))
            {
                Note(what);
            }
        }

        public static T Get<T>(string what, Func<T> get, T fallback)
        {
            if (Missing.Contains(what))
            {
                return fallback;
            }

            try
            {
                return get();
            }
            catch (Exception ex) when (IsMissing(ex))
            {
                Note(what);
                return fallback;
            }
        }

        private static bool IsMissing(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e.Message != null && e.Message.Contains("was not resolved"))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Note(string what)
        {
            if (Missing.Add(what))
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: {what} isn't in this game build, skipped from now on (cosmetic)");
            }
        }
    }
}
