using WiFiPass.Core.Services;
using Xunit;

namespace WiFiPass.Tests;

public sealed class NmcliOutputParserTests
{
    [Fact]
    public void SplitTerseLine_HandlesEscapedColonsAndBackslashes()
    {
        var fields = NmcliOutputParser.SplitTerseLine(@"*:Lab\:Mesh\\2:aa\:bb\:cc:82:36:WPA2");
        Assert.Equal(["*", @"Lab:Mesh\2", "aa:bb:cc", "82", "36", "WPA2"], fields);
    }

    [Fact]
    public void ParseStatus_ParsesConnectedWifiInterface()
    {
        var status = NmcliOutputParser.ParseStatus(
            radioOutput: "enabled\n",
            deviceOutput: "eth0:ethernet:unavailable:\nwlan0:wifi:connected:StudioFiber-5G\n",
            activeWifiOutput: @"*:StudioFiber-5G:A4\:2B\:8C\:10\:44\:21:91:36:866 Mbit/s:WPA3" + "\n");

        Assert.True(status.RadioEnabled);
        Assert.True(status.Connected);
        Assert.Equal("wlan0", status.InterfaceName);
        Assert.Equal("StudioFiber-5G", status.Ssid);
        Assert.Equal("A4:2B:8C:10:44:21", status.Bssid);
        Assert.Equal(91, status.SignalPercent);
        Assert.Equal(36, status.Channel);
        Assert.Equal("5 GHz", status.Band);
        Assert.Equal(866, status.ReceiveRateMbps);
    }

    [Fact]
    public void ParseNetworks_DeduplicatesBySsidAndCountsBssids()
    {
        var output = string.Join('\n',
        [
            @" :Cafe\:Free::55:6:aa\:bb",
            @"*:StudioFiber-5G:WPA3:88:36:cc\:dd",
            @" :Cafe\:Free::70:11:ee\:ff",
        ]);

        var saved = new HashSet<string>(["StudioFiber-5G"]);
        var networks = NmcliOutputParser.ParseNetworks(output, saved);

        Assert.Equal(2, networks.Count);
        Assert.Equal("StudioFiber-5G", networks[0].Ssid);
        Assert.True(networks[0].IsConnected);
        Assert.Equal("Cafe:Free", networks[1].Ssid);
        Assert.Equal(70, networks[1].SignalPercent);
        Assert.Equal(2, networks[1].BssidCount);
    }

    [Fact]
    public void ParseProfiles_FiltersToWifiConnectionsOnly()
    {
        var output = """
            Wired connection 1:802-3-ethernet
            StudioFiber-5G:802-11-wireless
            docker0:bridge
            Lab\:Mesh:802-11-wireless
            """;

        var profiles = NmcliOutputParser.ParseProfiles(output, activeSsid: "StudioFiber-5G");

        Assert.Equal(2, profiles.Count);
        Assert.Equal("StudioFiber-5G", profiles[0].Ssid);
        Assert.True(profiles[0].IsActive);
        Assert.Equal("Lab:Mesh", profiles[1].Ssid);
        Assert.False(profiles[1].IsActive);
    }

    [Fact]
    public void ParseProfileDetails_ParsesPskAndRedaction()
    {
        var output = """
            802-11-wireless.ssid:Lab:Mesh
            802-11-wireless.hidden:yes
            connection.autoconnect:yes
            802-11-wireless-security.key-mgmt:wpa-psk
            802-11-wireless-security.psk:secret:123
            """;

        var shown = NmcliOutputParser.ParseProfileDetails(output, "fallback", includePassword: true);
        Assert.NotNull(shown);
        Assert.Equal("Lab:Mesh", shown!.Ssid);
        Assert.True(shown.IsHidden);
        Assert.Equal("WPA2-Personal", shown.Authentication);
        Assert.Equal("secret:123", shown.Password);

        var hidden = NmcliOutputParser.ParseProfileDetails(output, "fallback", includePassword: false);
        Assert.NotNull(hidden);
        Assert.Null(hidden!.Password);
        Assert.True(hidden.HasPassword);
    }
}
