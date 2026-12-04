namespace Smoker.Client
{
    /// <summary>The settings managers' convention (BepInEx ConfigurationManager and the menus that follow it read these fields by name):
    /// only what Smoker uses.</summary>
#pragma warning disable 0649
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
    }
#pragma warning restore 0649
}
