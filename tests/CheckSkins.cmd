@echo off
setlocal
pushd "%~dp0"
set "fw=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fw%\csc.exe" set "fw=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%fw%\csc.exe" /nologo /optimize+ /codepage:65001 /r:System.Xaml.dll /r:"%fw%\WPF\PresentationCore.dll" /r:"%fw%\WPF\WindowsBase.dll" /r:"%fw%\WPF\PresentationFramework.dll" ..\src\Skin.cs ..\src\SkinFile.cs ..\src\SceneData.cs ..\src\Studio.cs ..\src\Backdrops.cs SkinCheck.cs
if errorlevel 1 exit /b 1
SkinCheck.exe
set "rc=%errorlevel%"
popd
exit /b %rc%
