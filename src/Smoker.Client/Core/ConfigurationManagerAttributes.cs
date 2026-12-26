namespace Smoker.Client
{
    /// <summary>The settings managers' convention (BepInEx ConfigurationManager and the menus that follow it read these fields by name):
    /// only what Smoker uses.</summary>
#pragma warning disable 0649
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public int? Order;          // higher comes first in its section
    }
#pragma warning restore 0649
}
