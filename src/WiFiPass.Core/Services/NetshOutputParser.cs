using System.Globalization;
using System.Text.RegularExpressions;
using WiFiPass.Core.Models;

namespace WiFiPass.Core.Services;

/// <summary>
/// Parses English and Spanish outputs from Windows 'netsh wlan' commands.
/// </summary>
public static partial class NetshOutputParser
{
    private static readonly string[] ProfilePrefixes =
    [
        "All User Profile",
        "Perfil de todos los usuarios",
        "Current User Profile",
        "Perfil de usuario actual",
    ];

    public static IReadOnlyList<string> ParseProfiles(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var profiles = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var rawLine in SplitLines(output))
        {
            var line = rawLine.Trim();
            foreach (var prefix in ProfilePrefixes)
            {
                if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var colonIndex = line.IndexOf(':');
                if (colonIndex < 0 || colonIndex == line.Length - 1)
                {
                    continue;
                }

                var ssid = line[(colonIndex + 1)..].Trim();
                if (!string.IsNullOrEmpty(ssid) && seen.Add(ssid))
                {
                    profiles.Add(ssid);
                }
                break;
            }
        }

        return profiles;
    }

    public static WifiInterfaceStatus ParseInterfaceStatus(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return new WifiInterfaceStatus(
                Backend: "netsh",
                InterfaceName: "Wi-Fi",
                Description: "No interface output",
                RadioEnabled: false,
                Connected: false,
                State: "unavailable",
                Ssid: null,
                Bssid: null,
                SignalPercent: null,
                RadioType: null,
                Channel: null,
                Band: null,
                Authentication: null,
                Cipher: null,
                ReceiveRateMbps: null,
                TransmitRateMbps: null,
                ProfileName: null);
        }

        string? name = null;
        string? description = null;
        string? state = null;
        string? ssid = null;
        string? bssid = null;
        int? signal = null;
        string? radioType = null;
        int? channel = null;
        string? band = null;
        string? auth = null;
        string? cipher = null;
        double? rxRate = null;
        double? txRate = null;
        string? profile = null;
        bool radioOffDetected = false;

        foreach (var rawLine in SplitLines(output))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.Contains("turned off", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("apagado", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("software off", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("hardware off", StringComparison.OrdinalIgnoreCase))
            {
                radioOffDetected = true;
            }

            if (!TrySplitKeyValue(line, out var key, out var value))
            {
                continue;
            }

            if (Matches(key, "Name", "Nombre"))
            {
                name ??= value;
            }
            else if (Matches(key, "Description", "Descripción", "Descripcion"))
            {
                description ??= value;
            }
            else if (Matches(key, "State", "Estado"))
            {
                state ??= value;
            }
            else if (Matches(key, "SSID"))
            {
                ssid ??= value;
            }
            else if (Matches(key, "BSSID", "AP BSSID"))
            {
                bssid ??= value;
            }
            else if (Matches(key, "Signal", "Señal", "Senal"))
            {
                signal ??= ParsePercent(value);
            }
            else if (Matches(key, "Radio type", "Tipo de radio"))
            {
                radioType ??= value;
            }
            else if (Matches(key, "Channel", "Canal"))
            {
                channel ??= ParseInt(value);
            }
            else if (Matches(key, "Band", "Banda"))
            {
                band ??= value;
            }
            else if (Matches(key, "Authentication", "Autenticación", "Autenticacion"))
            {
                auth ??= value;
            }
            else if (Matches(key, "Cipher", "Cifrado"))
            {
                cipher ??= value;
            }
            else if (Matches(key, "Receive rate (Mbps)", "Velocidad de recepción (Mbps)", "Velocidad de recepcion (Mbps)"))
            {
                rxRate ??= ParseDouble(value);
            }
            else if (Matches(key, "Transmit rate (Mbps)", "Velocidad de transmisión (Mbps)", "Velocidad de transmision (Mbps)"))
            {
                txRate ??= ParseDouble(value);
            }
            else if (Matches(key, "Profile", "Perfil"))
            {
                profile ??= value;
            }
        }

        var normalizedState = (state ?? "disconnected").Trim();
        var connected =
            normalizedState.Equals("connected", StringComparison.OrdinalIgnoreCase) ||
            normalizedState.Equals("conectado", StringComparison.OrdinalIgnoreCase);

        if (band is null && channel is int ch)
        {
            band = InferBandFromChannel(ch);
        }

        var radioEnabled = !radioOffDetected &&
            !normalizedState.Contains("unavailable", StringComparison.OrdinalIgnoreCase) &&
            !normalizedState.Contains("no disponible", StringComparison.OrdinalIgnoreCase);

        return new WifiInterfaceStatus(
            Backend: "netsh",
            InterfaceName: name ?? "Wi-Fi",
            Description: description ?? "Wireless Network Interface",
            RadioEnabled: radioEnabled || connected,
            Connected: connected,
            State: connected ? "connected" : normalizedState.ToLowerInvariant(),
            Ssid: connected ? ssid : null,
            Bssid: connected ? bssid : null,
            SignalPercent: connected ? signal : null,
            RadioType: connected ? radioType : null,
            Channel: connected ? channel : null,
            Band: connected ? band : null,
            Authentication: connected ? auth : null,
            Cipher: connected ? cipher : null,
            ReceiveRateMbps: connected ? rxRate : null,
            TransmitRateMbps: connected ? txRate : null,
            ProfileName: connected ? profile : null);
    }

    public static WifiProfileDetails? ParseProfileDetails(string output, string fallbackSsid, bool includePassword)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        if (output.Contains("is not found on the system", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("no se encuentra en el sistema", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string? ssid = null;
        string? auth = null;
        string? cipher = null;
        string? mode = null;
        string? keyContent = null;
        bool isHidden = false;
        bool securityKeyPresent = false;

        foreach (var rawLine in SplitLines(output))
        {
            var line = rawLine.Trim();
            if (!TrySplitKeyValue(line, out var key, out var value))
            {
                continue;
            }

            if (Matches(key, "SSID name", "Nombre de SSID"))
            {
                ssid = value.Trim().Trim('"');
            }
            else if (Matches(key, "Connection mode", "Modo de conexión", "Modo de conexion"))
            {
                mode ??= value;
            }
            else if (Matches(key, "Network broadcast", "Difusión de red", "Difusion de red"))
            {
                if (value.Contains("not broadcast", StringComparison.OrdinalIgnoreCase) ||
                    value.Contains("no se difunde", StringComparison.OrdinalIgnoreCase) ||
                    value.Contains("no se difunda", StringComparison.OrdinalIgnoreCase) ||
                    value.Contains("only if", StringComparison.OrdinalIgnoreCase) ||
                    value.Contains("solo si", StringComparison.OrdinalIgnoreCase))
                {
                    isHidden = true;
                }
            }
            else if (Matches(key, "Authentication", "Autenticación", "Autenticacion"))
            {
                auth ??= value;
            }
            else if (Matches(key, "Cipher", "Cifrado"))
            {
                cipher ??= value;
            }
            else if (Matches(key, "Security key", "Clave de seguridad"))
            {
                securityKeyPresent =
                    value.Equals("Present", StringComparison.OrdinalIgnoreCase) ||
                    value.Equals("Presente", StringComparison.OrdinalIgnoreCase);
            }
            else if (Matches(key, "Key Content", "Contenido de la clave"))
            {
                keyContent = value;
            }
        }

        var hasPassword = !string.IsNullOrEmpty(keyContent) || securityKeyPresent;

        return new WifiProfileDetails(
            Ssid: string.IsNullOrEmpty(ssid) ? fallbackSsid : ssid,
            Authentication: auth ?? "Unknown",
            Cipher: cipher ?? "None",
            ConnectionMode: mode ?? "Manual",
            Password: includePassword ? keyContent : null,
            IsHidden: isHidden,
            HasPassword: hasPassword);
    }

    public static IReadOnlyList<WifiNetwork> ParseNetworks(
        string output,
        string? connectedSsid = null,
        IReadOnlySet<string>? savedProfiles = null)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var networks = new List<WifiNetwork>();
        string? currentSsid = null;
        string? currentAuth = null;
        string? currentEncryption = null;
        int bestSignal = 0;
        string? radioType = null;
        int? channel = null;
        string? band = null;
        int bssidCount = 0;

        void FlushCurrent()
        {
            if (currentSsid is null)
            {
                return;
            }

            if (currentSsid.Length > 0)
            {
                networks.Add(new WifiNetwork(
                    Ssid: currentSsid,
                    Security: currentAuth ?? "Open",
                    Encryption: currentEncryption ?? "None",
                    SignalPercent: Math.Clamp(bestSignal, 0, 100),
                    RadioType: radioType,
                    Channel: channel,
                    Band: band ?? (channel is int ch ? InferBandFromChannel(ch) : null),
                    BssidCount: Math.Max(1, bssidCount),
                    IsConnected: connectedSsid is not null &&
                                 currentSsid.Equals(connectedSsid, StringComparison.Ordinal),
                    IsSaved: savedProfiles is not null && savedProfiles.Contains(currentSsid)));
            }

            currentSsid = null;
            currentAuth = null;
            currentEncryption = null;
            bestSignal = 0;
            radioType = null;
            channel = null;
            band = null;
            bssidCount = 0;
        }

        foreach (var rawLine in SplitLines(output))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var ssidMatch = SsidHeaderRegex().Match(line);
            if (ssidMatch.Success)
            {
                FlushCurrent();
                currentSsid = ssidMatch.Groups["ssid"].Value.Trim();
                continue;
            }

            if (currentSsid is null)
            {
                continue;
            }

            if (!TrySplitKeyValue(line, out var key, out var value))
            {
                continue;
            }

            if (BssidHeaderRegex().IsMatch(key))
            {
                bssidCount++;
            }
            else if (Matches(key, "Authentication", "Autenticación", "Autenticacion"))
            {
                currentAuth ??= value;
            }
            else if (Matches(key, "Encryption", "Cifrado"))
            {
                currentEncryption ??= value;
            }
            else if (Matches(key, "Signal", "Señal", "Senal"))
            {
                var sig = ParsePercent(value);
                if (sig.HasValue && sig.Value > bestSignal)
                {
                    bestSignal = sig.Value;
                }
            }
            else if (Matches(key, "Radio type", "Tipo de radio"))
            {
                radioType ??= value;
            }
            else if (Matches(key, "Channel", "Canal"))
            {
                channel ??= ParseInt(value);
            }
            else if (Matches(key, "Band", "Banda"))
            {
                band ??= value;
            }
        }

        FlushCurrent();

        return networks
            .GroupBy(n => n.Ssid, StringComparer.Ordinal)
            .Select(g => g.OrderByDescending(n => n.IsConnected).ThenByDescending(n => n.SignalPercent).First())
            .OrderByDescending(n => n.IsConnected)
            .ThenByDescending(n => n.SignalPercent)
            .ThenBy(n => n.Ssid, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? InferBandFromChannel(int channel) => channel switch
    {
        >= 1 and <= 14 => "2.4 GHz",
        >= 32 and <= 177 => "5 GHz",
        >= 1 and <= 233 when channel > 177 => "6 GHz",
        _ => null,
    };

    private static IEnumerable<string> SplitLines(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static bool TrySplitKeyValue(string line, out string key, out string value)
    {
        var idx = line.IndexOf(':');
        if (idx <= 0)
        {
            key = string.Empty;
            value = string.Empty;
            return false;
        }

        key = line[..idx].Trim();
        value = line[(idx + 1)..].Trim();
        return true;
    }

    private static bool Matches(string key, params string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (key.Equals(candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static int? ParsePercent(string value)
    {
        var cleaned = value.Replace("%", string.Empty).Trim();
        return int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pct)
            ? Math.Clamp(pct, 0, 100)
            : null;
    }

    private static int? ParseInt(string value) =>
        int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)
            ? num
            : null;

    private static double? ParseDouble(string value)
    {
        var normalized = value.Trim().Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var num)
            ? num
            : null;
    }

    [GeneratedRegex(@"^SSID\s+\d+\s*:\s*(?<ssid>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex SsidHeaderRegex();

    [GeneratedRegex(@"^BSSID\s+\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex BssidHeaderRegex();
}
