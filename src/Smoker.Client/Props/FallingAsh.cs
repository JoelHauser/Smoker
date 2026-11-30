using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A piece of ash knocked off the tip: falls, tumbles, and is gone on landing or after a second.</summary>
    internal sealed class FallingAsh : MonoBehaviour
    {
        private Vector3 _velocity;
        private Vector3 _spin;
        private float _bornAt;
        private static int _mask = -1;

        public static void Drop(Transform ash, Vector3 handVelocity)
        {
            if (ash == null || !ash.gameObject.activeInHierarchy)
            {
                return;
            }

            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider");
            }

            var cig = ash.parent;
            var turned = cig != null ? TrueLength.DrawnRotation(cig) : Quaternion.identity;
            var at = cig != null ? TrueLength.DrawnPosition(cig) + turned * Vector3.Scale(TrueLength.CigaretteScale, ash.localPosition) : ash.position;
            var copy = Instantiate(ash.gameObject, at, cig != null ? turned * ash.localRotation : TrueLength.Live(ash));
            copy.name = "SmokerAshFlake";
            // its own size and place, the hands' squash out of it
            copy.transform.localScale = Vector3.Scale(TrueLength.CigaretteScale, ash.localScale);
            var r = copy.GetComponent<Renderer>();
            if (r != null)
            {
                // its own tone and stretch of the map, gone cold
                var block = new MaterialPropertyBlock();
                ash.GetComponent<Renderer>()?.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", Color.black);
                r.SetPropertyBlock(block);
            }

            var f = copy.AddComponent<FallingAsh>();
            f._velocity = Vector3.ClampMagnitude(handVelocity, 1f) * 0.6f + Vector3.down * 0.15f + Random.insideUnitSphere * 0.08f;
            f._spin = Random.insideUnitSphere * 500f;
            f._bornAt = Time.time;
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            _velocity += Physics.gravity * (0.6f * dt);           // ash is light: drag holds it back
            _velocity *= 1f - 1.5f * dt;
            var step = _velocity * dt;
            if (Time.time - _bornAt > 1.2f ||
                Physics.Raycast(transform.position, step.normalized, step.magnitude + 0.005f, _mask, QueryTriggerInteraction.Ignore))
            {
                Destroy(gameObject);
                return;
            }

            transform.position += step;
            transform.rotation = Quaternion.AngleAxis(_spin.magnitude * dt, _spin.normalized) * transform.rotation;
        }
    }
}
