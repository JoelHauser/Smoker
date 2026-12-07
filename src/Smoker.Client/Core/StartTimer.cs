using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Debug ("Animation diagnostics"): where the time goes as a smoke starts (Joel 2026-12-04: "sometimes starting smoking seems
    /// to cause a frame spike"). The hands' setup is timed step by step; a setup over 4 ms is logged with its steps and whether its brand /
    /// golden / lighter / grip were new this session (first use builds textures, meshes, controllers). The worst frame of the next two
    /// seconds is logged too, so a hitch outside the setup (the game's own hands, the first animation frames) shows as well.</summary>
    internal static class StartTimer
    {
        private static readonly Stopwatch Watch = new Stopwatch();
        private static readonly List<(string, double)> Steps = new List<(string, double)>();
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static double _last;
        private static string _what;
        private static int _until = -1;
        private static float _worst;
        private static int _worstFrame;

        public static bool On => SmokerPlugin.DebugLog != null && SmokerPlugin.DebugLog.Value;

        public static void Begin()
        {
            if (!On)
            {
                return;
            }

            Steps.Clear();
            _last = 0;
            _what = null;
            Watch.Restart();
        }

        public static void Mark(string step)
        {
            if (!On || !Watch.IsRunning)
            {
                return;
            }

            var now = Watch.Elapsed.TotalMilliseconds;
            Steps.Add((step, now - _last));
            _last = now;
        }

        /// <summary>What this smoke is made of (brand, golden, lighter, grip...): "new" if not met before this session.</summary>
        public static void What(string key)
        {
            if (On)
            {
                _what = (_what == null ? "" : _what + ", ") + (Seen.Add(key) ? "NEW " : "") + key;
            }
        }

        public static void End()
        {
            if (!On || !Watch.IsRunning)
            {
                return;
            }

            Watch.Stop();
            var total = Watch.Elapsed.TotalMilliseconds;
            if (total > 4.0)
            {
                var sb = new StringBuilder();
                foreach (var (step, ms) in Steps)
                {
                    if (ms >= 0.5)
                    {
                        sb.Append($"{step} {ms:0.0}, ");
                    }
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: start setup took {total:0.0} ms ({sb}ms each); {_what ?? "?"}");
            }

            _until = Time.frameCount + 120;
            _worst = 0f;
        }

        /// <summary>Every frame from SmokeEvents: the worst frame of the two seconds after the setup.</summary>
        public static void Frame()
        {
            if (_until < 0)
            {
                return;
            }

            if (Time.unscaledDeltaTime > _worst)
            {
                _worst = Time.unscaledDeltaTime;
                _worstFrame = Time.frameCount - (_until - 120);
            }

            if (Time.frameCount >= _until)
            {
                _until = -1;
                if (On)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: the 2 s after the start setup: worst frame {_worst * 1000f:0.0} ms, {_worstFrame} frames in");
                }
            }
        }
    }
}
