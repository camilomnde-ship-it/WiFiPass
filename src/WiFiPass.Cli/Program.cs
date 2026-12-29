using System.Text.Json;
using WiFiPass.Core.Models;
using WiFiPass.Core.Services;
using WiFiPass.Core.Utilities;

namespace WiFiPass.Cli;

public static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static async Task<int> Main(string[] args)
    {
        var parsed = ParseGlobalOptions(args);
        if (parsed.Error is not null)
        {
            Console.Error.WriteLine(parsed.Error);
            return 2;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp(parsed.IsSpanish);
            return 0;
        }

        var service = WifiControlFactory.Create(forceDemo: parsed.ForceDemo);

        if (parsed.RemainingArgs.Count == 0)
        {
            return await RunInteractiveAsync(service, parsed.IsSpanish);
        }

        return await RunCommandAsync(service, parsed.RemainingArgs, parsed.JsonOutput, parsed.IsSpanish);
    }

    private static async Task<int> RunCommandAsync(
        IWifiControlService service,
        List<string> args,
        bool jsonOutput,
        bool es)
    {
        var cmd = args[0].ToLowerInvariant();
        var rest = args.Skip(1).ToList();

        switch (cmd)
        {
            case "status":
            {
                var status = await service.GetStatusAsync();
                if (jsonOutput)
                {
                    Console.WriteLine(JsonSerializer.Serialize(status, JsonOptions));
                    return 0;
                }
                PrintStatus(status, es);
                return 0;
            }
            case "scan":
            {
                var networks = await service.ScanNetworksAsync();
                if (jsonOutput)
                {
                    Console.WriteLine(JsonSerializer.Serialize(networks, JsonOptions));
                    return 0;
                }
                PrintNetworks(networks, service.IsDemo, es);
                return 0;
            }
            case "profiles":
            case "list":
            {
                var profiles = await service.GetProfilesAsync();
                if (jsonOutput)
                {
                    Console.WriteLine(JsonSerializer.Serialize(profiles, JsonOptions));
                    return 0;
                }
                PrintProfiles(profiles, service.IsDemo, es);
                return 0;
            }
            case "show":
            {
                var reveal = RemoveFlag(rest, "--reveal");
                var qr = RemoveFlag(rest, "--qr");
                if (rest.Count == 0)
                {
                    Console.Error.WriteLine(es ? "Uso: wifipass show <SSID> [--reveal] [--qr]" : "Usage: wifipass show <SSID> [--reveal] [--qr]");
                    return 2;
                }

                var ssid = rest[0];
                var details = await service.GetProfileDetailsAsync(ssid, reveal || qr);
                if (details is null)
                {
                    Console.Error.WriteLine(es ? $"Perfil '{ssid}' no encontrado." : $"Profile '{ssid}' not found.");
                    return 1;
                }

                var qrPayload = qr ? WifiQrCode.BuildPayload(details) : null;
                if (jsonOutput)
                {
                    var obj = new
                    {
                        details.Ssid,
                        details.Authentication,
                        details.Cipher,
                        details.ConnectionMode,
                        details.IsHidden,
                        details.HasPassword,
                        Password = reveal ? details.Password : (details.HasPassword ? "[REDACTED]" : null),
                        QrPayload = qrPayload,
                    };
                    Console.WriteLine(JsonSerializer.Serialize(obj, JsonOptions));
                    return 0;
                }

                PrintProfileDetails(details, reveal, qrPayload, es);
                return 0;
            }
            case "connect":
            {
                var password = RemoveOptionValue(rest, "--password") ?? RemoveOptionValue(rest, "-p");
                if (rest.Count == 0)
                {
                    Console.Error.WriteLine(es ? "Uso: wifipass connect <SSID> [--password <clave>]" : "Usage: wifipass connect <SSID> [--password <password>]");
                    return 2;
                }

                var result = await service.ConnectAsync(rest[0], password);
                OutputResult(result, jsonOutput);
                return result.Success ? 0 : 1;
            }
            case "disconnect":
            {
                var result = await service.DisconnectAsync();
                OutputResult(result, jsonOutput);
                return result.Success ? 0 : 1;
            }
            case "radio":
            {
                if (rest.Count == 0 || rest[0].ToLowerInvariant() is not ("on" or "off"))
                {
                    Console.Error.WriteLine(es ? "Uso: wifipass radio <on|off>" : "Usage: wifipass radio <on|off>");
                    return 2;
                }

                var enabled = rest[0].Equals("on", StringComparison.OrdinalIgnoreCase);
                var result = await service.SetRadioEnabledAsync(enabled);
                OutputResult(result, jsonOutput);
                return result.Success ? 0 : 1;
            }
            case "forget":
            case "delete":
            {
                if (rest.Count == 0)
                {
                    Console.Error.WriteLine(es ? "Uso: wifipass forget <SSID>" : "Usage: wifipass forget <SSID>");
                    return 2;
                }

                var result = await service.DeleteProfileAsync(rest[0]);
                OutputResult(result, jsonOutput);
                return result.Success ? 0 : 1;
            }
            case "export":
            {
                var includePasswords = RemoveFlag(rest, "--include-passwords");
                var format = (RemoveOptionValue(rest, "--format") ?? "json").ToLowerInvariant();
                if (rest.Count == 0)
                {
                    Console.Error.WriteLine(es
                        ? "Uso: wifipass export <archivo> [--format json|csv] [--include-passwords]"
                        : "Usage: wifipass export <file> [--format json|csv] [--include-passwords]");
                    return 2;
                }

                if (format is not ("json" or "csv"))
                {
                    Console.Error.WriteLine(es ? "Formato no valido. Usa json o csv." : "Invalid format. Use json or csv.");
                    return 2;
                }

                var outputPath = rest[0];
                var profiles = await service.GetProfilesAsync();
                var detailsList = new List<WifiProfileDetails>();
                foreach (var p in profiles)
                {
                    var d = await service.GetProfileDetailsAsync(p.Ssid, includePasswords);
                    if (d is not null)
                    {
                        detailsList.Add(d);
                    }
                }

                var content = format == "csv"
                    ? WifiExporter.ToCsv(detailsList, includePasswords)
                    : WifiExporter.ToJson(detailsList, includePasswords);

                var parentDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
                if (!string.IsNullOrEmpty(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                await File.WriteAllTextAsync(outputPath, content);
                Console.WriteLine(es
                    ? $"Exportados {detailsList.Count} perfiles a '{outputPath}' ({format}, claves {(includePasswords ? "incluidas" : "ocultas")})."
                    : $"Exported {detailsList.Count} profiles to '{outputPath}' ({format}, passwords {(includePasswords ? "included" : "redacted")}).");
                return 0;
            }
            default:
                Console.Error.WriteLine(es ? $"Comando desconocido: {cmd}" : $"Unknown command: {cmd}");
                PrintHelp(es);
                return 2;
        }
    }

    private static async Task<int> RunInteractiveAsync(IWifiControlService service, bool es)
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("============================================");
            Console.WriteLine(es
                ? $"  WiFiPass - Control WiFi [{service.BackendName}]"
                : $"  WiFiPass - WiFi Control [{service.BackendName}]");
            if (service.IsDemo)
            {
                Console.WriteLine(es
                    ? "  (Modo demo activo - sin adaptador real)"
                    : "  (Demo mode active - no real adapter)");
            }
            Console.WriteLine("============================================");
            Console.WriteLine(es ? "  [1] Estado de la interfaz WiFi" : "  [1] WiFi interface status");
            Console.WriteLine(es ? "  [2] Escanear redes cercanas" : "  [2] Scan nearby networks");
            Console.WriteLine(es ? "  [3] Listar perfiles guardados" : "  [3] List saved profiles");
            Console.WriteLine(es ? "  [4] Mostrar contrasena y QR de perfil" : "  [4] Show profile password & QR");
            Console.WriteLine(es ? "  [5] Conectar a una red" : "  [5] Connect to a network");
            Console.WriteLine(es ? "  [6] Desconectar" : "  [6] Disconnect");
            Console.WriteLine(es ? "  [7] Encender/Apagar radio WiFi" : "  [7] Toggle WiFi radio on/off");
            Console.WriteLine(es ? "  [8] Eliminar perfil guardado" : "  [8] Forget saved profile");
            Console.WriteLine(es ? "  [0] Salir" : "  [0] Exit");
            Console.Write(es ? "\nOpcion: " : "\nOption: ");

            var choice = Console.ReadLine()?.Trim();
            switch (choice)
            {
                case "1":
                    PrintStatus(await service.GetStatusAsync(), es);
                    break;
                case "2":
                    PrintNetworks(await service.ScanNetworksAsync(), service.IsDemo, es);
                    break;
                case "3":
                    PrintProfiles(await service.GetProfilesAsync(), service.IsDemo, es);
                    break;
                case "4":
                {
                    Console.Write(es ? "SSID: " : "SSID: ");
                    var ssid = Console.ReadLine()?.Trim();
                    if (string.IsNullOrEmpty(ssid)) break;
                    var details = await service.GetProfileDetailsAsync(ssid, includePassword: true);
                    if (details is null)
                    {
                        Console.WriteLine(es ? "Perfil no encontrado." : "Profile not found.");
                        break;
                    }
                    PrintProfileDetails(details, reveal: true, WifiQrCode.BuildPayload(details), es);
                    break;
                }
                case "5":
                {
                    Console.Write(es ? "SSID: " : "SSID: ");
                    var ssid = Console.ReadLine()?.Trim();
                    if (string.IsNullOrEmpty(ssid)) break;
                    Console.Write(es ? "Contrasena (vacia si es guardada/abierta): " : "Password (blank if saved/open): ");
                    var pwd = ReadSecretOrBlank();
                    var res = await service.ConnectAsync(ssid, string.IsNullOrEmpty(pwd) ? null : pwd);
                    Console.WriteLine(res.Message);
                    break;
                }
                case "6":
                    Console.WriteLine((await service.DisconnectAsync()).Message);
                    break;
                case "7":
                {
                    var status = await service.GetStatusAsync();
                    var target = !status.RadioEnabled;
                    Console.WriteLine((await service.SetRadioEnabledAsync(target)).Message);
                    break;
                }
                case "8":
                {
                    Console.Write(es ? "SSID a eliminar: " : "SSID to forget: ");
                    var ssid = Console.ReadLine()?.Trim();
                    if (string.IsNullOrEmpty(ssid)) break;
                    Console.Write(es ? $"Confirmar eliminacion de '{ssid}'? (s/N): " : $"Confirm deleting '{ssid}'? (y/N): ");
                    var confirm = Console.ReadLine()?.Trim();
                    if (confirm is "s" or "S" or "y" or "Y")
                    {
                        Console.WriteLine((await service.DeleteProfileAsync(ssid)).Message);
                    }
                    else
                    {
                        Console.WriteLine(es ? "Cancelado." : "Cancelled.");
                    }
                    break;
                }
                case "0":
                case null:
                    return 0;
                default:
                    Console.WriteLine(es ? "Opcion no valida." : "Invalid option.");
                    break;
            }
        }
    }

    private static string ReadSecretOrBlank()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var chars = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return new string(chars.ToArray());
            }
            if (key.Key == ConsoleKey.Backspace && chars.Count > 0)
            {
                chars.RemoveAt(chars.Count - 1);
                continue;
            }
            if (!char.IsControl(key.KeyChar))
            {
                chars.Add(key.KeyChar);
            }
        }
    }

    private static void PrintStatus(WifiInterfaceStatus s, bool es)
    {
        Console.WriteLine(es ? "\n--- Estado WiFi ---" : "\n--- WiFi Status ---");
        Console.WriteLine($"{(es ? "Backend" : "Backend"),-18}: {s.Backend}{(s.IsDemo ? " (demo)" : "")}");
        Console.WriteLine($"{(es ? "Interfaz" : "Interface"),-18}: {s.InterfaceName}");
        Console.WriteLine($"{(es ? "Radio" : "Radio"),-18}: {(s.RadioEnabled ? (es ? "Encendido" : "Enabled") : (es ? "Apagado" : "Disabled"))}");
        Console.WriteLine($"{(es ? "Estado" : "State"),-18}: {s.State}");
        if (s.Connected)
        {
            Console.WriteLine($"{("SSID"),-18}: {s.Ssid}");
            Console.WriteLine($"{("BSSID"),-18}: {s.Bssid ?? "-"}");
            Console.WriteLine($"{(es ? "Senal" : "Signal"),-18}: {s.SignalPercent}%");
            Console.WriteLine($"{(es ? "Banda / Canal" : "Band / Channel"),-18}: {s.Band ?? "-"} / {s.Channel?.ToString() ?? "-"}");
            Console.WriteLine($"{(es ? "Seguridad" : "Security"),-18}: {s.Authentication ?? "-"}");
            Console.WriteLine($"{(es ? "Velocidad Rx/Tx" : "Rate Rx/Tx"),-18}: {s.ReceiveRateMbps?.ToString("0.#") ?? "-"} / {s.TransmitRateMbps?.ToString("0.#") ?? "-"} Mbps");
        }
    }

    private static void PrintNetworks(IReadOnlyList<WifiNetwork> networks, bool isDemo, bool es)
    {
        Console.WriteLine(es
            ? $"\n--- Redes disponibles ({networks.Count}){(isDemo ? " [demo]" : "")} ---"
            : $"\n--- Nearby Networks ({networks.Count}){(isDemo ? " [demo]" : "")} ---");

        if (networks.Count == 0)
        {
            Console.WriteLine(es ? "No se encontraron redes." : "No networks found.");
            return;
        }

        Console.WriteLine($"{"SSID",-26} {"SIG",5} {"BAND",-8} {"CH",4} {"SECURITY",-16} {"STATE"}");
        Console.WriteLine(new string('-', 76));
        foreach (var n in networks)
        {
            var flags = new List<string>();
            if (n.IsConnected) flags.Add(es ? "CONECTADA" : "CONNECTED");
            if (n.IsSaved) flags.Add(es ? "GUARDADA" : "SAVED");
            var ssid = n.Ssid.Length > 25 ? n.Ssid[..22] + "..." : n.Ssid;
            Console.WriteLine($"{ssid,-26} {n.SignalPercent,4}% {n.Band ?? "-",-8} {n.Channel?.ToString() ?? "-",4} {n.Security,-16} {string.Join(", ", flags)}");
        }
    }

    private static void PrintProfiles(IReadOnlyList<WifiProfileSummary> profiles, bool isDemo, bool es)
    {
        Console.WriteLine(es
            ? $"\n--- Perfiles guardados ({profiles.Count}){(isDemo ? " [demo]" : "")} ---"
            : $"\n--- Saved Profiles ({profiles.Count}){(isDemo ? " [demo]" : "")} ---");

        if (profiles.Count == 0)
        {
            Console.WriteLine(es ? "No hay perfiles guardados." : "No saved profiles.");
            return;
        }

        foreach (var p in profiles)
        {
            var marker = p.IsActive ? "*" : " ";
            var hint = p.SecurityHint is not null ? $" ({p.SecurityHint})" : string.Empty;
            Console.WriteLine($" [{marker}] {p.Ssid}{hint}");
        }
    }

    private static void PrintProfileDetails(WifiProfileDetails d, bool reveal, string? qrPayload, bool es)
    {
        Console.WriteLine(es ? "\n--- Detalles del perfil ---" : "\n--- Profile Details ---");
        Console.WriteLine($"{"SSID",-18}: {d.Ssid}");
        Console.WriteLine($"{(es ? "Autenticacion" : "Authentication"),-18}: {d.Authentication}");
        Console.WriteLine($"{(es ? "Cifrado" : "Cipher"),-18}: {d.Cipher}");
        Console.WriteLine($"{(es ? "Modo" : "Mode"),-18}: {d.ConnectionMode}");
        Console.WriteLine($"{(es ? "Oculta" : "Hidden"),-18}: {(d.IsHidden ? (es ? "Si" : "Yes") : "No")}");
        var pwdText = !d.HasPassword
            ? (es ? "(Sin contrasena)" : "(Open / no password)")
            : (reveal ? (d.Password ?? "(Unavailable)") : "[REDACTED] (use --reveal)");
        Console.WriteLine($"{(es ? "Contrasena" : "Password"),-18}: {pwdText}");
        if (!string.IsNullOrEmpty(qrPayload))
        {
            Console.WriteLine($"{"QR Payload",-18}: {qrPayload}");
        }
    }

    private static void OutputResult(WifiOperationResult result, bool jsonOutput)
    {
        if (jsonOutput)
        {
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
            return;
        }

        var stream = result.Success ? Console.Out : Console.Error;
        stream.WriteLine(result.Message);
        if (!string.IsNullOrWhiteSpace(result.Details))
        {
            stream.WriteLine(result.Details);
        }
    }

    private static ParsedOptions ParseGlobalOptions(string[] args)
    {
        var remaining = new List<string>(args);
        var forceDemo = RemoveFlag(remaining, "--demo");
        var jsonOutput = RemoveFlag(remaining, "--json");
        var showHelp = RemoveFlag(remaining, "--help") || RemoveFlag(remaining, "-h");
        var lang = RemoveOptionValue(remaining, "--lang");

        bool isSpanish;
        if (lang is not null)
        {
            if (lang.Equals("es", StringComparison.OrdinalIgnoreCase)) isSpanish = true;
            else if (lang.Equals("en", StringComparison.OrdinalIgnoreCase)) isSpanish = false;
            else return new ParsedOptions([], false, false, false, false, $"Invalid --lang value '{lang}'. Use 'en' or 'es'.");
        }
        else
        {
            isSpanish = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
                .Equals("es", StringComparison.OrdinalIgnoreCase);
        }

        return new ParsedOptions(remaining, forceDemo, jsonOutput, showHelp, isSpanish, null);
    }

    private static bool RemoveFlag(List<string> args, string flag)
    {
        var idx = args.FindIndex(a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return false;
        args.RemoveAt(idx);
        return true;
    }

    private static string? RemoveOptionValue(List<string> args, string option)
    {
        var idx = args.FindIndex(a => a.Equals(option, StringComparison.OrdinalIgnoreCase));
        if (idx < 0 || idx + 1 >= args.Count) return null;
        var val = args[idx + 1];
        args.RemoveRange(idx, 2);
        return val;
    }

    private static void PrintHelp(bool es)
    {
        Console.WriteLine(es
            ? """
              WiFiPass - Control de WiFi y perfiles guardados

              Uso:
                wifipass [opciones globales] [comando] [argumentos]

              Opciones globales:
                --demo              Usar datos simulados (sin adaptador real)
                --json              Salida en formato JSON
                --lang <en|es>      Idioma de la interfaz
                -h, --help          Mostrar esta ayuda

              Comandos:
                (sin comando)                                    Menu interactivo
                status                                           Estado del adaptador WiFi
                scan                                             Escanear redes cercanas
                profiles                                         Listar perfiles guardados
                show <SSID> [--reveal] [--qr]                    Ver perfil, clave y QR
                connect <SSID> [--password <clave>]              Conectar a una red
                disconnect                                       Desconectar de la red actual
                radio <on|off>                                   Encender o apagar el radio WiFi
                forget <SSID>                                    Eliminar perfil guardado
                export <archivo> [--format json|csv] [--include-passwords]
              """
            : """
              WiFiPass - WiFi Control & Saved Profiles Manager

              Usage:
                wifipass [global options] [command] [args]

              Global options:
                --demo              Use simulated data (no real adapter required)
                --json              Output JSON
                --lang <en|es>      Interface language
                -h, --help          Show this help

              Commands:
                (no command)                                     Interactive menu
                status                                           WiFi adapter status
                scan                                             Scan nearby networks
                profiles                                         List saved profiles
                show <SSID> [--reveal] [--qr]                    Show profile, password & QR
                connect <SSID> [--password <pwd>]                Connect to a network
                disconnect                                       Disconnect current network
                radio <on|off>                                   Enable or disable WiFi radio
                forget <SSID>                                    Remove saved profile
                export <file> [--format json|csv] [--include-passwords]
              """);
    }

    private sealed record ParsedOptions(
        List<string> RemainingArgs,
        bool ForceDemo,
        bool JsonOutput,
        bool ShowHelp,
        bool IsSpanish,
        string? Error);
}
