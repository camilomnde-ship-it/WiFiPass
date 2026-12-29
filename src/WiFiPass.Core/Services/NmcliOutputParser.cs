using System.Globalization;
using System.Text;
using WiFiPass.Core.Models;

namespace WiFiPass.Core.Services;

/// <summary>
/// Parses terse (-t) colon-delimited output from Linux NetworkManager 'nmcli', handling escaped colons and backslashes.
/// </summary>
public static class NmcliOutputParser
{
    public static IReadOnlyList<string> SplitTerseLine(string line)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        var escaping = false;

        foreach (var ch in line)
        {
            if (escaping)
            {
                sb.Append(ch);
                escaping = false;
                continue;
            }

            if (ch == '\\')
            {
                escaping = true;
                continue;
            }

            if (ch == ':')
            {
                fields.Add(sb.ToString());
                sb.Clear();
                continue;
            }

            sb.Append(ch);
        }

        if (escaping)
        {
            sb.Append('\\');
        }

        fields.Add(sb.ToString());
        return fields;
    }

    public static bool ParseRadioEnabled(string output)
    {
        var trimmed = output.Trim();
        return trimmed.Equals("enabled", StringComparison.OrdinalIgnoreCase);
    }

    public static WifiInterfaceStatus ParseStatus(
        string radioOutput,
        string deviceOutput,
        string activeWifiOutput)
    {
        var radioEnabled = ParseRadioEnabled(radioOutput);
        string interfaceName = "wlan0";
        string state = radioEnabled ? "disconnected" : "radio off";
        string? profileName = null;

        foreach (var rawLine in SplitLines(deviceOutput))
        {
            if (string.IsNullOrWhiteSpace(rawLine)) continue;
            var fields = SplitTerseLine(rawLine);
            // DEVICE:TYPE:STATE:CONNECTION
            if (fields.Count >= 4 && fields[1].Equals("wifi", StringComparison.OrdinalIgnoreCase))
            {
                interfaceName = fields[0];
                state = fields[2].ToLowerInvariant();
                profileName = string.IsNullOrWhiteSpace(fields[3]) ? null : fields[3];
                break;
            }
        }

        string? ssid = null;
        string? bssid = null;
        int? signal = null;
        int? channel = null;
        string? security = null;
        double? rate = null;
        bool connected = false;

        foreach (var rawLine in SplitLines(activeWifiOutput))
        {
            if (string.IsNullOrWhiteSpace(rawLine)) continue;
            var fields = SplitTerseLine(rawLine);
            // IN-USE:SSID:BSSID:SIGNAL:CHAN:RATE:SECURITY
            if (fields.Count >= 7 && fields[0].Trim() == "*")
            {
                connected = true;
                ssid = fields[1];
                bssid = fields[2];
                signal = ParseInt(fields[3]);
                channel = ParseInt(fields[4]);
                rate = ParseRateMbps(fields[5]);
                security = string.IsNullOrWhiteSpace(fields[6]) ? "Open" : fields[6];
                break;
            }
        }

        return new WifiInterfaceStatus(
            Backend: "nmcli",
            InterfaceName: interfaceName,
            Description: "NetworkManager Wireless Interface",
            RadioEnabled: radioEnabled || connected,
            Connected: connected,
            State: connected ? "connected" : state,
            Ssid: connected ? ssid : null,
            Bssid: connected ? bssid : null,
            SignalPercent: connected ? signal : null,
            RadioType: connected ? "802.11" : null,
            Channel: connected ? channel : null,
            Band: connected && channel is int ch ? NetshOutputParser.InferBandFromChannel(ch) : null,
            Authentication: connected ? security : null,
            Cipher: null,
            ReceiveRateMbps: connected ? rate : null,
            TransmitRateMbps: connected ? rate : null,
            ProfileName: connected ? (profileName ?? ssid) : null);
    }

    public static IReadOnlyList<WifiNetwork> ParseNetworks(string output, IReadOnlySet<string>? savedProfiles = null)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var networks = new List<WifiNetwork>();
        foreach (var rawLine in SplitLines(output))
        {
            if (string.IsNullOrWhiteSpace(rawLine)) continue;
            var fields = SplitTerseLine(rawLine);
            // IN-USE:SSID:SECURITY:SIGNAL:CHAN:BSSID
            if (fields.Count < 5) continue;

            var ssid = fields[1].Trim();
            if (ssid.Length == 0) continue;

            var inUse = fields[0].Trim() == "*";
            var security = string.IsNullOrWhiteSpace(fields[2]) ? "Open" : fields[2].Trim();
            var signal = Math.Clamp(ParseInt(fields[3]) ?? 0, 0, 100);
            var channel = ParseInt(fields[4]);

            networks.Add(new WifiNetwork(
                Ssid: ssid,
                Security: security,
                Encryption: security.Equals("Open", StringComparison.OrdinalIgnoreCase) ? "None" : "AES/TKIP",
                SignalPercent: signal,
                RadioType: "802.11",
                Channel: channel,
                Band: channel is int ch ? NetshOutputParser.InferBandFromChannel(ch) : null,
                BssidCount: 1,
                IsConnected: inUse,
                IsSaved: savedProfiles is not null && savedProfiles.Contains(ssid)));
        }

        return networks
            .GroupBy(n => n.Ssid, StringComparer.Ordinal)
            .Select(g => new WifiNetwork(
                Ssid: g.Key,
                Security: g.OrderByDescending(x => x.IsConnected).ThenByDescending(x => x.SignalPercent).First().Security,
                Encryption: g.First().Encryption,
                SignalPercent: g.Max(x => x.SignalPercent),
                RadioType: g.First().RadioType,
                Channel: g.OrderByDescending(x => x.SignalPercent).First().Channel,
                Band: g.OrderByDescending(x => x.SignalPercent).First().Band,
                BssidCount: g.Count(),
                IsConnected: g.Any(x => x.IsConnected),
                IsSaved: g.Any(x => x.IsSaved)))
            .OrderByDescending(n => n.IsConnected)
            .ThenByDescending(n => n.SignalPercent)
            .ThenBy(n => n.Ssid, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<WifiProfileSummary> ParseProfiles(string output, string? activeSsid = null)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var result = new List<WifiProfileSummary>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawLine in SplitLines(output))
        {
            if (string.IsNullOrWhiteSpace(rawLine)) continue;
            var fields = SplitTerseLine(rawLine);
            // NAME:TYPE
            if (fields.Count < 2) continue;
            if (!fields[1].Equals("802-11-wireless", StringComparison.OrdinalIgnoreCase)) continue;

            var name = fields[0].Trim();
            if (name.Length > 0 && seen.Add(name))
            {
                result.Add(new WifiProfileSummary(
                    Ssid: name,
                    IsActive: activeSsid is not null && name.Equals(activeSsid, StringComparison.Ordinal)));
            }
        }

        return result;
    }

    public static WifiProfileDetails? ParseProfileDetails(string output, string fallbackSsid, bool includePassword)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        string? ssid = null;
        string? keyMgmt = null;
        string? psk = null;
        bool autoConnect = false;
        bool hidden = false;

        foreach (var rawLine in SplitLines(output))
        {
            var idx = rawLine.IndexOf(':');
            if (idx <= 0) continue;
            var key = rawLine[..idx].Trim();
            var value = rawLine[(idx + 1)..].Trim();

            if (key.Equals("802-11-wireless.ssid", StringComparison.OrdinalIgnoreCase))
            {
                ssid = value;
            }
            else if (key.Equals("802-11-wireless-security.key-mgmt", StringComparison.OrdinalIgnoreCase))
            {
                keyMgmt = value;
            }
            else if (key.Equals("802-11-wireless-security.psk", StringComparison.OrdinalIgnoreCase))
            {
                psk = string.IsNullOrEmpty(value) || value == "--" ? null : value;
            }
            else if (key.Equals("connection.autoconnect", StringComparison.OrdinalIgnoreCase))
            {
                autoConnect = value.Equals("yes", StringComparison.OrdinalIgnoreCase);
            }
            else if (key.Equals("802-11-wireless.hidden", StringComparison.OrdinalIgnoreCase))
            {
                hidden = value.Equals("yes", StringComparison.OrdinalIgnoreCase);
            }
        }

        var auth = (keyMgmt ?? "open").ToUpperInvariant() switch
        {
            "WPA-PSK" => "WPA2-Personal",
            "SAE" => "WPA3-Personal",
            "WPA-EAP" => "WPA2-Enterprise",
            "NONE" or "OPEN" => "Open",
            var other => other,
        };

        var hasPassword = !string.IsNullOrEmpty(psk) ||
            (!auth.Equals("Open", StringComparison.OrdinalIgnoreCase) && !auth.Equals("--", StringComparison.Ordinal));

        return new WifiProfileDetails(
            Ssid: string.IsNullOrEmpty(ssid) ? fallbackSsid : ssid,
            Authentication: auth,
            Cipher: auth.Equals("Open", StringComparison.OrdinalIgnoreCase) ? "None" : "CCMP",
            ConnectionMode: autoConnect ? "Connect automatically" : "Connect manually",
            Password: includePassword ? psk : null,
            IsHidden: hidden,
            HasPassword: hasPassword);
    }

    private static IEnumerable<string> SplitLines(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static int? ParseInt(string value) =>
        int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) ? num : null;

    private static double? ParseRateMbps(string value)
    {
        var token = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var num) ? num : null;
    }
}
