using SPTarkov.Server.Core.Models.Spt.Mod;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;

namespace Smoker.Server;

public record SmokerMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.mybutthasarash.smoker";
    public string Name { get; init; } = "Smoker";
    public string Author { get; init; } = "JoelHauser";
    public List<string>? Contributors { get; init; }
    public Version Version { get; init; } = new("1.0.2");
    public Range SptVersion { get; init; } = new("~4.1.0");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "https://github.com/JoelHauser/Smoker";
    public string License { get; init; } = "MIT";
}
