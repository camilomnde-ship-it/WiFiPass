using System.Text;
using System.Text.Json;
using WiFiPass.Core.Models;

namespace WiFiPass.Core.Utilities;

public static class WifiExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static IReadOnlyList<WifiExportEntry> BuildEntries(
        IEnumerable<WifiProfileDetails> profiles,
        bool includePasswords)
    {
        return profiles
            .Select(p => new WifiExportEntry(
                Ssid: p.Ssid,
                Authentication: p.Authentication,
                Cipher: p.Cipher,
                ConnectionMode: p.ConnectionMode,
                Password: includePasswords ? p.Password : (p.HasPassword ? "[REDACTED]" : null),
                QrPayload: includePasswords && p.HasPassword && !string.IsNullOrEmpty(p.Password)
                    ? WifiQrCode.BuildPayload(p)
                    : (p.HasPassword ? null : WifiQrCode.BuildPayload(p.Ssid, p.Authentication, null, p.IsHidden))))
            .ToList();
    }

    public static string ToJson(IEnumerable<WifiProfileDetails> profiles, bool includePasswords = false)
    {
        var entries = BuildEntries(profiles, includePasswords);
        return JsonSerializer.Serialize(entries, JsonOptions);
    }

    public static string ToCsv(IEnumerable<WifiProfileDetails> profiles, bool includePasswords = false)
    {
        var entries = BuildEntries(profiles, includePasswords);
        var sb = new StringBuilder();
        sb.AppendLine("ssid,authentication,cipher,connection_mode,password,qr_payload");

        foreach (var entry in entries)
        {
            sb.Append(EscapeCsv(entry.Ssid)).Append(',')
              .Append(EscapeCsv(entry.Authentication)).Append(',')
              .Append(EscapeCsv(entry.Cipher)).Append(',')
              .Append(EscapeCsv(entry.ConnectionMode)).Append(',')
              .Append(EscapeCsv(entry.Password)).Append(',')
              .Append(EscapeCsv(entry.QrPayload))
              .AppendLine();
        }

        return sb.ToString();
    }

    public static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Prevent spreadsheet formula injection when opened in Excel/LibreOffice.
        var neutralized = value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? $"'{value}"
            : value;

        if (neutralized.Contains(',') || neutralized.Contains('"') || neutralized.Contains('\n') || neutralized.Contains('\r'))
        {
            return $"\"{neutralized.Replace("\"", "\"\"")}\"";
        }

        return neutralized;
    }
}
