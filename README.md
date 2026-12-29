# WiFiPass — WiFi Control

Herramienta multiplataforma (Windows y Linux) para **controlar el adaptador Wi-Fi, escanear redes cercanas, gestionar perfiles guardados y consultar/exportar contraseñas almacenadas** en tu propio dispositivo.

> Cross-platform Wi-Fi control and saved-profile manager for devices you own or administer.

![Original WiFiPass](https://user-images.githubusercontent.com/92258683/171995016-0b550a2d-d133-4bdd-a6dd-a44b1530edfb.png)

## ¿Qué incluye? / What's included

| Componente | Descripción | Plataforma |
| --- | --- | --- |
| **`WiFiPass.Core`** | Librería .NET 8 con soporte seguro para `netsh wlan` (Windows, inglés y español), `nmcli` (Linux) y modo demo. Sin interpolación de shell (`ProcessStartInfo.ArgumentList`), payloads QR `WIFI:...` y exportación JSON/CSV con ocultamiento de contraseñas por defecto. | Windows / Linux |
| **`WiFiPass.Cli`** | Herramienta de línea de comandos (`wifipass`) con menú interactivo y subcomandos scriptables en inglés o español (`--lang en\|es`). | Windows / Linux |
| **`WiFiPass.Web`** | Panel de control web local (vinculado solo a `127.0.0.1:5080`) con estado en tiempo real, encendido/apagado de radio, escaneo, perfiles guardados, revelar/copiar clave, URI QR estándar, exportación JSON/CSV y selector EN/ES. | Windows / Linux |
| **`WiPass.bat`** | Script clásico de Windows mejorado con menú interactivo de control Wi-Fi y protección frente a espacios o caracteres especiales en el SSID. | Windows |
| **`WiFiPass/`** | Proyecto heredado WinForms (VB.NET) con resolución corregida de `WiPass.bat` (carpeta de la app o Escritorio), cierre limpio (`Application.Exit()`) y errata corregida. | Windows |
| **`WiFiPass.Tests`** | Suite de pruebas unitarias xUnit (parsers `netsh` EN/ES y `nmcli`, seguridad de argumentos, escape XML/QR, exportación CSV/JSON y transiciones de estado). | Windows / Linux |

## Requisitos / Requirements

- **.NET 8 SDK** (o superior) para compilar y ejecutar `WiFiControl.sln`.
- En **Windows**: `netsh` integrado del sistema (activar/desactivar el adaptador puede requerir permisos de administrador).
- En **Linux**: NetworkManager (`nmcli`).
- Si no hay adaptador Wi-Fi disponible (o se usa `--demo`), la app entra automáticamente en **modo demo** con datos simulados.

## Compilar y probar / Build & Test

```bash
dotnet build WiFiControl.sln
dotnet test WiFiControl.sln
```

## Uso del CLI (`WiFiPass.Cli`)

```bash
# Menú interactivo (detecta idioma o usa --lang es / --lang en)
dotnet run --project src/WiFiPass.Cli -- --lang es

# Probar sin adaptador Wi-Fi usando datos simulados (--demo)
dotnet run --project src/WiFiPass.Cli -- --demo status
dotnet run --project src/WiFiPass.Cli -- --demo scan
dotnet run --project src/WiFiPass.Cli -- --demo profiles
dotnet run --project src/WiFiPass.Cli -- --demo show "Lab:Mesh_Office" --reveal --qr

# Control real
dotnet run --project src/WiFiPass.Cli -- connect "MiRedWiFi" --password "mi-clave"
dotnet run --project src/WiFiPass.Cli -- disconnect
dotnet run --project src/WiFiPass.Cli -- radio off
dotnet run --project src/WiFiPass.Cli -- radio on
dotnet run --project src/WiFiPass.Cli -- forget "MiRedWiFi"

# Exportar perfiles (las contraseñas se ocultan por defecto)
dotnet run --project src/WiFiPass.Cli -- --demo export perfiles.json --format json
dotnet run --project src/WiFiPass.Cli -- --demo export perfiles.csv --format csv --include-passwords
```

## Uso del Panel Web (`WiFiPass.Web`)

```bash
# Modo real (Windows / Linux)
dotnet run --project src/WiFiPass.Web

# Modo demo (sin adaptador Wi-Fi)
dotnet run --project src/WiFiPass.Web -- --demo
```

Luego abre `http://127.0.0.1:5080` en tu navegador.

### Controles de seguridad del panel web

- Escucha exclusivamente en `127.0.0.1` (loopback) por defecto.
- Cabeceras `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` y `Cache-Control: no-store` en `/api/*`.
- Bloqueo de peticiones `POST`/`PUT`/`DELETE` con origen cruzado (`Origin` distinto al host local).
- Renderizado seguro sin `innerHTML` para evitar XSS desde SSIDs maliciosos.
- Contraseñas ocultas por defecto tanto en la interfaz como en las exportaciones.
- Neutralización de inyección de fórmulas en CSV (`=`, `+`, `-`, `@`).

## Uso clásico en Windows (`WiPass.bat` y `WiFiPass.exe`)

1. Coloca `WiPass.bat` en la misma carpeta que `WiFiPass.exe` (o en tu Escritorio).
2. Ejecuta `WiPass.bat` directamente o pulsa `START` en `WiFiPass.exe`.
3. Usa el menú para consultar el estado, escanear redes, listar perfiles, ver la contraseña de un SSID (soporta espacios), conectar, desconectar o eliminar perfiles guardados.

## Aviso legal / Disclaimer

Usa esta herramienta **únicamente en equipos y redes que te pertenezcan o que estés autorizado a administrar**.

## Licencia / License

Consulta [LICENSE.md](LICENSE.md) (GPL-3.0).
