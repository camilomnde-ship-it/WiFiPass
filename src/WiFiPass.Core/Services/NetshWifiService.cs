using System.Security;
using WiFiPass.Core.Models;

namespace WiFiPass.Core.Services;

/// <summary>
/// Windows Wi-Fi control implementation backed by netsh wlan (no shell interpolation).
/// </summary>
public sealed class NetshWifiService(ICommandRunner runner) : IWifiControlService
{
    private const string NetshBinary = "netsh";

    public string BackendName => "netsh";
    public bool IsDemo => false;

    public async Task<WifiInterfaceStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var result = await runner.RunAsync(NetshBinary, ["wlan", "show", "interfaces"], cancellationToken)
            .ConfigureAwait(false);
        return NetshOutputParser.ParseInterfaceStatus(result.StandardOutput);
    }

    public async Task<IReadOnlyList<WifiNetwork>> ScanNetworksAsync(CancellationToken cancellationToken = default)
    {
        var status = await GetStatusAsync(cancellationToken).ConfigureAwait(false);
        var profiles = await GetProfilesAsync(cancellationToken).ConfigureAwait(false);
        var savedSet = profiles.Select(p => p.Ssid).ToHashSet(StringComparer.Ordinal);

        var result = await runner.RunAsync(NetshBinary, ["wlan", "show", "networks", "mode=bssid"], cancellationToken)
            .ConfigureAwait(false);

        return NetshOutputParser.ParseNetworks(result.StandardOutput, status.Ssid, savedSet);
    }

    public async Task<IReadOnlyList<WifiProfileSummary>> GetProfilesAsync(CancellationToken cancellationToken = default)
    {
        var status = await GetStatusAsync(cancellationToken).ConfigureAwait(false);
        var result = await runner.RunAsync(NetshBinary, ["wlan", "show", "profiles"], cancellationToken)
            .ConfigureAwait(false);

        var names = NetshOutputParser.ParseProfiles(result.StandardOutput);
        return names
            .Select(name => new WifiProfileSummary(
                Ssid: name,
                IsActive: status.Ssid is not null && name.Equals(status.Ssid, StringComparison.Ordinal)))
            .ToList();
    }

    public async Task<WifiProfileDetails?> GetProfileDetailsAsync(
        string ssid,
        bool includePassword,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ssid);

        var args = includePassword
            ? new[] { "wlan", "show", "profile", $"name={ssid}", "key=clear" }
            : new[] { "wlan", "show", "profile", $"name={ssid}" };

        var result = await runner.RunAsync(NetshBinary, args, cancellationToken).ConfigureAwait(false);
        if (!result.Success && string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return null;
        }

        return NetshOutputParser.ParseProfileDetails(result.StandardOutput, ssid, includePassword);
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

        string? tempProfilePath = null;
        try
        {
            if (!string.IsNullOrEmpty(password))
            {
                tempProfilePath = Path.Combine(Path.GetTempPath(), $"wifipass-{Guid.NewGuid():N}.xml");
                var xml = BuildWpa2ProfileXml(ssid, password);
                await File.WriteAllTextAsync(tempProfilePath, xml, cancellationToken).ConfigureAwait(false);

                var addResult = await runner.RunAsync(
                    NetshBinary,
                    ["wlan", "add", "profile", $"filename={tempProfilePath}", "user=current"],
                    cancellationToken).ConfigureAwait(false);

                if (!addResult.Success)
                {
                    return WifiOperationResult.Fail(
                        $"Failed to create Wi-Fi profile for '{ssid}'.",
                        FirstNonEmpty(addResult.StandardError, addResult.StandardOutput));
                }
            }

            var connectResult = await runner.RunAsync(
                NetshBinary,
                ["wlan", "connect", $"name={ssid}"],
                cancellationToken).ConfigureAwait(false);

            return connectResult.Success
                ? WifiOperationResult.Ok($"Connecting to '{ssid}'.", connectResult.StandardOutput.Trim())
                : WifiOperationResult.Fail(
                    $"Could not connect to '{ssid}'.",
                    FirstNonEmpty(connectResult.StandardError, connectResult.StandardOutput));
        }
        finally
        {
            if (tempProfilePath is not null && File.Exists(tempProfilePath))
            {
                try
                {
                    File.Delete(tempProfilePath);
                }
                catch
                {
                    // Best effort cleanup of temporary profile XML.
                }
            }
        }
    }

    public async Task<WifiOperationResult> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        var result = await runner.RunAsync(NetshBinary, ["wlan", "disconnect"], cancellationToken)
            .ConfigureAwait(false);

        return result.Success
            ? WifiOperationResult.Ok("Disconnected from Wi-Fi.", result.StandardOutput.Trim())
            : WifiOperationResult.Fail("Failed to disconnect from Wi-Fi.", FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    public async Task<WifiOperationResult> SetRadioEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        var status = await GetStatusAsync(cancellationToken).ConfigureAwait(false);
        var interfaceName = string.IsNullOrWhiteSpace(status.InterfaceName) ? "Wi-Fi" : status.InterfaceName;
        var adminState = enabled ? "enable" : "disable";

        var result = await runner.RunAsync(
            NetshBinary,
            ["interface", "set", "interface", $"name={interfaceName}", $"admin={adminState}"],
            cancellationToken).ConfigureAwait(false);

        return result.Success
            ? WifiOperationResult.Ok(enabled ? $"Wi-Fi adapter '{interfaceName}' enabled." : $"Wi-Fi adapter '{interfaceName}' disabled.")
            : WifiOperationResult.Fail(
                $"Failed to {(enabled ? "enable" : "disable")} Wi-Fi adapter '{interfaceName}' (may require Administrator privileges).",
                FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    public async Task<WifiOperationResult> DeleteProfileAsync(string ssid, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return WifiOperationResult.Fail("SSID cannot be empty.");
        }

        var result = await runner.RunAsync(
            NetshBinary,
            ["wlan", "delete", "profile", $"name={ssid}"],
            cancellationToken).ConfigureAwait(false);

        return result.Success
            ? WifiOperationResult.Ok($"Removed saved profile '{ssid}'.", result.StandardOutput.Trim())
            : WifiOperationResult.Fail(
                $"Failed to remove profile '{ssid}'.",
                FirstNonEmpty(result.StandardError, result.StandardOutput));
    }

    public static string BuildWpa2ProfileXml(string ssid, string password)
    {
        var escapedSsid = SecurityElement.Escape(ssid) ?? string.Empty;
        var escapedPassword = SecurityElement.Escape(password) ?? string.Empty;

        return $"""
            <?xml version="1.0"?>
            <WLANProfile xmlns="http://www.microsoft.com/networking/WLAN/profile/v1">
                <name>{escapedSsid}</name>
                <SSIDConfig>
                    <SSID>
                        <name>{escapedSsid}</name>
                    </SSID>
                </SSIDConfig>
                <connectionType>ESS</connectionType>
                <connectionMode>auto</connectionMode>
                <MSM>
                    <security>
                        <authEncryption>
                            <authentication>WPA2PSK</authentication>
                            <encryption>AES</encryption>
                            <useOneX>false</useOneX>
                        </authEncryption>
                        <sharedKey>
                            <keyType>passPhrase</keyType>
                            <protected>false</protected>
                            <keyMaterial>{escapedPassword}</keyMaterial>
                        </sharedKey>
                    </security>
                </MSM>
            </WLANProfile>
            """;
    }

    private static string? FirstNonEmpty(string? a, string? b)
    {
        if (!string.IsNullOrWhiteSpace(a)) return a.Trim();
        if (!string.IsNullOrWhiteSpace(b)) return b.Trim();
        return null;
    }
}
