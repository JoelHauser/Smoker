using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The Overall tab built its character in the same moment your smoke starts (the pack already in your hands, our smoke not
    /// begun yet: a smoke started from the open inventory, or the tab opened at the press). Joel 2026-12-06: the character held nothing.
    /// Tries HandsSetup.DressPreview again a few times a second until the smoke is live, then goes; gives up after MaxSeconds, and goes
    /// with the prefab (PlayerModelLoader.Clear -> UndressPreview -> Cancel, or the prefab switched off for the pool).</summary>
    internal sealed class PreviewWait : MonoBehaviour
    {
        public PreviewWait(System.IntPtr pointer) : base(pointer) { }

        private const float MaxSeconds = 20f, Every = 0.2f;

        private WeaponPrefab _prefab;
        private Item _item;
        private Transform _head, _facing;
        private int _layer;
        private float _since, _next;
        private string _why;

        internal static void Begin(GameObject instance, WeaponPrefab prefab, Item item, Transform head, Transform facing, int layer, string why)
        {
            var wait = instance.GetComponent<PreviewWait>() ?? instance.AddComponent<PreviewWait>();
            wait._prefab = prefab;
            wait._item = item;
            wait._head = head;
            wait._facing = facing;
            wait._layer = layer;
            wait._since = Time.unscaledTime;
            wait._next = Time.unscaledTime + Every;
            wait._why = why;
            wait.enabled = true;
        }

        internal static void Cancel(GameObject instance)
        {
            var wait = instance != null ? instance.GetComponent<PreviewWait>() : null;
            if (wait != null)
            {
                Destroy(wait);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < _next)
            {
                return;
            }

            _next = Time.unscaledTime + Every;
            string why;
            bool waiting;
            try
            {
                why = HandsSetup.DressPreview(_prefab, _item, _head, _facing, _layer, out waiting);
            }
            catch (System.Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the Overall tab's character can't smoke along: {ex}");
                Destroy(this);
                return;
            }

            if (why == null)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: Overall tab dressed {Time.unscaledTime - _since:0.0} s after it was built (then: {_why})");
                Destroy(this);
            }
            else if (!waiting || Time.unscaledTime - _since > MaxSeconds)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: Overall tab not dressed: {why}");
                Destroy(this);
            }
        }

        private void OnDisable() => Destroy(this);
    }
}
