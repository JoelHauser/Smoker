using UnityEngine;

namespace Smoker.Client
{
    /// <summary>On a held cigar (and every copy made of it: thrown, dropped): which one it is, so what burns, throws and measures it uses
    /// its sizes. A cigarette carries none. An empty child names it (SPT 5: Instantiate doesn't copy an injected component's managed
    /// fields, so a component's Id came out empty on every copy).</summary>
    internal static class Smokable
    {
        private const string Mark = "SmokerKind_";

        public static void Set(Transform t, SmokableProfile p)
        {
            var mark = new GameObject(Mark + p.Id).transform;
            mark.SetParent(t, false);
            mark.gameObject.layer = t.gameObject.layer;
        }

        public static SmokableProfile Of(Transform t) =>
            t == null ? SmokableProfile.Cigarette :
            t.Find(PanetelaMark) != null ? SmokableProfile.Panetela :
            t.Find(RobustoMark) != null ? SmokableProfile.Robusto : SmokableProfile.Cigarette;

        private static readonly string PanetelaMark = Mark + SmokableProfile.Panetela.Id, RobustoMark = Mark + SmokableProfile.Robusto.Id;
    }
}
