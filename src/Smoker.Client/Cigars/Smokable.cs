using UnityEngine;

namespace Smoker.Client
{
    /// <summary>On a held cigar (and every copy made of it: thrown, dropped): which one it is, so what burns, throws and measures it uses
    /// its sizes. A cigarette carries none.</summary>
    internal sealed class Smokable : MonoBehaviour
    {
        public string Id;                   // (a public field: Instantiate copies it)

        public static SmokableProfile Of(Transform t)
        {
            var s = t != null ? t.GetComponent<Smokable>() : null;
            return s == null ? SmokableProfile.Cigarette : s.Id == SmokableProfile.Panetela.Id ? SmokableProfile.Panetela : SmokableProfile.Robusto;
        }
    }
}
