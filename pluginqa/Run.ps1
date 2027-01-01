param(
    [string]$Src=(Join-Path $PSScriptRoot '..\src'),
    [string]$SDK=(Join-Path $PSScriptRoot '..\plugin-sdk'),
    [string]$Out=(Join-Path $PSScriptRoot 'checks'),
    [switch]$Live,
    [switch]$Bench,
    [switch]$BuildOnly,
    [switch]$SkipBuild
)
$ErrorActionPreference="Stop"
$Out=[IO.Path]::GetFullPath($Out)
$exe=Join-Path $Out 'PluginChecks.exe'
if(!$SkipBuild) {
    $null=New-Item -ItemType Directory -Path $Out -Force
    $fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if(!(Test-Path -LiteralPath "$fw\csc.exe")){$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
    & "$SDK\Build.ps1" -Out "$Out\plugins"
    $refs=@("/nologo","/optimize+","/platform:anycpu","/codepage:65001","/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\PresentationFramework.dll","/r:System.Xaml.dll","/r:System.IO.Compression.dll","/r:System.Windows.Forms.dll","/r:System.Web.Extensions.dll")
    $files=@(Get-ChildItem -LiteralPath $Src -Filter *.cs | Where-Object { $_.Name -ne "Verify.cs" } | ForEach-Object { $_.FullName })
    $tests=@(Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.cs | ForEach-Object { $_.FullName })
    & "$fw\csc.exe" @refs "/resource:$Src\Tuckshine.ico,Tuckshine.ico" "/win32manifest:$Src\app.manifest" "/main:Tuckshine.PluginChecks" "/target:exe" "/out:$exe" @files @tests
    if($LASTEXITCODE){throw "Plugin tests failed to build"}
}
if($BuildOnly){return}
$mode=if($Bench){'bench'}elseif($Live){'live'}else{'check'}
& $exe $Out $mode
if($LASTEXITCODE){throw "Plugin tests failed"}
