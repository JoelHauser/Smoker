namespace Smoker.Client
{
    /// <summary>Whether this cigarette has really caught. The clip's curves switch the flame and the ember, but until the animator has
    /// played its first frame of a light-up the parts are as their template (or the last smoke) left them: on. In the 2026-12-03
    /// raid the first cigarette counted as lit 0.00 s in, showed its char and ash from the pack on and skipped its lighting puffs.
    /// So: the light-up is seen dark first, then a flame, then the ember. Plain C#, for tests.</summary>
    internal sealed class IgnitionGate
    {
        private bool _dark, _flamed;

        public bool Caught { get; private set; }

        public void Reset() => _dark = _flamed = Caught = false;

        /// <summary>lightUp: the light-up's state is playing; smoking: the state after it is. flame, ember: as the clip has them
        /// this frame (read before anything of ours changes them).</summary>
        public bool Step(bool lightUp, bool smoking, bool flame, bool ember)
        {
            if (Caught)
            {
                return true;
            }

            if (smoking)
            {
                return Caught = true;           // past the light-up: lit, however it got there
            }

            if (!lightUp)
            {
                return false;
            }

            _dark |= !flame && !ember;
            _flamed |= _dark && flame;
            return Caught = _flamed && ember;
        }
    }
}
