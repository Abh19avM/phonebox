using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// Endpoints for controlling and streaming the extended secondary monitor:
/// - GET  /api/monitor/status   (local + paired phone)
/// - POST /api/monitor/toggle   (local settings / tray)
/// - POST /api/monitor/settings (local settings)
/// - GET  /api/monitor/stream   (WebSocket H.264 + touch input, local + paired phone over USB/Wi-Fi)
/// </summary>
internal static class MonitorApi
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public sealed record ToggleRequest(bool Enabled);

    public static void Map(IEndpointRouteBuilder app, RequestGate gate, int localPort)
    {
        app.MapGet("/api/monitor/status", (HttpContext ctx, SecondaryMonitorService monitor) =>
        {
            if (!Authorized(gate, ctx, localPort))
                return Results.Json(new { error = "not allowed here" }, statusCode: 403);
            return Results.Json(monitor.GetStatus(), Web);
        });

        app.MapPost("/api/monitor/toggle", async (HttpContext ctx, SecondaryMonitorService monitor) =>
        {
            if (ctx.Connection.LocalPort != localPort)
                return Results.Json(new { error = "local only" }, statusCode: 403);

            ToggleRequest? req;
            try { req = await ctx.Request.ReadFromJsonAsync<ToggleRequest>(Web, ctx.RequestAborted); }
            catch { return Results.BadRequest(new { error = "invalid body" }); }
            if (req is null) return Results.BadRequest(new { error = "missing body" });

            var status = await monitor.SetEnabledAsync(req.Enabled, ctx.RequestAborted);
            return Results.Json(status, Web);
        });

        app.MapPost("/api/monitor/settings", async (HttpContext ctx, SecondaryMonitorService monitor) =>
        {
            if (ctx.Connection.LocalPort != localPort)
                return Results.Json(new { error = "local only" }, statusCode: 403);

            MonitorConfig? req;
            try { req = await ctx.Request.ReadFromJsonAsync<MonitorConfig>(Web, ctx.RequestAborted); }
            catch { return Results.BadRequest(new { error = "invalid body" }); }
            if (req is null) return Results.BadRequest(new { error = "missing body" });

            var status = await monitor.UpdateSettingsAsync(req, ctx.RequestAborted);
            return Results.Json(status, Web);
        });

        app.MapGet("/api/monitor/stream", async (HttpContext ctx, SecondaryMonitorService monitor, IHostApplicationLifetime life) =>
        {
            var (port, https, method, path, origin, key, deviceId) = (
                ctx.Connection.LocalPort, ctx.Request.IsHttps, ctx.Request.Method,
                ctx.Request.Path, ctx.Request.Headers.Origin.ToString(),
                ctx.Request.Headers.Authorization.ToString(),
                ctx.Request.Headers["X-PhoneBox-Device"].ToString());

            bool StillAuthorized() => port == localPort
                || gate.PhoneAllowed(port, https, method, path, origin, key, deviceId);

            if (!StillAuthorized())
                return Results.Json(new { error = "not allowed here" }, statusCode: 403);

            if (!ctx.WebSockets.IsWebSocketRequest)
                return Results.BadRequest(new { error = "websocket required" });

            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, life.ApplicationStopping);
            await monitor.HandleWebSocketAsync(ws, StillAuthorized, linked.Token);
            return Results.Empty;
        });
    }

    private static bool Authorized(RequestGate gate, HttpContext ctx, int localPort) =>
        ctx.Connection.LocalPort == localPort
        || gate.PhoneAllowed(ctx.Connection.LocalPort, ctx.Request.IsHttps, ctx.Request.Method,
            ctx.Request.Path, ctx.Request.Headers.Origin.ToString(), ctx.Request.Headers.Authorization.ToString(),
            ctx.Request.Headers["X-PhoneBox-Device"].ToString());
}
