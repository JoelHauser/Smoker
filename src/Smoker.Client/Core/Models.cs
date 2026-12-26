using System.Collections.Generic;

namespace Smoker.Client
{
#pragma warning disable CS0649
    internal sealed class ConfigResponse
    {
        public SmokerConfig Config;
        public List<VariantInfo> Variants;
    }

    /// <summary>One pack kind as the server resolved it (Smoker.Server ResolvedVariant): only valid, enabled variants arrive.</summary>
    internal sealed class VariantInfo
    {
        public string Id = "";
        public string ItemId = "";
        public bool Cloned;
        public string Cigarette = "";
        public string PackTexture;
        public string PackTint;
        public string TextureProperty = "_MainTex";
        public string PackLayout = "atlas";          // "atlas": the vanilla UVs into scrap_d; "faces": PackLayout's own UVs
        public string PackNormal;                    // optional normal map (RGB tangent space, green up)
        public float? PackGloss;                     // replaces the art's alpha (gloss) when set
        public string PaperTexture;                  // the cigarette's paper, tipping and filter end, per variant
        public string FilterTexture;
        public string FilterEndTexture;
        public string BandColor;
        public string TobaccoTexture;                // the cut tobacco in the unlit end
        public bool CigaretteGloss;                  // the cigarette's art carries its gloss in its alpha
        public string Cigar;                         // a box of cigars: "robusto", "robusto_wide" or "panetela" (CigarBoxDesign.For); null: cigarettes
        public string CigarLeafTexture;              // the cigar's and its box's own art, on the layout of Cigars/Art's sheets
        public string CigarTrimTexture;
        public string CigarTrimNormal;
        public string CigarBoxTexture;
        public string CigarBoxNormal;
        public string BackgroundColor;               // #RRGGBB behind the item in the inventory (ItemBackground)
        public string VariantId = "";
        public float? DurationScale;                 // x the smoke's length (burn rate)
        public bool? RequireLighter;                 // overrides packs.requireLighter
        public float? EnergyDrainPercent;            // slower energy drain after a lit cigarette (EnergyDrain)
        public float? EnergyDrainDelay;
        public float? EnergyDrainDuration;
    }

    /// <summary>The part of the server's config.json the client reads (Smoker.Server.SmokerConfig). Its defaults are what
    /// the client uses until the server answers; ConfigMirrorTests checks they and the field names match the server's.</summary>
    internal sealed class SmokerConfig
    {
        public bool Enabled = true;
        public PackConfig Packs = new PackConfig();
    }

    internal sealed class PackConfig
    {
        public List<string> Ids = new List<string>
        {
            "573475fb24597737fb1379e1",
            "573476d324597737da2adc13",
            "573476f124597737e04bf328",
            "5734770f24597738025ee254",
        };

        public bool RequireLighter;

        public List<string> LighterIds = new List<string>
        {
            "56742c284bdc2d98058b456d",
            "56742c2e4bdc2d95058b456d",
            "5e2af37686f774755a234b65",
            "5939a00786f7742fe8132936",     // Golden Zibbo lighter
        };
    }
#pragma warning restore CS0649
}
