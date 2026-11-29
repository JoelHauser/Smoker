using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Utils;

namespace Smoker.Server;

public class SmokerState
{
    [JsonPropertyName("addiction")] public double Addiction { get; set; }

    [JsonPropertyName("sinceLastSmoke")] public double SinceLastSmoke { get; set; } = -1;

    [JsonPropertyName("smoked")] public int Smoked { get; set; }
    [JsonPropertyName("updatedAt")] public long UpdatedAt { get; set; }
}

public sealed class SmokerSaveRequest : SmokerState, IRequestData;

[Injectable(InjectionType.Singleton)]
public sealed class SmokerStore(SmokerContext context)
{
    private readonly ConcurrentDictionary<string, object> _locks = new();

    public SmokerState Load(string profileId)
    {
        var path = PathFor(profileId);
        lock (_locks.GetOrAdd(profileId, _ => new object()))
        {
            try
            {
                return File.Exists(path)
                    ? JsonSerializer.Deserialize<SmokerState>(File.ReadAllText(path), SmokerJson.Read) ?? new SmokerState()
                    : new SmokerState();
            }
            catch (JsonException)
            {
                // the next save would overwrite it: keep the unreadable file beside it
                try
                {
                    File.Copy(path, path + ".bad", overwrite: true);
                }
                catch (IOException)
                {
                }

                return new SmokerState();
            }
            catch (Exception)
            {
                return new SmokerState();
            }
        }
    }

    public SmokerState Save(string profileId, SmokerState incoming)
    {
        var state = new SmokerState
        {
            Addiction = Math.Clamp(double.IsFinite(incoming.Addiction) ? incoming.Addiction : 0, 0, 100),
            SinceLastSmoke = double.IsFinite(incoming.SinceLastSmoke) ? Math.Max(-1, incoming.SinceLastSmoke) : -1,
            Smoked = Math.Max(0, incoming.Smoked),
            UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };

        var path = PathFor(profileId);
        lock (_locks.GetOrAdd(profileId, _ => new object()))
        {
            Directory.CreateDirectory(context.DataDirectory);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(state, SmokerJson.Write));
            File.Move(temp, path, overwrite: true);
        }

        return state;
    }

    private string PathFor(string profileId)
    {
        var safe = new string(profileId.Where(char.IsAsciiLetterOrDigit).ToArray());
        return Path.Combine(context.DataDirectory, (safe.Length > 0 ? safe : "unknown") + ".json");
    }
}
