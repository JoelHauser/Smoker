using UnityEngine;

namespace Smoker.Client
{
    /// <summary>For the tablet mod (TP9M Field Terminal), which finds these by name and works without them. While its tablet is in the hands there is no
    /// weapon and no IK of the game's to steer: the tablet's own arm goes where Palm says, once the right hand alone holds the tablet, out of
    /// the way (ArmedSmoke.Tablet.cs). Only plain numbers cross over, so neither mod needs the other to build or to run.</summary>
    public static class TabletLink
    {
        public const int Version = 1;

        /// <summary>Step's answer: a cigarette in the lips or the hand; the hand would like to go to it; the player asked for that; the hand is
        /// off with it; and is as good as back.</summary>
        public const int Smoking = 1, Due = 2, Asked = 4, Busy = 8, Homeward = 16;

        private static int _holds, _at = -10, _wantAt = -10, _want;
        private static bool _free;

        /// <summary>0: no tablet in the hands. 1: in both, or in the right one for a moment. 2: in the left one, beside the pistol.</summary>
        internal static int Holds => Time.frameCount - _at > 2 ? 0 : _holds == 3 ? 1 : _holds;

        /// <summary>The right hand is taking the tablet aside: no new draw from the lips until the left one has come.</summary>
        internal static bool MakesRoom => _holds == 3 && Holds == 1;

        /// <summary>The right hand has the tablet, out of the way: the left one may go.</summary>
        internal static bool Free => _free && Holds == 1;

        internal static bool Wanted => Time.frameCount - _wantAt <= 2;

        internal static void Want(bool asked)
        {
            _wantAt = Time.frameCount;
            _want = asked ? Due | Asked : Due;
        }

        /// <summary>Every frame the tablet is out. holds: as Holds, or 3 while the right hand takes it aside for the left one to go.</summary>
        public static int Step(int holds, bool free)
        {
            _holds = holds;
            _free = free;
            _at = Time.frameCount;
            var s = ArmedSmoke.Current;
            return s == null ? 0 : s.TabletSays | (Wanted ? _want : 0);
        }

        /// <summary>The player wants a look at it. Null when the hand goes for it as soon as it may, else why not.</summary>
        public static string Look()
        {
            var s = ArmedSmoke.Current;
            return s == null ? "no cigarette in the lips" : s.AskLook();
        }

        /// <summary>Smoking with both hands: into the lips with it, as with the mode toggle key, so that they are free. Null when it goes ahead.</summary>
        public static string ToLips()
        {
            var live = SmokeEvents.Live;
            return live == null || !live.SmokingNow ? "not smoking" : live.SwitchToArmed();
        }

        /// <summary>The left arm for the frame about to be drawn; false: it is the tablet's. All in the world.
        /// from: where the hand waits out of the view (0-2 wrist, 3-6 its turn), the shoulder (7-9), the bones' lengths (10 upper, 11 fore).
        /// to: the wrist as drawn (0-2), its turn (3-6), how far it is ours (7), which way the elbow goes (8-10), the shoulder's shift (11-13).</summary>
        public static bool Palm(float[] from, float[] to)
        {
            var s = ArmedSmoke.Current;
            return s != null && s.TabletPalm(from, to);
        }

        /// <summary>The fingers, after the arm.</summary>
        public static void Fingers()
        {
            var s = ArmedSmoke.Current;
            if (s != null && s.OnTablet)
            {
                s.PoseFingers();
            }
        }
    }
}
