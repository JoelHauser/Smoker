using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils;

namespace Smoker.Server;

[Injectable]
public sealed class SmokerRouter(JsonUtil jsonUtil, SmokerContext context, SmokerDatabase database) : StaticRouter(jsonUtil,
[
    // the client asks once at start-up, before any profile item exists, so every variant's pack is known in the menus too
    new RouteAction<EmptyRequestData>("/smoker/config", (url, info, sessionId, output, token) =>
        new ValueTask<string>(JsonSerializer.Serialize(new { config = context.Config, variants = database.Resolved }, SmokerJson.Write))),
]);
