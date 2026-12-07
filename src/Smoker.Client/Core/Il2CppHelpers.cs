using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Small bridges between managed code and the IL2CPP game (SPT 5).</summary>
    internal static class Il2CppHelpers
    {
        /// <summary>ReferenceEquals that knows IL2CPP: two wrappers of one game object are the same object (by native pointer);
        /// anything managed compares as before.</summary>
        public static bool Same(object a, object b) =>
            a is Il2CppObjectBase x && b is Il2CppObjectBase y ? x.Pointer == y.Pointer : ReferenceEquals(a, b);

        /// <summary>AssetBundle.LoadAllAssets&lt;T&gt;: the generic overload is stripped; load by IL2CPP type and cast each. Not named LoadAll:
        /// the interop has an instance LoadAll&lt;T&gt;() (Unity's old one, returns null here), and an instance method beats an extension.</summary>
        public static T[] LoadAllOf<T>(this AssetBundle bundle) where T : UnityEngine.Object =>
            Typed<T>(bundle.LoadAllAssets(Il2CppType.Of<T>())).ToArray();

        public static AssetBundleRequest LoadAllAsync<T>(this AssetBundle bundle) where T : UnityEngine.Object =>
            bundle.LoadAllAssetsAsync(Il2CppType.Of<T>());

        /// <summary>The assets of type T in an IL2CPP object array (wrappers come back as UnityEngine.Object).</summary>
        public static IEnumerable<T> Typed<T>(IEnumerable<UnityEngine.Object> objects) where T : UnityEngine.Object
        {
            if (objects == null)
            {
                yield break;
            }

            foreach (var o in objects)
            {
                var t = o != null ? o.TryCast<T>() : null;
                if (t != null)
                {
                    yield return t;
                }
            }
        }

        /// <summary>A managed lambda as the game's Il2CppSystem.Func.</summary>
        public static Il2CppSystem.Func<T> Fn<T>(Func<T> f) => DelegateSupport.ConvertDelegate<Il2CppSystem.Func<T>>(f);

        /// <summary>`boxed is TEnum value` for a boxed IL2CPP enum (Il2CppSystem.Enum).</summary>
        public static bool IsEnum<TEnum>(Il2CppSystem.Object boxed, out TEnum value) where TEnum : unmanaged, Enum
        {
            if (boxed != null && boxed.GetIl2CppType().Equals(Il2CppType.Of<TEnum>()))
            {
                value = boxed.Unbox<TEnum>();
                return true;
            }

            value = default;
            return false;
        }
    }
}
