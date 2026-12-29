using System.Text;
using WiFiPass.Core.Models;
using WiFiPass.Core.Services;
using WiFiPass.Core.Utilities;

namespace WiFiPass.Web;

public sealed class Program
{
    public static void Main(string[] args)
    {
        var forceDemo = args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));
        var filteredArgs = args.Where(a => !a.Equals("--demo", StringComparison.OrdinalIgnoreCase)).ToArray();

        var webRoot = Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"))
            ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
            : Path.Combine(AppContext.BaseDirectory, "wwwroot");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = filteredArgs,
            WebRootPath = webRoot,
        });

        // Bind to loopback by default so local Wi-Fi credentials are never exposed to the LAN unless explicitly overridden.
        if (string.IsNullOrEmpty(builder.Configuration["urls"]) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
        {
            builder.WebHost.UseUrls("http://127.0.0.1:5080");
        }

        builder.Services.AddSingleton<IWifiControlService>(_ => WifiControlFactory.Create(forceDemo));

        var app = builder.Build();
        ConfigureApp(app);
        app.Run();
    }

    public static void ConfigureApp(WebApplication app)
    {
        // Defensive security headers for a local control panel that handles sensitive Wi-Fi keys.
        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["Cache-Control"] = ctx.Request.Path.StartsWithSegments("/api")
                ? "no-store"
                : "no-cache";
            ctx.Response.Headers["Content-Security-Policy"] =
                "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'";

            // Block cross-origin state-changing requests (basic CSRF defense).
            if (HttpMethods.IsPost(ctx.Request.Method) ||
                HttpMethods.IsPut(ctx.Request.Method) ||
                HttpMethods.IsDelete(ctx.Request.Method))
            {
                if (ctx.Request.Headers.TryGetValue("Origin", out var originValues))
                {
                    var origin = originValues.ToString();
                    if (Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
                    {
                        var sameHost = string.Equals(originUri.Authority, ctx.Request.Host.Value, StringComparison.OrdinalIgnoreCase);
                        if (!sameHost)
                        {
                            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                            await ctx.Response.WriteAsJsonAsync(WifiOperationResult.Fail("Cross-origin write request blocked."));
                            return;
                        }
                    }
                }
            }

            await next();
        });

        app.UseDefaultFiles();
        app.UseStaticFiles();

        var api = app.MapGroup("/api");

        api.MapGet("/status", async (IWifiControlService wifi, CancellationToken ct) =>
            Results.Ok(await wifi.GetStatusAsync(ct)));

        api.MapGet("/networks", async (IWifiControlService wifi, CancellationToken ct) =>
            Results.Ok(await wifi.ScanNetworksAsync(ct)));

        api.MapGet("/profiles", async (IWifiControlService wifi, CancellationToken ct) =>
            Results.Ok(await wifi.GetProfilesAsync(ct)));

        api.MapGet("/profiles/details", async (
            string? ssid,
            bool? reveal,
            IWifiControlService wifi,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(ssid))
            {
                return Results.BadRequest(WifiOperationResult.Fail("Query parameter 'ssid' is required."));
            }

            var includePassword = reveal ?? false;
            var details = await wifi.GetProfileDetailsAsync(ssid, includePassword, ct);
            if (details is null)
            {
                return Results.NotFound(WifiOperationResult.Fail($"Profile '{ssid}' not found."));
            }

            var qrPayload = includePassword || !details.HasPassword
                ? WifiQrCode.BuildPayload(details)
                : null;

            return Results.Ok(new
            {
                details.Ssid,
                details.Authentication,
                details.Cipher,
                details.ConnectionMode,
                details.IsHidden,
                details.HasPassword,
                Password = includePassword ? details.Password : (details.HasPassword ? "[REDACTED]" : null),
                QrPayload = qrPayload,
            });
        });

        api.MapPost("/connect", async (
            ConnectRequest request,
            IWifiControlService wifi,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Ssid))
            {
                return Results.BadRequest(WifiOperationResult.Fail("SSID is required."));
            }

            var result = await wifi.ConnectAsync(request.Ssid, request.Password, ct);
            return result.Success ? Results.Ok(result) : Results.BadRequest(result);
        });

        api.MapPost("/disconnect", async (IWifiControlService wifi, CancellationToken ct) =>
        {
            var result = await wifi.DisconnectAsync(ct);
            return result.Success ? Results.Ok(result) : Results.BadRequest(result);
        });

        api.MapPost("/radio", async (
            RadioRequest request,
            IWifiControlService wifi,
            CancellationToken ct) =>
        {
            var result = await wifi.SetRadioEnabledAsync(request.Enabled, ct);
            return result.Success ? Results.Ok(result) : Results.BadRequest(result);
        });

        api.MapDelete("/profiles", async (
            string? ssid,
            IWifiControlService wifi,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(ssid))
            {
                return Results.BadRequest(WifiOperationResult.Fail("Query parameter 'ssid' is required."));
            }

            var result = await wifi.DeleteProfileAsync(ssid, ct);
            return result.Success ? Results.Ok(result) : Results.BadRequest(result);
        });

        api.MapGet("/export", async (
            string? format,
            bool? includePasswords,
            IWifiControlService wifi,
            CancellationToken ct) =>
        {
            var normalizedFormat = (format ?? "json").ToLowerInvariant();
            if (normalizedFormat is not ("json" or "csv"))
            {
                return Results.BadRequest(WifiOperationResult.Fail("Supported formats are 'json' and 'csv'."));
            }

            var withSecrets = includePasswords ?? false;
            var profiles = await wifi.GetProfilesAsync(ct);
            var details = new List<WifiProfileDetails>();
            foreach (var p in profiles)
            {
                var d = await wifi.GetProfileDetailsAsync(p.Ssid, withSecrets, ct);
                if (d is not null)
                {
                    details.Add(d);
                }
            }

            if (normalizedFormat == "csv")
            {
                var csv = WifiExporter.ToCsv(details, withSecrets);
                return Results.File(
                    Encoding.UTF8.GetBytes(csv),
                    "text/csv; charset=utf-8",
                    withSecrets ? "wifi-profiles-with-keys.csv" : "wifi-profiles.csv");
            }

            var json = WifiExporter.ToJson(details, withSecrets);
            return Results.File(
                Encoding.UTF8.GetBytes(json),
                "application/json; charset=utf-8",
                withSecrets ? "wifi-profiles-with-keys.json" : "wifi-profiles.json");
        });
    }

    public sealed record ConnectRequest(string Ssid, string? Password);
    public sealed record RadioRequest(bool Enabled);
}
