@echo off
chcp 65001 >nul
setlocal
net session >nul 2>&1
if errorlevel 1 (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

set "AppName=Mizanur Tech Software Installer"
set "AssetName=Mizanur.Tech.Software.Installer.exe"
set "DownloadUrl=https://github.com/mizanurt1/mizan-software/releases/download/installer/%AssetName%"
set "InstallDir=C:\Program Files (x86)\Mizanur Tech\Software Installer"

echo Downloading latest %AppName%...
if not exist "%InstallDir%" mkdir "%InstallDir%"
powershell -NoProfile -Command "$ProgressPreference='SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol='Tls12'; try { Invoke-WebRequest -UseBasicParsing -Uri '%DownloadUrl%' -OutFile '%InstallDir%\%AppName%.exe.part' -ErrorAction Stop } catch { exit 1 }"
if errorlevel 1 (
    echo [ERROR] ডাউনলোড ব্যর্থ হয়েছে। ইন্টারনেট সংযোগ দেখুন।
    if exist "%InstallDir%\%AppName%.exe.part" del "%InstallDir%\%AppName%.exe.part"
    if exist "%InstallDir%\%AppName%.exe" goto :unblock
    pause
    exit /b
)
move /Y "%InstallDir%\%AppName%.exe.part" "%InstallDir%\%AppName%.exe" >nul

:unblock
powershell -NoProfile -Command "Get-ChildItem -LiteralPath '%InstallDir%' -Recurse | Unblock-File" >nul 2>&1

powershell -NoProfile -Command "(Get-MpPreference).ExclusionPath" | findstr /I /C:"%InstallDir%" >nul
if not errorlevel 1 goto :launch
echo.
echo ইন্সটলারের ফোল্ডার Windows Defender স্ক্যান থেকে বাদ দেওয়া যাবে:
echo %InstallDir%
choice /C YN /M "বাদ দেবেন"
if errorlevel 2 goto :launch
powershell -NoProfile -Command "Add-MpPreference -ExclusionPath '%InstallDir%'"

:launch
if exist "%InstallDir%\%AppName%.exe" (
    start "" "%InstallDir%\%AppName%.exe"
    exit /b
)
echo [ERROR] "%AppName%.exe" পাওয়া যায়নি।
pause
