@echo off
echo NurAks Installer
echo ================
echo.

set INSTALL_DIR=C:\NurAks
set APP_NAME=NurAks

echo Creating installation directory...
if not exist "%INSTALL_DIR%" mkdir "%INSTALL_DIR%"

echo Copying files...
copy /Y "src\NurAks.Dashboard\bin\Release\net8.0-windows10.0.19041.0\*.*" "%INSTALL_DIR%"

echo Creating Start Menu shortcut...
set SHORTCUT_PATH=%APPDATA%\Microsoft\Windows\Start Menu\Programs\NurAks.lnk
echo Set oWS = WScript.CreateObject("WScript.Shell") > "%TEMP%\create_shortcut.vbs"
echo Set oLink = oWS.CreateShortcut("%SHORTCUT_PATH%") >> "%TEMP%\create_shortcut.vbs"
echo oLink.TargetPath = "%INSTALL_DIR%\NurAks.Dashboard.exe" >> "%TEMP%\create_shortcut.vbs"
echo oLink.WorkingDirectory = "%INSTALL_DIR%" >> "%TEMP%\create_shortcut.vbs"
echo oLink.Description = "NurAks Desktop Ambient Lighting" >> "%TEMP%\create_shortcut.vbs"
cscript //nologo "%TEMP%\create_shortcut.vbs"
del "%TEMP%\create_shortcut.vbs"

echo.
echo Installation complete!
echo.
echo You can now launch NurAks from:
echo - Start Menu
echo - System Tray (after first launch)
echo.
pause
