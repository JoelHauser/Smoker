using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace Smoker.Client
{
    /// <summary>The game compiles a mod's code the first time each piece of it runs: smoking's came to some 200 ms, nearly all of it in the
    /// first cigarette's frames. Compiled as the raid starts instead, a little each frame. On the main thread on purpose: compiling can
    /// run a type's static setup, the game's own types' too, and some of that may only run there.</summary>
    internal static class Compiled
    {
        private const double FrameMs = 2.0;
        private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static bool _done;

        public static string Result { get; private set; } = "";

        /// <summary>Once a session.</summary>
        public static IEnumerator Run()
        {
            if (_done)
            {
                yield break;
            }

            _done = true;
            Type[] types;
            try
            {
                types = typeof(Compiled).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray();
            }

            var frame = Stopwatch.StartNew();
            var (methods, skipped, total, worst) = (0, 0, 0.0, 0.0);
            foreach (var type in types)
            {
                if (type.ContainsGenericParameters || type.IsInterface)
                {
                    continue;
                }

                foreach (var m in type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All & ~BindingFlags.Static)))
                {
                    if (m.IsAbstract || m.ContainsGenericParameters)
                    {
                        continue;
                    }

                    var before = frame.Elapsed.TotalMilliseconds;
                    try
                    {
                        Compile(m);
                        methods++;
                    }
                    catch (Exception)
                    {
                        skipped++;              // (it compiles, or fails, when it is called, as it always did)
                    }

                    var now = frame.Elapsed.TotalMilliseconds;
                    worst = Math.Max(worst, now - before);
                    if (now >= FrameMs)
                    {
                        total += now;
                        yield return null;
                        frame.Restart();
                    }
                }
            }

            total += frame.Elapsed.TotalMilliseconds;
            Result = $"{methods} methods compiled in {total:0} ms{(skipped > 0 ? $" ({skipped} left)" : "")}, the slowest {worst:0.0} ms";
        }

        private static void Compile(MethodBase m)
        {
            // (this Unity's RuntimeHelpers.PrepareMethod is empty; asking for a method's address compiles it)
            m.MethodHandle.GetFunctionPointer();
        }
    }
}
