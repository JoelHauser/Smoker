using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Smoker.Client
{
    /// <summary>Slow work that needs nothing of Unity's (drawing a texture's pixels, unpacking a sheet, decoding the sounds), done on
    /// another thread before it is asked for. Take hands it over: at once when it is ready, after the rest of it when it is being done, and
    /// made there and then when nobody asked ahead: so a caller never depends on the preparing, it is only quicker for it.</summary>
    internal static class Prepared
    {
        private static readonly ConcurrentDictionary<string, Lazy<object>> Asked = new ConcurrentDictionary<string, Lazy<object>>();
        private static readonly HashSet<string> Taken = new HashSet<string>();         // (the main thread's: what has been used isn't made again)
        private static Task _work = Task.CompletedTask;

        /// <summary>Asks for `name`, unless it was asked for or used before. Nothing starts until Start.</summary>
        public static void Add(string name, Func<object> make)
        {
            if (!Taken.Contains(name))
            {
                Asked.TryAdd(name, new Lazy<object>(make, LazyThreadSafetyMode.ExecutionAndPublication));
            }
        }

        /// <summary>Works through what has been asked for, one thing after another on one other thread.</summary>
        public static void Start()
        {
            var todo = new List<Lazy<object>>(Asked.Values);
            todo.RemoveAll(l => l.IsValueCreated);
            if (todo.Count == 0)
            {
                return;
            }

            _work = _work.ContinueWith(before =>
            {
                foreach (var l in todo)
                {
                    try
                    {
                        GC.KeepAlive(l.Value);
                    }
                    catch (Exception)
                    {
                        // (Take tries it again itself, and its caller says what went wrong)
                    }
                }
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        public static bool Busy => !_work.IsCompleted;

        public static T Take<T>(string name, Func<T> make)
        {
            Taken.Add(name);
            if (Asked.TryRemove(name, out var l))
            {
                try
                {
                    return (T)l.Value;
                }
                catch (Exception)
                {
                    // made here instead
                }
            }

            return make();
        }

        /// <summary>What nobody came for (their memory).</summary>
        public static void Clear() => Asked.Clear();
    }
}
