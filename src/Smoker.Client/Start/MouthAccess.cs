using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>What the player wears, against MouthRules. Never changes the equipment.</summary>
    internal static class MouthAccess
    {
        private static readonly EquipmentSlot[] Worn = { EquipmentSlot.FaceCover, EquipmentSlot.Headwear };
        private static string _openLine, _coveringLine;
        private static HashSet<string> _open, _covering;
        private static bool _warned;

        /// <summary>Why the player can't get a cigarette to their mouth; null when they can. A hinged shield alone asks to be raised;
        /// with anything else there too, raising it wouldn't help.</summary>
        public static string Blocked(Player player)
        {
            if (SmokerPlugin.SmokeThroughMasks != null && SmokerPlugin.SmokeThroughMasks.Value)
            {
                return null;            // (F12: the player chose to smoke through whatever they wear)
            }

            try
            {
                ReadLists();
                Item shield = null, other = null;
                var equipment = player.InventoryController.Inventory.Equipment;
                foreach (var name in Worn)
                {
                    var root = equipment.GetSlot(name).ContainedItem;
                    if (root == null)
                    {
                        continue;
                    }

                    foreach (var item in root.GetAllItems())
                    {
                        var face = item.GetItemComponent<FaceShieldComponent>();
                        var hinge = item.GetItemComponent<TogglableComponent>();
                        var piece = new MouthRules.Piece
                        {
                            Template = item.TemplateId.ToString(),
                            FaceSlot = name == EquipmentSlot.FaceCover && Il2CppHelpers.Same(item, root),
                            Attachment = !Il2CppHelpers.Same(item, root) && item?.TryCast<ArmoredEquipment>() != null,
                            Shield = face != null,
                            Down = hinge == null || hinge.On,
                            Jaw = Jaw(item),
                        };
                        if (!MouthRules.Covers(piece, _open, _covering))
                        {
                            continue;
                        }

                        if (piece.Shield && hinge != null)
                        {
                            shield = item;
                        }
                        else
                        {
                            other = item;
                        }
                    }
                }

                return other != null ? "Something you're wearing covers your mouth." : shield != null ? "Raise your face shield to smoke." : null;
            }
            catch (Exception ex)
            {
                if (!_warned)
                {
                    _warned = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: couldn't read what is worn, smoking isn't blocked by it: {ex}");
                }

                return null;
            }
        }

        private static bool Jaw(Item item)
        {
            var armor = item.GetItemComponent<CompositeArmorComponent>();
            return armor != null && armor.ArmorColliders != null && armor.ArmorColliders.Contains(EBodyPartColliderType.Jaw);
        }

        private static void ReadLists()
        {
            var open = SmokerPlugin.MouthOpen != null ? SmokerPlugin.MouthOpen.Value : "";
            var covering = SmokerPlugin.MouthCovering != null ? SmokerPlugin.MouthCovering.Value : "";
            if (_open != null && open == _openLine && covering == _coveringLine)
            {
                return;
            }

            _openLine = open;
            _coveringLine = covering;
            _open = MouthRules.Ids(open);
            _covering = MouthRules.Ids(covering);
        }

        private static float _checkedAt = -1f;
        private static Player _checkedFor;
        private static string _last;

        /// <summary>The same, looked at five times a second at most (asked every frame of a smoke).</summary>
        public static string BlockedNow(Player player)
        {
            if (!Il2CppHelpers.Same(player, _checkedFor) || Time.time - _checkedAt > 0.2f || Time.time < _checkedAt)
            {
                _checkedFor = player;
                _checkedAt = Time.time;
                _last = Blocked(player);
            }

            return _last;
        }

        public static void Forget()
        {
            _checkedFor = null;
            _last = null;
        }
    }
}
