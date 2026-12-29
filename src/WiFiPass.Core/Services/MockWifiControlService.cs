using WiFiPass.Core.Models;

namespace WiFiPass.Core.Services;

/// <summary>
/// Thread-safe in-memory Wi-Fi control service for testing, CI, and environments without Wi-Fi hardware.
/// </summary>
public sealed class MockWifiControlService : IWifiControlService
{
    private readonly object _lock = new();
    private bool _radioEnabled = true;
    private string? _connectedSsid = "StudioFiber-5G";
    private readonly List<MockNetworkRecord> _networks;
    private readonly Dictionary<string, WifiProfileDetails> _profiles;

    public string BackendName => "demo";
    public bool IsDemo => true;

    public MockWifiControlService()
    {
        _networks =
        [
            new("StudioFiber-5G", "WPA3-Personal", "GCMP", 92, "802.11ax", 36, "5 GHz", 2, "a4:2b:8c:10:44:21"),
            new("StudioFiber-2.4G", "WPA2-Personal", "CCMP", 86, "802.11n", 6, "2.4 GHz", 1, "a4:2b:8c:10:44:20"),
            new("CafeCentral Guest", "Open", "None", 71, "802.11ac", 11, "2.4 GHz", 3, "d8:50:e6:21:9c:08"),
            new("Lab:Mesh_Office", "WPA2-Personal", "CCMP", 64, "802.11ax", 149, "5 GHz", 4, "3c:7c:3f:88:12:aa"),
            new("NeighborNet_24", "WPA2-Personal", "CCMP", 42, "802.11n", 1, "2.4 GHz", 1, "70:4f:57:02:f1:9b"),
            new("Workshop-IoT", "WPA2-Personal", "CCMP", 35, "802.11g", 11, "2.4 GHz", 1, "bc:ee:7b:45:19:c2"),
        ];

        _profiles = new Dictionary<string, WifiProfileDetails>(StringComparer.Ordinal)
        {
            ["StudioFiber-5G"] = new("StudioFiber-5G", "WPA3-Personal", "GCMP", "Connect automatically", "demo-fiber-5g-key", false, true),
            ["StudioFiber-2.4G"] = new("StudioFiber-2.4G", "WPA2-Personal", "CCMP", "Connect automatically", "demo-fiber-24-key", false, true),
            ["CafeCentral Guest"] = new("CafeCentral Guest", "Open", "None", "Connect manually", null, false, false),
            ["Lab:Mesh_Office"] = new("Lab:Mesh_Office", "WPA2-Personal", "CCMP", "Connect automatically", "demo-lab:key;2026", true, true),
            ["TravelHotspot"] = new("TravelHotspot", "WPA2-Personal", "CCMP", "Connect manually", "demo-hotspot-pass", false, true),
        };
    }

    public Task<WifiInterfaceStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var net = _radioEnabled && _connectedSsid is not null
                ? _networks.FirstOrDefault(n => n.Ssid.Equals(_connectedSsid, StringComparison.Ordinal))
                : null;

            var connected = _radioEnabled && net is not null;
            var status = new WifiInterfaceStatus(
                Backend: BackendName,
                InterfaceName: "Wi-Fi (Demo)",
                Description: "Simulated Wireless Adapter (Demo Mode)",
                RadioEnabled: _radioEnabled,
                Connected: connected,
                State: !_radioEnabled ? "radio off" : (connected ? "connected" : "disconnected"),
                Ssid: connected ? net!.Ssid : null,
                Bssid: connected ? net!.Bssid : null,
                SignalPercent: connected ? net!.SignalPercent : null,
                RadioType: connected ? net!.RadioType : null,
                Channel: connected ? net!.Channel : null,
                Band: connected ? net!.Band : null,
                Authentication: connected ? net!.Security : null,
                Cipher: connected ? net!.Encryption : null,
                ReceiveRateMbps: connected ? 866.7 : null,
                TransmitRateMbps: connected ? 780.0 : null,
                ProfileName: connected ? net!.Ssid : null,
                IsDemo: true);

