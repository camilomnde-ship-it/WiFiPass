using System.Runtime.InteropServices;

namespace WiFiPass.Core.Services;

public static class WifiControlFactory
{
    public static IWifiControlService Create(bool forceDemo = false, ICommandRunner? runner = null)
    {
        if (forceDemo)
        {
            return new MockWifiControlService();
        }

        var commandRunner = runner ?? new SystemCommandRunner();

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new NetshWifiService(commandRunner);
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            if (IsExecutableAvailable("nmcli"))
            {
                return new NmcliWifiService(commandRunner);
            }
        }

        // Fall back to demo mode when no supported OS Wi-Fi utility is available.
        return new MockWifiControlService();
    }

    public static bool IsExecutableAvailable(string name)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
        {
            return false;
        }

        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var fullPath = Path.Combine(dir, name);
            if (File.Exists(fullPath))
            {
                return true;
            }
        }

        return false;
    }
}
