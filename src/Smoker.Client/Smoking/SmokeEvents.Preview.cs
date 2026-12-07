namespace Smoker.Client
{
    /// <summary>What the Overall tab's preview (PreviewSmoke) reads of the smoke in your hands. Read only: the preview owns nothing of
    /// the smoke, so opening the tab can't take a cigarette, restart a clip, reset the burn, play a sound or apply an effect.</summary>
    internal sealed partial class SmokeEvents
    {
        /// <summary>Drags begun this smoke (the draw starting at the lips).</summary>
        internal int Draws { get; private set; }

        /// <summary>Breaths out this smoke.</summary>
        internal int Exhales { get; private set; }

        /// <summary>The burn being smoked in the hands, or null while it isn't (handed to the lips, or the hands not yet holding the armed one).</summary>
        internal CigaretteBurn BurnNow => _handedOff || ResumeWaiting ? null : _burn;

        /// <summary>The coal is showing on the cigarette in the hands.</summary>
        internal bool EmberShown => _emberPart != null && _emberPart.gameObject.activeSelf;

        /// <summary>No cigarette in the hands to show: thrown, handed to the lips, or not yet taken from them.</summary>
        internal bool CigaretteAway => _released || _handedOff || ResumeWaiting;

        /// <summary>This smoke has ended (or isn't the live one): the preview lets go.</summary>
        internal bool Over => !_open || !isActiveAndEnabled || !Il2CppHelpers.Same(Live, this);
    }
}
