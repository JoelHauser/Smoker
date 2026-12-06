using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Read only, for the Overall tab's character (PreviewLips): the cigarette in your lips while the weapon is up.</summary>
    internal sealed partial class ArmedSmoke
    {
        internal Player PreviewOwner => _player;
        internal Transform PreviewCigarette => HasCigarette ? _cig : null;
        internal CigaretteBurn PreviewBurn => _burn;
        internal bool PreviewLit => LitNow;
    }
}
