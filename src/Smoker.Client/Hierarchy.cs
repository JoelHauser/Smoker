using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>Small transform-tree helpers shared by the setup code.</summary>
    internal static class Hierarchy
    {
        /// <summary>The first transform named `name` at or below root, in depth-first order (the order the hands prefab's
        /// bones have always been looked up in).</summary>
        public static Transform Find(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            var pending = new Stack<Transform>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                var t = pending.Pop();
                if (t.name == name)
                {
                    return t;
                }

                for (var i = t.childCount - 1; i >= 0; i--)
                {
                    pending.Push(t.GetChild(i));
                }
            }

            return null;
        }

        /// <summary>Whether t or one of its parents is named one of `names`.</summary>
        public static bool Under(Transform t, ICollection<string> names)
        {
            for (; t != null; t = t.parent)
            {
                if (names.Contains(t.name))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Every object at or below root whose name matches, detached and destroyed at once (so a Find this frame
        /// no longer sees it). How many went.</summary>
        public static int Remove(Transform root, Func<string, bool> which)
        {
            var doomed = root.GetComponentsInChildren<Transform>(true).Where(t => t != root && which(t.name)).ToList();
            foreach (var t in doomed)
            {
                t.gameObject.SetActive(false);
                t.SetParent(null, false);
                UnityEngine.Object.Destroy(t.gameObject);
            }

            return doomed.Count;
        }

        /// <summary>The child `name` drawing a mesh: the existing one, or a new one on the parent's layer with a mesh filter
        /// and a renderer that casts no shadow.</summary>
        public static Transform MeshChild(Transform parent, string name, bool receiveShadows = true)
        {
            var t = parent.Find(name);
            if (t != null)
            {
                return t;
            }

            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = parent.gameObject.layer;
            t.gameObject.AddComponent<MeshFilter>();
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = receiveShadows;
            return t;
        }

        public static void SetLayer(Transform root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }
    }
}
