using WiFiPass.Core.Models;

namespace WiFiPass.Core.Services;

public interface IWifiControlService
{
    string BackendName { get; }
    bool IsDemo { get; }

    Task<WifiInterfaceStatus> GetStatusAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WifiNetwork>> ScanNetworksAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WifiProfileSummary>> GetProfilesAsync(CancellationToken cancellationToken = default);
    Task<WifiProfileDetails?> GetProfileDetailsAsync(string ssid, bool includePassword, CancellationToken cancellationToken = default);
    Task<WifiOperationResult> ConnectAsync(string ssid, string? password = null, CancellationToken cancellationToken = default);
    Task<WifiOperationResult> DisconnectAsync(CancellationToken cancellationToken = default);
    Task<WifiOperationResult> SetRadioEnabledAsync(bool enabled, CancellationToken cancellationToken = default);
    Task<WifiOperationResult> DeleteProfileAsync(string ssid, CancellationToken cancellationToken = default);
}
