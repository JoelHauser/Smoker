using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The Overall tab's character while you smoke with the weapon up (Joel 2026-12-06: "when the weapon is up there is no cig
    /// displayed at all"). The item in your hands is then the weapon, which the menu body holds as usual; the cigarette is in your lips
    /// (ArmedSmoke), so a copy of it sits in the menu body's lips: the same look, burn, ash and coal, read each frame. At the right
    /// corner of the mouth, as yours is. Gone when your armed smoke ends (thrown, or handed to the hands at a weapon-down switch) or
    /// with the tab (PlayerModelLoader.Clear -> Remove).</summary>
    internal sealed class PreviewLips : MonoBehaviour
    {
        // the mouth from the menu body's head bone (as PreviewSmoke's breath), the filter there, the cigarette out to the right and down
        private const float MouthForward = 0.11f, MouthDown = 0.035f, MouthRight = 0.012f;
        private const float TurnRight = 18f, TurnDown = 14f;

        private ArmedSmoke _from;
        private Transform _head, _facing, _ember;
        private CigaretteBurn _burn;

        internal static void Begin(ArmedSmoke from, Transform head, Transform facing, int layer)
        {
            var source = from != null ? from.PreviewCigarette : null;
            if (source == null || head == null || facing == null)
            {
                return;
            }

            var copy = Instantiate(source.gameObject, facing, true);
            copy.name = "SmokerPreviewLips";
            Hierarchy.SetLayer(copy.transform, layer);
            var lips = copy.AddComponent<PreviewLips>();
            lips._from = from;
            lips._head = head;
            lips._facing = facing;
            lips._ember = copy.transform.Find("Ember");
            lips._burn = from.PreviewBurn != null ? from.PreviewBurn.MoveTo(copy.transform) : null;
            lips.Follow();
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo("Smoker: Overall tab: the character has your armed cigarette in its lips");
            }
        }

        /// <summary>The tab's character going away (PlayerModelLoader.Clear): ours off it.</summary>
        internal static void Remove(Transform poser)
        {
            if (poser == null)
            {
                return;
            }

            foreach (var lips in poser.GetComponentsInChildren<PreviewLips>(true))
            {
                Destroy(lips.gameObject);
            }
        }

        private void LateUpdate() => Follow();

        private void Follow()
        {
            if (_from == null || !ReferenceEquals(ArmedSmoke.Current, _from) || _from.PreviewCigarette == null || _head == null || _facing == null)
            {
                Destroy(gameObject);
                return;
            }

            var forward = Vector3.ProjectOnPlane(_facing.forward, Vector3.up).normalized;
            var body = Quaternion.LookRotation(forward, Vector3.up);
            var mouth = _head.position + forward * MouthForward + Vector3.down * MouthDown + body * Vector3.right * MouthRight;
            var turn = body * Quaternion.Euler(TurnDown, TurnRight, 0f);
            transform.SetPositionAndRotation(mouth, turn);

            var burn = _from.PreviewBurn;
            if (burn != null && _burn != null)
            {
                burn.CopyTo(_burn);
            }

            var lit = _from.PreviewLit;
            if (_ember != null && _ember.gameObject.activeSelf != lit)
            {
                _ember.gameObject.SetActive(lit);
            }
        }
    }
}
