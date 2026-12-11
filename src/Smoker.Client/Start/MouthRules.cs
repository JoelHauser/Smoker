using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>Whether one worn item stands between a cigarette and the mouth (plain values: tested). In order: the player's own list
    /// (F12), the exceptions below, then the game's data:
    /// - a face shield covers the mouth when it is down and protects the jaw (the rule the game muffles the voice by,
    ///   Player.SetupSoundsFromFaceShieldComponent); one that isn't hinged is always down; a half visor (no jaw) never covers it;
    /// - anything else in the face slot covers it: the game's data can't tell a mask from a beard (or a balaclava: none of the
    ///   cloth face covers below has armor, and neither have the gas masks or the toy masks);
    /// - a helmet attachment that protects the jaw covers it (mandibles);
    /// - everything else leaves it free.
    /// Balaclavas and shemaghs leave it free, mouth hole or not: Joel 2026-12-08, the cigarette goes through the cloth (clipping is fine).
    /// Half-masks, neoprene masks, masks (armored, gas, respirators, toy and costume) and face shields cover it as before.</summary>
    internal static class MouthRules
    {
        internal struct Piece
        {
            public string Template;
            public bool FaceSlot, Attachment;       // worn on the face; mounted on a helmet
            public bool Shield, Down, Jaw;          // a face shield; down (or not hinged); protects the jaw
        }

        /// <summary>Face-slot items that leave the mouth free.</summary>
        public static readonly HashSet<string> Open = new HashSet<string>
        {
            // balaclavas with a mouth hole (measured)
            "572b7f1624597762ae139822", "58ac60eb86f77401897560ff", "59e8936686f77467ce798647", "675ac888803644528007b3f6",
            "67a9cc9cf05be177170bcd76", "67a9ccfff05be177170bcd78", "67a9cd18f05be177170bcd7a", "67a9cd28cade15e0f00123b6",
            "67a9cd381fb22063280728a6", "67a9cd55c2a2d940930aec86", "67a9cd6ecade15e0f00123b8", "68a9acd9389d6cb1f90af562",
            "68a9adc2bc09b91c4f07dbe6",
            // balaclavas without one (cloth: the cigarette goes through)
            "67f90180f07898267b0a4ed7", "67a9e9e0c185de5a4d0c2a13", "67a9ea004fb4a4a8a00d2828", "67a9e9d04fb4a4a8a00d2826",     // Arena Cup, Demon, Fear, Red Nose
            "67a9ea39de7fb0f19e077da6", "67a9e9f09de6826a650ee074", "67a9ea98de7fb0f19e077da8", "67a9ea7e4fb4a4a8a00d282a",     // Red Oni, Skull, Smile, White Oni
            "67a9ea10c185de5a4d0c2a15",                                                                                         // Yellow Oni
            "5ab8f39486f7745cd93a1cca", "68beef31a3433485d30d5ae1", "67a9dccf9de6826a650ee06a", "67a9dc769de6826a650ee066",     // Cold Fear infrared
            "67a9dce47faa4210bb0807c8", "67a9dca99de6826a650ee068", "67a9dc997faa4210bb0807c6", "67a9dcbac185de5a4d0c2a06",
            "67a9dd619de6826a650ee06c", "68beef6ca3433485d30d5ae3",
            "5ab8f4ff86f77431c60d91ba", "5b432f3d5acfc4704b4a1dfb", "5fd8d28367cb5e077335170f", "607f201b3c672b3b3a24a800",     // Ghost, Momex, Smoke, Twitch Rivals 2021
            "63626d904aa74b8fe30ab426", "6530e8587cbfc1e309011e37",                                                             // Zryachiy's, Vengeful Zryachiy's
            // shemaghs
            "5ab8f85d86f7745cd93a1cf5", "5b4325355acfc40019478126",
            // beards and mustaches (by what they are; their models aren't skinned to the head, so not measured)
            "5bd073a586f7747e6f135799", "68bedfa56b0736bebc012ad9", "68bedfdd233f2c935b0eda06", "5c1a1e3f2e221602b66cc4c2",
            "62a09dd4621468534a797ac7",
            // Crye AirFrame chops: the cheeks only
            "5c178a942e22164bef5ceca3",
        };

        /// <summary>Headwear that covers the mouth (the data gives no sign of it).</summary>
        public static readonly HashSet<string> Covering = new HashSet<string>
        {
            "59ef13ca86f77445fd0e2483",     // pumpkin helmet (measured)
            "5b4329f05acfc47a86086aa1", "66bdc28a0b603c26902b2011", "68a9a85c3e1ee5a70504c12e", "68a9a92b838d65bcb3050176",    // DevTac Ronin: closed over the face
        };

        public static bool Covers(Piece p, ICollection<string> yourOpen = null, ICollection<string> yourCovering = null)
        {
            var id = p.Template ?? "";
            if (yourOpen != null && yourOpen.Contains(id))
            {
                return false;
            }

            if (yourCovering != null && yourCovering.Contains(id))
            {
                return !p.Shield || p.Down;         // (a hinged one still opens)
            }

            if (Open.Contains(id))
            {
                return false;
            }

            if (Covering.Contains(id))
            {
                return true;
            }

            if (p.Shield)
            {
                return p.Down && p.Jaw;
            }

            return p.FaceSlot || p.Attachment && p.Jaw;
        }

        /// <summary>Item ids out of a settings line (commas, semicolons or spaces between them).</summary>
        public static HashSet<string> Ids(string line) =>
            new HashSet<string>((line ?? "").Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
    }
}
