using System.Globalization;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>How a discard clip lets go of the cigarette: what its SmokerRelease event says (tools/clips style_classic.flick). The
    /// hand's own motion at that moment, exact at any frame rate (sampled, it was up to two frames old on a hand that is
    /// speeding up), and what the fingers add. From the camera: x right, y up, z ahead.</summary>
    internal sealed class DiscardLaunch
    {
        public Vector3 Hand, Turn;          // clip m/s of the cigarette at FlightPivot, clip deg/s (times the pace it plays at)
        public Vector3 Push, Spin;          // the fingers' own: m/s, deg/s

        /// <summary>"v=x,y,z;w=x,y,z;push=x,y,z;spin=x,y,z"; null when it isn't all there (a bundle from before this).</summary>
        public static DiscardLaunch Parse(string data)
        {
            if (string.IsNullOrEmpty(data))
            {
                return null;
            }

            var launch = new DiscardLaunch();
            var found = 0;
            foreach (var part in data.Split(';'))
            {
                var eq = part.IndexOf('=');
                if (eq <= 0 || !Read(part.Substring(eq + 1), out var v))
                {
                    return null;
                }

                switch (part.Substring(0, eq))
                {
                    case "v": launch.Hand = v; found |= 1; break;
                    case "w": launch.Turn = v; found |= 2; break;
                    case "push": launch.Push = v; found |= 4; break;
                    case "spin": launch.Spin = v; found |= 8; break;
                }
            }

            return found == 15 ? launch : null;
        }

        private static bool Read(string s, out Vector3 v)
        {
            v = UMath.Vector3Zero;
            var n = s.Split(',');
            if (n.Length != 3 || !float.TryParse(n[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v.x) ||
                !float.TryParse(n[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v.y) ||
                !float.TryParse(n[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v.z))
            {
                return false;
            }

            var sum = v.x + v.y + v.z;
            return !float.IsNaN(sum) && !float.IsInfinity(sum);
        }

        /// <summary>The middle's velocity as it leaves (camera axes, m/s). pace: the clip's speed; squash: the hands' now over the one
        /// the clip was authored at (along the view); fromPivot: from FlightPivot to the middle of what is left of it.</summary>
        public Vector3 Velocity(float pace, float squash, Vector3 fromPivot)
        {
            var v = UMath.Add(UMath.Mul(Hand, pace), Push);
            v.z = Hand.z * pace * squash + Push.z;
            return UMath.Add(v, UMath.Cross(UMath.Mul(Turn, (pace * Mathf.Deg2Rad)), fromPivot));
        }

        public Vector3 SpinAt(float pace) => UMath.Add(UMath.Mul(Turn, pace), Spin);
    }
}
