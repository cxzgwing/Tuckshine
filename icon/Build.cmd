@echo off
setlocal
set "fw=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fw%\csc.exe" set "fw=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%fw%\csc.exe" /nologo /optimize+ /r:System.Xaml.dll /r:System.Xml.Linq.dll /r:"%fw%\WPF\PresentationCore.dll" /r:"%fw%\WPF\WindowsBase.dll" /out:"%~dp0IconPack.exe" "%~dp0IconPack.cs"
exit /b %errorlevel%
