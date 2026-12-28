@echo off
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /utf8output /codepage:65001 /nowarn:4014 /target:winexe /platform:x64 /optimize /win32icon:icon.ico /out:..\ControlDeck.exe /resource:Settings.xaml,Settings.xaml /resource:Setup.xaml,Setup.xaml /lib:"%FW%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:Microsoft.CSharp.dll Main.cs Helper.cs Notes.cs Settings.cs Backup.cs Uninstall.cs Qr.cs
