using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A light-up clip's prop timeline (its SmokerTimeline event; written by tools/clips/timeline.py and
    /// evaluated the same way): the tools' moving parts, the match (shown, lit, spent, dropped) and the match's grip
    /// in the right palm. Parsed once per clip and cached.</summary>
    internal sealed class ToolTimeline
    {
        private static readonly Dictionary<string, ToolTimeline> Cache = new Dictionary<string, ToolTimeline>();
        private readonly Dictionary<string, (float T, float V)[]> _channels = new Dictionary<string, (float, float)[]>();

        public bool HasGrip { get; private set; }
        public Vector3 GripPosition { get; private set; }
        public Quaternion GripRotation { get; private set; } = UMath.QuaternionIdentity;
        public float Drop { get; private set; } = -1f;
        public bool HasGrip2 { get; private set; }
        public Vector3 Grip2Position { get; private set; }
        public Quaternion Grip2Rotation { get; private set; } = UMath.QuaternionIdentity;
        public float Grip2Pinch { get; private set; }
        public float Grip2Sign { get; private set; } = 1f;
        public bool HasMatch => _channels.ContainsKey("Match.vis");
        /// <summary>The pack startup (tools/clips/pack.py): the pack in the left IK marker's frame.</summary>
        public bool HasPackGrip { get; private set; }
        public Vector3 PackGripPosition { get; private set; }
        public Quaternion PackGripRotation { get; private set; } = UMath.QuaternionIdentity;

        public static ToolTimeline For(AnimationClip clip)
        {
            if (clip == null)
            {
                return null;
            }

            if (Cache.TryGetValue(clip.name, out var cached))
            {
                return cached;
            }

            ToolTimeline result = null;
            foreach (var e in ClipEvents.Of(clip))
            {
                if (e.functionName == "SmokerTimeline")
                {
                    result = Parse(e.stringParameter);
                    break;
                }
            }

            Cache[clip.name] = result;
            return result;
        }

        public static ToolTimeline Parse(string spec)
        {
            var tl = new ToolTimeline();
            if (string.IsNullOrEmpty(spec))
            {
                return tl;
            }

            var inv = CultureInfo.InvariantCulture;
            foreach (var section in spec.Split('|'))
            {
                var eq = section.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                var name = section.Substring(0, eq);
                var body = section.Substring(eq + 1);
                if (name == "grip")
                {
                    var f = body.Split(',');
                    if (f.Length == 7)
                    {
                        var v = new float[7];
                        for (var i = 0; i < 7; i++)
                        {
                            float.TryParse(f[i], NumberStyles.Float, inv, out v[i]);
                        }

                        tl.GripPosition = new Vector3 { x = v[0], y = v[1], z = v[2] };
                        tl.GripRotation = new Quaternion(v[3], v[4], v[5], v[6]);
                        tl.HasGrip = true;
                    }

                    continue;
                }

                if (name == "pgrip")
                {
                    var f = body.Split(',');
                    if (f.Length == 7)
                    {
                        var v = new float[7];
                        for (var i = 0; i < 7; i++)
                        {
                            float.TryParse(f[i], NumberStyles.Float, inv, out v[i]);
                        }

                        tl.PackGripPosition = new Vector3 { x = v[0], y = v[1], z = v[2] };
                        tl.PackGripRotation = new Quaternion(v[3], v[4], v[5], v[6]);
                        tl.HasPackGrip = true;
                    }

                    continue;
                }

                if (name == "grip2")
                {
                    var f = body.Split(',');
                    if (f.Length == 9)
                    {
                        var v = new float[9];
                        for (var i = 0; i < 9; i++)
                        {
                            float.TryParse(f[i], NumberStyles.Float, inv, out v[i]);
                        }

                        tl.Grip2Position = new Vector3 { x = v[0], y = v[1], z = v[2] };
                        tl.Grip2Rotation = new Quaternion(v[3], v[4], v[5], v[6]);
                        tl.Grip2Pinch = v[7];
                        tl.Grip2Sign = v[8];
                        tl.HasGrip2 = true;
                    }

                    continue;
                }

                if (name == "Match.drop")
                {
                    if (float.TryParse(body, NumberStyles.Float, inv, out var d))
                    {
                        tl.Drop = d;
                    }

                    continue;
                }

                var keys = new List<(float, float)>();
                foreach (var k in body.Split(','))
                {
                    var c = k.Split(':');
                    if (c.Length == 2 && float.TryParse(c[0], NumberStyles.Float, inv, out var t) && float.TryParse(c[1], NumberStyles.Float, inv, out var val))
                    {
                        keys.Add((t, val));
                    }
                }

                keys.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                tl._channels[name] = keys.ToArray();
            }

            return tl;
        }

        public bool Has(string channel) => _channels.ContainsKey(channel);

        /// <summary>The match in the right IK marker's frame at t (tools/clips timeline.match_offset): the grip, or on the
        /// way from the pick grip to it (Match.regrip 0..1), pivoting between the thumb and index pads about the pinch
        /// line (the grip's y) through a quarter turn, sliding from the pick's pinch point to the grip's.</summary>
        public void MatchOffset(float t, out Vector3 position, out Quaternion rotation)
        {
            if (!HasGrip2)
            {
                position = GripPosition;
                rotation = GripRotation;
                return;
            }

            var u = At("Match.regrip", t, 1f);
            var pinch = UMath.Add(GripPosition, GripRotation * new Vector3 { x = 0f, y = 0f, z = 0.010f });
            var mid = GripRotation * Quaternion.AngleAxis(-90f * Grip2Sign, UMath.Vector3Up);
            rotation = u < 0.5f ? Quaternion.Slerp(Grip2Rotation, mid, u * 2f) : Quaternion.Slerp(mid, GripRotation, u * 2f - 1f);
            var z = UMath.Lerp(Grip2Pinch, 0.010f, u);
            position = UMath.Sub(pinch, rotation * new Vector3 { x = 0f, y = 0f, z = z });
        }

        /// <summary>A channel ("Lid.ry", "Cap.tz", "Match.lit"...) at clip time t: vis/lit step, the rest smoothstep
        /// between keys, held outside them.</summary>
        public float At(string channel, float t, float fallback = 0f)
        {
            if (!_channels.TryGetValue(channel, out var keys) || keys.Length == 0)
            {
                return fallback;
            }

            if (channel.EndsWith(".vis", System.StringComparison.Ordinal) || channel.EndsWith(".lit", System.StringComparison.Ordinal) ||
                channel.EndsWith(".on", System.StringComparison.Ordinal) || channel.EndsWith(".out", System.StringComparison.Ordinal))
            {
                var v = fallback;
                foreach (var (kt, kv) in keys)
                {
                    if (kt <= t + 1e-6f)
                    {
                        v = kv;
                    }
                }

                return v;
            }

            if (t <= keys[0].T)
            {
                return keys[0].V;
            }

            for (var i = 0; i + 1 < keys.Length; i++)
            {
                if (t <= keys[i + 1].T)
                {
                    var u = UMath.Clamp01((t - keys[i].T) / UMath.Max(keys[i + 1].T - keys[i].T, 1e-6f));
                    return UMath.Lerp(keys[i].V, keys[i + 1].V, u * u * (3f - 2f * u));
                }
            }

            return keys[keys.Length - 1].V;
        }
    }
}
