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
        private static readonly Queue<FallingAsh> Live = new Queue<FallingAsh>();
        private const int MaxLive = 16;           // a fast tapping spell never leaves more than this many pieces in the air

        private static void Keep(FallingAsh f)
        {
            while (Live.Count >= MaxLive)
            {
                var old = Live.Dequeue();
                if (old != null)
                {
                    Destroy(old.gameObject);
                }
            }

            Live.Enqueue(f);
        }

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
            BurnTip.Freeze(copy.transform);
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
            Keep(f);
        }

        private static Mesh _crumb;

        /// <summary>A crumb of ash, a millimetre or so, let go from the end of a long ash.</summary>
        public static void Flake(Transform cigarette, Vector3 tipLocal, Vector3 handVelocity, float tone)
        {
            var ash = cigarette != null ? cigarette.Find("Ash")?.GetComponent<MeshRenderer>() : null;
            if (ash == null || !ash.enabled || !ash.gameObject.activeInHierarchy || ash.sharedMaterial == null)
            {
                return;
            }

            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider");
            }

            if (_crumb == null)
            {
                _crumb = CigaretteLook.ToMesh(CigaretteArt.BurnAsh(0.3f, 1.6f, 0f, 0f, 77, 1), "ash_crumb");
            }

            var go = new GameObject("SmokerAshFlake") { layer = ash.gameObject.layer };
            go.transform.SetPositionAndRotation(TrueLength.DrawnPosition(cigarette) + TrueLength.DrawnRotation(cigarette) * Vector3.Scale(TrueLength.CigaretteScale, tipLocal), Random.rotation);
            go.transform.localScale = Vector3.one * Random.Range(0.12f, 0.28f);
            go.AddComponent<MeshFilter>().sharedMesh = _crumb;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ash.sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CigaretteLook.InWorldLight(r);
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", Color.black);
            block.SetColor("_Color", new Color(tone, tone, tone, 1f));
            r.SetPropertyBlock(block);
            var f = go.AddComponent<FallingAsh>();
            f._velocity = Vector3.ClampMagnitude(handVelocity, 1f) * 0.5f + Vector3.down * 0.05f + Random.insideUnitSphere * 0.03f;
            f._spin = Random.insideUnitSphere * 400f;
            f._bornAt = Time.time;
            Keep(f);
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
