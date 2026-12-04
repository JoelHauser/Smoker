using EFT;
using EFT.Animations;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The first-person camera's rotation without the freelook (EFT 0.16.9, ProceduralWeaponAnimation: the camera's local
    /// rotation is q * Euler(HandsContainer.CameraRotation + head rotation) * _rotationOffset; the head rotation is Player.HeadRotation,
    /// the freelook). The hands and the light-up clip don't turn with the freelook; the camera does. A cigarette placed by the clip and
    /// then kept in the camera's frame took the freelook with it (Joel 2026-12-04: lit while looking aside, it stayed where he had looked).
    /// Its place in the head is taken in this frame instead; drawn from the live camera after that, it turns with the head.</summary>
    internal static class FreeLook
    {
        private static readonly AccessTools.FieldRef<ProceduralWeaponAnimation, Quaternion> Offset =
            AccessTools.FieldRefAccess<ProceduralWeaponAnimation, Quaternion>("_rotationOffset");

        public static Quaternion Unturned(Player player, Transform camera)
        {
            if (camera == null)
            {
                return Quaternion.identity;
            }

            var pwa = player != null ? player.ProceduralWeaponAnimation : null;
            if (pwa == null || pwa.HandsContainer == null || pwa.HandsContainer.CameraRotation == null)
            {
                return camera.rotation;
            }

            var head = player.HeadRotation;
            if (head == Vector3.zero)
            {
                return camera.rotation;
            }

            var cr = pwa.HandsContainer.CameraRotation.Get();
            var off = Offset(pwa);
            return camera.rotation * Quaternion.Inverse(Quaternion.Euler(cr + head) * off) * (Quaternion.Euler(cr) * off);
        }

        /// <summary>How far the freelook has the camera turned now (deg): 0 when not freelooking.</summary>
        public static float Degrees(Player player, Transform camera) =>
            camera == null ? 0f : Quaternion.Angle(camera.rotation, Unturned(player, camera));
    }
}
