@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul 2>&1
title WiFiPass - WiFi Control

:menu
cls
echo ============================================
echo          WiFiPass - Control de WiFi
echo ============================================
echo  [1] Ver estado de la interfaz WiFi
echo  [2] Escanear redes WiFi disponibles
echo  [3] Listar perfiles WiFi guardados
echo  [4] Mostrar contrasena de un perfil (SSID)
echo  [5] Conectar a un perfil guardado
echo  [6] Desconectar de la red actual
echo  [7] Eliminar (olvidar) un perfil guardado
echo  [0] Salir
echo ============================================
set "choice="
set /p "choice=Selecciona una opcion: "

setlocal EnableDelayedExpansion
if "!choice!"=="1" endlocal & goto status
if "!choice!"=="2" endlocal & goto scan
if "!choice!"=="3" endlocal & goto profiles
if "!choice!"=="4" endlocal & goto showkey
if "!choice!"=="5" endlocal & goto connect
if "!choice!"=="6" endlocal & goto disconnect
if "!choice!"=="7" endlocal & goto forget
if "!choice!"=="0" endlocal & goto end
endlocal

echo Opcion no valida.
pause
goto menu

:status
echo.
netsh wlan show interfaces
echo.
pause
goto menu

:scan
echo.
netsh wlan show networks mode=bssid
echo.
pause
goto menu

:profiles
echo.
netsh wlan show profiles
echo.
pause
goto menu

:showkey
echo.
netsh wlan show profiles
echo.
set "profname="
set /p "profname=Introduce el nombre exacto del SSID: "
if not defined profname (
    echo No se introdujo ningun SSID.
    pause
    goto menu
)
setlocal EnableDelayedExpansion
set "safe_ssid=!profname:"=!"
netsh wlan show profile name="!safe_ssid!" key=clear
endlocal
echo.
pause
goto menu

:connect
echo.
netsh wlan show profiles
echo.
set "profname="
set /p "profname=Introduce el SSID del perfil a conectar: "
if not defined profname (
    echo No se introdujo ningun SSID.
    pause
    goto menu
)
setlocal EnableDelayedExpansion
set "safe_ssid=!profname:"=!"
netsh wlan connect name="!safe_ssid!"
endlocal
echo.
pause
goto menu

:disconnect
echo.
netsh wlan disconnect
echo.
pause
goto menu

:forget
echo.
netsh wlan show profiles
echo.
set "profname="
set /p "profname=Introduce el SSID del perfil a eliminar: "
if not defined profname (
    echo No se introdujo ningun SSID.
    pause
    goto menu
)
set "confirm="
set /p "confirm=Seguro que deseas eliminar este perfil? (S/N): "
setlocal EnableDelayedExpansion
if /i not "!confirm!"=="S" (
    endlocal
    echo Operacion cancelada.
    pause
    goto menu
)
set "safe_ssid=!profname:"=!"
netsh wlan delete profile name="!safe_ssid!"
endlocal
echo.
pause
goto menu

:end
endlocal
exit /b 0


