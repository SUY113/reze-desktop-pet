@echo off
chcp 65001 >nul
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
echo Dang bien dich RezePet.exe...
"%FW%\csc.exe" /nologo /optimize /debug- /codepage:65001 /target:winexe ^
  /out:"%~dp0RezePet.exe" ^
  /win32icon:"%~dp0model\reze_icon.ico" ^
  /r:"%FW%\WPF\PresentationCore.dll" ^
  /r:"%FW%\WPF\PresentationFramework.dll" ^
  /r:"%FW%\WPF\WindowsBase.dll" ^
  /r:"%FW%\System.Xaml.dll" ^
  /r:"%FW%\System.Windows.Forms.dll" ^
  /r:"%FW%\System.Drawing.dll" ^
  /r:"%FW%\System.Web.Extensions.dll" ^
  "%~dp0src\PetConfig.cs" ^
  "%~dp0src\SettingsWindow.cs" ^
  "%~dp0src\PetWindow.cs"

if %ERRORLEVEL% EQU 0 (
    echo Bien dich thanh cong: %~dp0RezePet.exe
) else (
    echo Bien dich that bai!
)
