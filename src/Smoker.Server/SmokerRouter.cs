using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils;

namespace Smoker.Server;

[Injectable]
public sealed class SmokerRouter(JsonUtil jsonUtil, SmokerStore store, SmokerContext context) : StaticRouter(jsonUtil,
[
    new RouteAction<EmptyRequestData>("/smoker/state", (url, info, sessionId, output, token) =>
        new ValueTask<string>(JsonSerializer.Serialize(new { state = store.Load(sessionId.ToString()), config = context.Config }, SmokerJson.Write))),
    new RouteAction<SmokerSaveRequest>("/smoker/save", (url, info, sessionId, output, token) =>
        new ValueTask<string>(JsonSerializer.Serialize(new { ok = true, state = store.Save(sessionId.ToString(), info) }, SmokerJson.Write))),
]);
