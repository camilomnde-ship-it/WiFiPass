using WiFiPass.Core.Models;

namespace WiFiPass.Core.Services;

/// <summary>
/// Linux Wi-Fi control implementation backed by NetworkManager 'nmcli'.
/// </summary>
public sealed class NmcliWifiService(ICommandRunner runner) : IWifiControlService
{
    private const string NmcliBinary = "nmcli";

    public string BackendName => "nmcli";
    public bool IsDemo => false;

    public async Task<WifiInterfaceStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var radio = await runner.RunAsync(NmcliBinary, ["radio", "wifi"], cancellationToken).ConfigureAwait(false);
        var devices = await runner.RunAsync(NmcliBinary, ["-t", "-f", "DEVICE,TYPE,STATE,CONNECTION", "device"], cancellationToken).ConfigureAwait(false);
        var wifi = await runner.RunAsync(NmcliBinary, ["-t", "-f", "IN-USE,SSID,BSSID,SIGNAL,CHAN,RATE,SECURITY", "device", "wifi", "list", "--rescan", "no"], cancellationToken).ConfigureAwait(false);

        return NmcliOutputParser.ParseStatus(radio.StandardOutput, devices.StandardOutput, wifi.StandardOutput);
    }

    public async Task<IReadOnlyList<WifiNetwork>> ScanNetworksAsync(CancellationToken cancellationToken = default)
    {
        var profiles = await GetProfilesAsync(cancellationToken).ConfigureAwait(false);
        var savedSet = profiles.Select(p => p.Ssid).ToHashSet(StringComparer.Ordinal);

        var result = await runner.RunAsync(
            NmcliBinary,
            ["-t", "-f", "IN-USE,SSID,SECURITY,SIGNAL,CHAN,BSSID", "device", "wifi", "list", "--rescan", "auto"],
            cancellationToken).ConfigureAwait(false);

        return NmcliOutputParser.ParseNetworks(result.StandardOutput, savedSet);
    }

    public async Task<IReadOnlyList<WifiProfileSummary>> GetProfilesAsync(CancellationToken cancellationToken = default)
    {
        var status = await GetStatusAsync(cancellationToken).ConfigureAwait(false);
        var result = await runner.RunAsync(
            NmcliBinary,
            ["-t", "-f", "NAME,TYPE", "connection", "show"],
            cancellationToken).ConfigureAwait(false);

        return NmcliOutputParser.ParseProfiles(result.StandardOutput, status.Ssid);
    }

    public async Task<WifiProfileDetails?> GetProfileDetailsAsync(
        string ssid,
        bool includePassword,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ssid);

        var args = new List<string> { "-t" };
        if (includePassword)
        {
            args.Add("-s");
        }

        args.AddRange([
            "-f",
            "802-11-wireless.ssid,802-11-wireless.hidden,connection.autoconnect,802-11-wireless-security.key-mgmt,802-11-wireless-security.psk",
            "connection",
            "show",
            ssid,
        ]);

        var result = await runner.RunAsync(NmcliBinary, args, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return null;
        }

        return NmcliOutputParser.ParseProfileDetails(result.StandardOutput, ssid, includePassword);
    }

    public async Task<WifiOperationResult> ConnectAsync(
        string ssid,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return WifiOperationResult.Fail("SSID cannot be empty.");
        }

        var args = new List<string> { "device", "wifi", "connect", ssid };
        if (!string.IsNullOrEmpty(password))
        {
            args.Add("password");
            args.Add(password);
        }

        var result = await runner.RunAsync(NmcliBinary, args, cancellationToken).ConfigureAwait(false);
        return result.Success
            ? WifiOperationResult.Ok($"Connected to '{ssid}'.", result.StandardOutput.Trim())
            : WifiOperationResult.Fail($"Could not connect to '{ssid}'.", FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    public async Task<WifiOperationResult> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        var status = await GetStatusAsync(cancellationToken).ConfigureAwait(false);
        var result = await runner.RunAsync(NmcliBinary, ["device", "disconnect", status.InterfaceName], cancellationToken)
            .ConfigureAwait(false);

        return result.Success
            ? WifiOperationResult.Ok($"Disconnected '{status.InterfaceName}'.", result.StandardOutput.Trim())
            : WifiOperationResult.Fail("Failed to disconnect Wi-Fi.", FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    public async Task<WifiOperationResult> SetRadioEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        var result = await runner.RunAsync(NmcliBinary, ["radio", "wifi", enabled ? "on" : "off"], cancellationToken)
            .ConfigureAwait(false);

        return result.Success
            ? WifiOperationResult.Ok(enabled ? "Wi-Fi radio enabled." : "Wi-Fi radio disabled.")
            : WifiOperationResult.Fail("Failed to toggle Wi-Fi radio.", FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    public async Task<WifiOperationResult> DeleteProfileAsync(string ssid, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return WifiOperationResult.Fail("SSID cannot be empty.");
        }

        var result = await runner.RunAsync(NmcliBinary, ["connection", "delete", ssid], cancellationToken)
            .ConfigureAwait(false);

        return result.Success
            ? WifiOperationResult.Ok($"Removed saved profile '{ssid}'.", result.StandardOutput.Trim())
            : WifiOperationResult.Fail($"Failed to remove profile '{ssid}'.", FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    private static string? FirstNonEmpty(string? a, string? b)
    {
        if (!string.IsNullOrWhiteSpace(a)) return a.Trim();
        if (!string.IsNullOrWhiteSpace(b)) return b.Trim();
        return null;
    }
}