            return Task.FromResult(status);
        }
    }

    public Task<IReadOnlyList<WifiNetwork>> ScanNetworksAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (!_radioEnabled)
            {
                return Task.FromResult<IReadOnlyList<WifiNetwork>>([]);
            }

            var list = _networks
                .Select(n => new WifiNetwork(
                    Ssid: n.Ssid,
                    Security: n.Security,
                    Encryption: n.Encryption,
                    SignalPercent: n.SignalPercent,
                    RadioType: n.RadioType,
                    Channel: n.Channel,
                    Band: n.Band,
                    BssidCount: n.BssidCount,
                    IsConnected: _connectedSsid is not null && n.Ssid.Equals(_connectedSsid, StringComparison.Ordinal),
                    IsSaved: _profiles.ContainsKey(n.Ssid)))
                .OrderByDescending(n => n.IsConnected)
                .ThenByDescending(n => n.SignalPercent)
                .ThenBy(n => n.Ssid, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return Task.FromResult<IReadOnlyList<WifiNetwork>>(list);
        }
    }

    public Task<IReadOnlyList<WifiProfileSummary>> GetProfilesAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var list = _profiles.Values
                .OrderByDescending(p => _radioEnabled && _connectedSsid is not null && p.Ssid.Equals(_connectedSsid, StringComparison.Ordinal))
                .ThenBy(p => p.Ssid, StringComparer.OrdinalIgnoreCase)
                .Select(p => new WifiProfileSummary(
                    Ssid: p.Ssid,
                    IsActive: _radioEnabled && _connectedSsid is not null && p.Ssid.Equals(_connectedSsid, StringComparison.Ordinal),
                    SecurityHint: p.Authentication))
                .ToList();

            return Task.FromResult<IReadOnlyList<WifiProfileSummary>>(list);
        }
    }

    public Task<WifiProfileDetails?> GetProfileDetailsAsync(
        string ssid,
        bool includePassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return Task.FromResult<WifiProfileDetails?>(null);
        }

        lock (_lock)
        {
            if (!_profiles.TryGetValue(ssid, out var profile))
            {
                return Task.FromResult<WifiProfileDetails?>(null);
            }

            var result = includePassword
                ? profile
                : profile with { Password = null };

            return Task.FromResult<WifiProfileDetails?>(result);
        }
    }

    public Task<WifiOperationResult> ConnectAsync(
        string ssid,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return Task.FromResult(WifiOperationResult.Fail("SSID cannot be empty."));
        }

        lock (_lock)
        {
            if (!_radioEnabled)
            {
                return Task.FromResult(WifiOperationResult.Fail("Wi-Fi radio is turned off. Enable it first."));
            }

            var network = _networks.FirstOrDefault(n => n.Ssid.Equals(ssid, StringComparison.Ordinal));
            var hasSavedProfile = _profiles.ContainsKey(ssid);

            if (network is null && !hasSavedProfile)
            {
                return Task.FromResult(WifiOperationResult.Fail($"Network '{ssid}' was not found."));
            }

            if (network is not null && !network.Security.Equals("Open", StringComparison.OrdinalIgnoreCase))
            {
                if (!hasSavedProfile && string.IsNullOrEmpty(password))
                {
                    return Task.FromResult(WifiOperationResult.Fail($"A password is required to connect to '{ssid}'."));
                }

                if (!string.IsNullOrEmpty(password))
                {
                    _profiles[ssid] = new WifiProfileDetails(
                        Ssid: ssid,
                        Authentication: network.Security,
                        Cipher: network.Encryption,
                        ConnectionMode: "Connect automatically",
                        Password: password,
                        IsHidden: false,
                        HasPassword: true);
                }
            }
            else if (network is not null && !hasSavedProfile)
            {
                _profiles[ssid] = new WifiProfileDetails(
                    Ssid: ssid,
                    Authentication: "Open",
                    Cipher: "None",
                    ConnectionMode: "Connect manually",
                    Password: null,
                    IsHidden: false,
                    HasPassword: false);
            }

            _connectedSsid = ssid;
            return Task.FromResult(WifiOperationResult.Ok($"Connected to '{ssid}' (demo mode)."));
        }
    }

    public Task<WifiOperationResult> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (_connectedSsid is null)
            {
                return Task.FromResult(WifiOperationResult.Ok("Already disconnected (demo mode)."));
            }

            var previous = _connectedSsid;
            _connectedSsid = null;
            return Task.FromResult(WifiOperationResult.Ok($"Disconnected from '{previous}' (demo mode)."));
        }
    }

    public Task<WifiOperationResult> SetRadioEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            _radioEnabled = enabled;
            if (!enabled)
            {
                _connectedSsid = null;
            }
            return Task.FromResult(WifiOperationResult.Ok(enabled ? "Wi-Fi radio enabled (demo mode)." : "Wi-Fi radio disabled (demo mode)."));
        }
    }

    public Task<WifiOperationResult> DeleteProfileAsync(string ssid, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return Task.FromResult(WifiOperationResult.Fail("SSID cannot be empty."));
        }

        lock (_lock)
        {
            if (!_profiles.Remove(ssid))
            {
                return Task.FromResult(WifiOperationResult.Fail($"Saved profile '{ssid}' not found."));
            }

            if (_connectedSsid is not null && _connectedSsid.Equals(ssid, StringComparison.Ordinal))
            {
                _connectedSsid = null;
            }

            return Task.FromResult(WifiOperationResult.Ok($"Removed saved profile '{ssid}' (demo mode)."));
        }
    }

    private sealed record MockNetworkRecord(
        string Ssid,
        string Security,
        string Encryption,
        int SignalPercent,
        string RadioType,
        int Channel,
        string Band,
        int BssidCount,
        string Bssid);
}
