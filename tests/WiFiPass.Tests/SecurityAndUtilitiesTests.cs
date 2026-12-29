using WiFiPass.Core.Models;
using WiFiPass.Core.Services;
using WiFiPass.Core.Utilities;
using Xunit;

namespace WiFiPass.Tests;

public sealed class SecurityAndUtilitiesTests
{
    private sealed class RecordingRunner : ICommandRunner
    {
        public List<(string FileName, string[] Args)> Calls { get; } = [];
        public Func<string, IReadOnlyList<string>, CommandResult>? Handler { get; set; }

        public Task<CommandResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            CancellationToken cancellationToken = default)
        {
            Calls.Add((fileName, arguments.ToArray()));
            var result = Handler?.Invoke(fileName, arguments) ?? new CommandResult(0, string.Empty, string.Empty);
            return Task.FromResult(result);
        }
    }

    [Fact]
    public async Task NetshWifiService_PassesAdversarialSsidAsSingleArgumentWithoutShell()
    {
        var runner = new RecordingRunner();
        var service = new NetshWifiService(runner);
        const string trickySsid = "My \"WiFi\" & whoami | calc; rm -rf /";

        await service.GetProfileDetailsAsync(trickySsid, includePassword: true);

        var call = Assert.Single(runner.Calls);
        Assert.Equal("netsh", call.FileName);
        Assert.Equal(["wlan", "show", "profile", $"name={trickySsid}", "key=clear"], call.Args);
    }

    [Fact]
    public async Task NmcliWifiService_PassesAdversarialSsidAsSingleArgument()
    {
        var runner = new RecordingRunner();
        var service = new NmcliWifiService(runner);
        const string trickySsid = "Corp; $(id) & echo hi";

        await service.ConnectAsync(trickySsid, "p@ss;word&1");

        var call = Assert.Single(runner.Calls);
        Assert.Equal("nmcli", call.FileName);
        Assert.Equal(["device", "wifi", "connect", trickySsid, "password", "p@ss;word&1"], call.Args);
    }

    [Fact]
    public void BuildWpa2ProfileXml_EscapesXmlSpecialCharacters()
    {
        var xml = NetshWifiService.BuildWpa2ProfileXml("A&B <Home> \"5G\"", "p<a&s>s\"'");
        Assert.Contains("A&amp;B &lt;Home&gt; &quot;5G&quot;", xml);
        Assert.Contains("p&lt;a&amp;s&gt;s&quot;&apos;", xml);
    }

    [Fact]
    public void WifiQrCode_EscapesSpecialCharactersAndHandlesAuthTypes()
    {
        Assert.Equal(
            @"WIFI:T:WPA;S:Lab\:Mesh\;1;P:p\\a\,s\:s;H:true;;",
            WifiQrCode.BuildPayload("Lab:Mesh;1", "WPA2-Personal", @"p\a,s:s", hidden: true));

        Assert.Equal(
            "WIFI:T:SAE;S:Fast5G;P:secret;H:false;;",
            WifiQrCode.BuildPayload("Fast5G", "WPA3-Personal", "secret"));

        Assert.Equal(
            "WIFI:T:nopass;S:Cafe Guest;H:false;;",
            WifiQrCode.BuildPayload("Cafe Guest", "Open", null));
    }

    [Fact]
    public void WifiExporter_RedactsPasswordsByDefaultAndNeutralizesCsvFormulas()
    {
        var profiles = new[]
        {
            new WifiProfileDetails("=HYPERLINK(\"http://bad\")", "WPA2-Personal", "CCMP", "auto", "super-secret", false, true),
            new WifiProfileDetails("OpenCafe", "Open", "None", "manual", null, false, false),
        };

        var jsonRedacted = WifiExporter.ToJson(profiles, includePasswords: false);
        Assert.DoesNotContain("super-secret", jsonRedacted);
        Assert.Contains("[REDACTED]", jsonRedacted);

        var jsonFull = WifiExporter.ToJson(profiles, includePasswords: true);
        Assert.Contains("super-secret", jsonFull);

        var csvRedacted = WifiExporter.ToCsv(profiles, includePasswords: false);
        Assert.DoesNotContain("super-secret", csvRedacted);
        Assert.Contains("'=HYPERLINK(\"\"http://bad\"\")", csvRedacted);
    }

    [Fact]
    public async Task MockWifiControlService_StateTransitionsWorkEndToEnd()
    {
        var wifi = new MockWifiControlService();

        var initial = await wifi.GetStatusAsync();
        Assert.True(initial.IsDemo);
        Assert.True(initial.RadioEnabled);
        Assert.True(initial.Connected);

        // Turn radio off -> disconnects and scan returns empty
        var offRes = await wifi.SetRadioEnabledAsync(false);
        Assert.True(offRes.Success);
        Assert.False((await wifi.GetStatusAsync()).Connected);
        Assert.Empty(await wifi.ScanNetworksAsync());
        Assert.False((await wifi.ConnectAsync("CafeCentral Guest")).Success);

        // Turn radio back on
        Assert.True((await wifi.SetRadioEnabledAsync(true)).Success);
        Assert.NotEmpty(await wifi.ScanNetworksAsync());

        // Connecting to unsaved secured network requires password
        Assert.False((await wifi.ConnectAsync("NeighborNet_24")).Success);
        Assert.True((await wifi.ConnectAsync("NeighborNet_24", "new-demo-key")).Success);
        Assert.Equal("NeighborNet_24", (await wifi.GetStatusAsync()).Ssid);

        // Forget active profile disconnects
        Assert.True((await wifi.DeleteProfileAsync("NeighborNet_24")).Success);
        Assert.False((await wifi.GetStatusAsync()).Connected);
    }
}
