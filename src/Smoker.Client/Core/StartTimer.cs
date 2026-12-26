using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Where the time goes as a smoke starts (Joel 2026-12-04: "sometimes starting smoking seems to cause a frame spike"). The hands'
    /// setup is timed step by step, and the frames of the next seconds (the light-up included) are watched. One log line for each raid's
    /// first smoke and for any that was slow; every one with "Animation diagnostics" on, which also says whether its brand / golden /
    /// lighter / grip were new this session.</summary>
    internal static class StartTimer
    {
        private const float Watched = 8f, SlowSetup = 8f, SlowFrame = 50f;      // s, ms, ms
        private static readonly Stopwatch Watch = new Stopwatch();
        private static readonly List<(string, double)> Steps = new List<(string, double)>();
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static double _last, _setup;
        private static string _what, _steps;
        private static bool _watching, _first = true;
        private static float _from, _worst, _worstAt, _sum;
        private static int _frames, _slow, _collections, _worstCollections, _seenCollections;

        private static bool On => SmokerPlugin.DebugLog != null && SmokerPlugin.DebugLog.Value;

        /// <summary>A raid begins: its first smoke is reported.</summary>
        public static void NewRaid()
        {
            _first = true;
            _watching = false;
        }

        public static void Begin()
        {
            Steps.Clear();
            _last = 0;
            _what = null;
            Watch.Restart();
        }

        public static void Mark(string step)
        {
            if (!Watch.IsRunning)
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
            _what = (_what == null ? "" : _what + ", ") + (Seen.Add(key) ? "NEW " : "") + key;
        }

        public static void End()
        {
            if (!Watch.IsRunning)
            {
                return;
            }

            Watch.Stop();
            _setup = Watch.Elapsed.TotalMilliseconds;
            var sb = new StringBuilder();
            foreach (var (step, ms) in Steps)
            {
                if (ms >= 0.5)
                {
                    sb.Append($"{(sb.Length > 0 ? ", " : "")}{step} {ms:0.0}");
                }
            }

            _steps = sb.ToString();
            _watching = true;
            _from = Time.realtimeSinceStartup;
            _collections = _seenCollections = GC.CollectionCount(0);
            (_worst, _worstAt, _sum, _frames, _slow, _worstCollections) = (0f, 0f, 0f, 0, 0, 0);
        }

        /// <summary>Every frame from SmokeEvents: the frames after the setup (the first of them holds the setup itself).</summary>
        public static void Frame()
        {
            if (!_watching)
            {
                return;
            }

            var ms = Time.unscaledDeltaTime * 1000f;
            var at = Time.realtimeSinceStartup - _from;
            var collections = GC.CollectionCount(0);
            _frames++;
            _sum += ms;
            if (ms > SlowFrame)
            {
                _slow++;
            }

            if (ms > _worst)
            {
                (_worst, _worstAt, _worstCollections) = (ms, at, collections - _seenCollections);
            }

            _seenCollections = collections;
            if (at >= Watched)
            {
                Report(at);
            }
        }

        private static void Report(float seconds)
        {
            _watching = false;
            if (_first || On || _setup > SlowSetup || _worst > SlowFrame)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: {(_first ? "the raid's first smoke" : "a smoke's start")}: set up in {_setup:0.0} ms{(_steps.Length > 0 ? $" ({_steps})" : "")}; " +
                                         $"the {seconds:0.0} s after it: {_sum / UMath.Max(1, _frames):0.0} ms a frame, worst {_worst:0.0} ms at {_worstAt:0.00} s" +
                                         $"{(_worstCollections > 0 ? " (a memory clean-up in it)" : "")}, {_slow} over {SlowFrame:0} ms, {_seenCollections - _collections} memory clean-ups; {_what ?? "?"}");
            }

            _first = false;
        }
    }
}
