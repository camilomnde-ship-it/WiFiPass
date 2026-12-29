using WiFiPass.Core.Services;
using Xunit;

namespace WiFiPass.Tests;

public sealed class NetshOutputParserTests
{
    [Fact]
    public void ParseProfiles_SupportsEnglishAndSpanishAndDeduplicates()
    {
        var output = """
            Profiles on interface Wi-Fi:

            Group policy profiles (read only)
            ---------------------------------
                <None>

            User profiles
            -------------
                All User Profile     : Home WiFi 5G
                Perfil de todos los usuarios : Oficina:Piso 3
                All User Profile     : Home WiFi 5G
                Current User Profile : TravelNet
            """;

        var profiles = NetshOutputParser.ParseProfiles(output);

        Assert.Equal(["Home WiFi 5G", "Oficina:Piso 3", "TravelNet"], profiles);
    }

    [Fact]
    public void ParseInterfaceStatus_ParsesEnglishConnectedOutput()
    {
        var output = """
            There is 1 interface on the system:

                Name                   : Wi-Fi
                Description            : Intel(R) Wi-Fi 6E AX211
                State                  : connected
                SSID                   : StudioFiber-5G
                BSSID                  : a4:2b:8c:10:44:21
                Radio type             : 802.11ax
                Authentication         : WPA3-Personal
                Cipher                 : GCMP
                Channel                : 36
                Receive rate (Mbps)    : 1201
                Transmit rate (Mbps)   : 866.7
                Signal                 : 88%
                Profile                : StudioFiber-5G
            """;

        var status = NetshOutputParser.ParseInterfaceStatus(output);

        Assert.True(status.RadioEnabled);
        Assert.True(status.Connected);
        Assert.Equal("connected", status.State);
        Assert.Equal("Wi-Fi", status.InterfaceName);
        Assert.Equal("StudioFiber-5G", status.Ssid);
        Assert.Equal("a4:2b:8c:10:44:21", status.Bssid);
        Assert.Equal(88, status.SignalPercent);
        Assert.Equal(36, status.Channel);
        Assert.Equal("5 GHz", status.Band);
        Assert.Equal(1201, status.ReceiveRateMbps);
        Assert.Equal(866.7, status.TransmitRateMbps);
    }

    [Fact]
    public void ParseInterfaceStatus_ParsesSpanishConnectedOutput()
    {
        var output = """
                Nombre                 : Wi-Fi
                Descripción            : Adaptador inalámbrico
                Estado                 : conectado
                SSID                   : Casa:Fibra 5G
                BSSID                  : 11:22:33:44:55:66
                Tipo de radio          : 802.11ac
                Autenticación          : WPA2-Personal
                Cifrado                : CCMP
                Canal                  : 149
                Velocidad de recepción (Mbps) : 866,7
                Velocidad de transmisión (Mbps) : 650
                Señal                  : 76%
                Perfil                 : Casa:Fibra 5G
            """;

        var status = NetshOutputParser.ParseInterfaceStatus(output);

        Assert.True(status.Connected);
        Assert.Equal("Casa:Fibra 5G", status.Ssid);
        Assert.Equal(76, status.SignalPercent);
        Assert.Equal(149, status.Channel);
        Assert.Equal("5 GHz", status.Band);
        Assert.Equal(866.7, status.ReceiveRateMbps);
    }

    [Fact]
    public void ParseProfileDetails_HandlesSpanishPasswordWithColonsAndRedaction()
    {
        var output = """
            Perfil Casa:Fibra 5G en la interfaz Wi-Fi:
            ===========================================
            Configuración de conectividad
            -----------------------------
                Nombre de SSID         : "Casa:Fibra 5G"
                Difusión de red        : Conectar solo si esta red no se difunde
                Modo de conexión       : Conectar automáticamente

            Configuración de seguridad
            --------------------------
                Autenticación          : WPA2-Personal
                Cifrado                : CCMP
                Clave de seguridad     : Presente
                Contenido de la clave  : my:super;secret!
            """;

        var revealed = NetshOutputParser.ParseProfileDetails(output, "fallback", includePassword: true);
        Assert.NotNull(revealed);
        Assert.Equal("Casa:Fibra 5G", revealed!.Ssid);
        Assert.True(revealed.IsHidden);
        Assert.True(revealed.HasPassword);
        Assert.Equal("my:super;secret!", revealed.Password);

        var redacted = NetshOutputParser.ParseProfileDetails(output, "fallback", includePassword: false);
        Assert.NotNull(redacted);
        Assert.True(redacted!.HasPassword);
        Assert.Null(redacted.Password);
    }

    [Fact]
    public void ParseProfileDetails_ReturnsNullWhenNotFound()
    {
        var output = "Profile \"Missing\" is not found on the system.";
        Assert.Null(NetshOutputParser.ParseProfileDetails(output, "Missing", true));
    }

    [Fact]
    public void ParseNetworks_GroupsBssidsAndMarksConnectedAndSaved()
    {
        var output = """
            SSID 1 : CafeGuest
                Network type            : Infrastructure
                Authentication          : Open
                Encryption              : None
                BSSID 1                 : aa:bb:cc:dd:ee:01
                     Signal             : 50%
                     Radio type         : 802.11n
                     Channel            : 6
                BSSID 2                 : aa:bb:cc:dd:ee:02
                     Signal             : 72%
                     Radio type         : 802.11ac
                     Channel            : 36

            SSID 2 : HomeWiFi
                Network type            : Infrastructure
                Authentication          : WPA2-Personal
                Encryption              : CCMP
                BSSID 1                 : 11:22:33:44:55:66
                     Signal             : 61%
                     Radio type         : 802.11ax
                     Channel            : 149
            """;

        var saved = new HashSet<string>(["HomeWiFi"]);
        var networks = NetshOutputParser.ParseNetworks(output, connectedSsid: "HomeWiFi", savedProfiles: saved);

        Assert.Equal(2, networks.Count);
        Assert.Equal("HomeWiFi", networks[0].Ssid);
        Assert.True(networks[0].IsConnected);
        Assert.True(networks[0].IsSaved);

        Assert.Equal("CafeGuest", networks[1].Ssid);
        Assert.Equal(72, networks[1].SignalPercent);
        Assert.Equal(2, networks[1].BssidCount);
        Assert.False(networks[1].IsSaved);
    }
}
