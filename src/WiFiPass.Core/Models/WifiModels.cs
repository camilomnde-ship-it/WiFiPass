namespace WiFiPass.Core.Models;

public sealed record CommandResult(
    int ExitCode,
    string StandardOutput,
    string StandardError)
{
    public bool Success => ExitCode == 0;
}

public sealed record WifiInterfaceStatus(
    string Backend,
    string InterfaceName,
    string Description,
    bool RadioEnabled,
    bool Connected,
    string State,
    string? Ssid,
    string? Bssid,
    int? SignalPercent,
    string? RadioType,
    int? Channel,
    string? Band,
    string? Authentication,
    string? Cipher,
    double? ReceiveRateMbps,
    double? TransmitRateMbps,
    string? ProfileName,
    bool IsDemo = false);

public sealed record WifiNetwork(
    string Ssid,
    string Security,
    string Encryption,
    int SignalPercent,
    string? RadioType,
    int? Channel,
    string? Band,
    int BssidCount,
    bool IsConnected,
    bool IsSaved);

public sealed record WifiProfileSummary(
    string Ssid,
    bool IsActive,
    string? SecurityHint = null);

public sealed record WifiProfileDetails(
    string Ssid,
    string Authentication,
    string Cipher,
    string ConnectionMode,
    string? Password,
    bool IsHidden,
    bool HasPassword);

public sealed record WifiOperationResult(
    bool Success,
    string Message,
    string? Details = null)
{
    public static WifiOperationResult Ok(string message, string? details = null) =>
        new(true, message, details);

    public static WifiOperationResult Fail(string message, string? details = null) =>
        new(false, message, details);
}

public sealed record WifiExportEntry(
    string Ssid,
    string Authentication,
    string Cipher,
    string ConnectionMode,
    string? Password,
    string? QrPayload);
