using System.Text;
using WiFiPass.Core.Models;

namespace WiFiPass.Core.Utilities;

/// <summary>
/// Builds standard Wi-Fi QR payloads (WIFI:T:WPA;S:...;P:...;H:false;;) with proper escaping.
/// </summary>
public static class WifiQrCode
{
    public static string BuildPayload(WifiProfileDetails profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return BuildPayload(profile.Ssid, profile.Authentication, profile.Password, profile.IsHidden);
    }

    public static string BuildPayload(string ssid, string authentication, string? password, bool hidden = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ssid);

        var authToken = NormalizeAuthToken(authentication, password);
        var sb = new StringBuilder();
        sb.Append("WIFI:T:").Append(authToken).Append(';');
        sb.Append("S:").Append(Escape(ssid)).Append(';');

        if (!authToken.Equals("nopass", StringComparison.Ordinal) && !string.IsNullOrEmpty(password))
        {
            sb.Append("P:").Append(Escape(password)).Append(';');
        }

        sb.Append("H:").Append(hidden ? "true" : "false").Append(";;");
        return sb.ToString();
    }

    public static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (ch is '\\' or ';' or ',' or ':' or '"')
            {
                sb.Append('\\');
            }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string NormalizeAuthToken(string authentication, string? password)
    {
        if (string.IsNullOrEmpty(password) &&
            (authentication.Contains("open", StringComparison.OrdinalIgnoreCase) ||
             authentication.Contains("nopass", StringComparison.OrdinalIgnoreCase) ||
             authentication.Contains("none", StringComparison.OrdinalIgnoreCase)))
        {
            return "nopass";
        }

        if (authentication.Contains("wep", StringComparison.OrdinalIgnoreCase))
        {
            return "WEP";
        }

        if (authentication.Contains("sae", StringComparison.OrdinalIgnoreCase) ||
            authentication.Contains("wpa3", StringComparison.OrdinalIgnoreCase))
        {
            return "SAE";
        }

        if (authentication.Contains("wpa", StringComparison.OrdinalIgnoreCase))
        {
            return "WPA";
        }

        return string.IsNullOrEmpty(password) ? "nopass" : "WPA";
    }
}
