param(
    [string]$Source=(Join-Path $PSScriptRoot '..\src'),
    [string]$Tables
)
$ErrorActionPreference='Stop'
$sourceDir=(Resolve-Path -LiteralPath $Source).Path
$build=Join-Path $PSScriptRoot 'bin'
$null=New-Item -ItemType Directory -Path $build -Force
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path -LiteralPath "$framework\csc.exe")) {
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$refs=@('/nologo','/optimize+','/platform:anycpu','/codepage:65001')
$src=@("$sourceDir\Almanac.cs","$sourceDir\CalendarTable.cs")
$parameters=@('/main:Tuckshine.CalendarTests','/target:exe',"/out:$build\CalendarTests.exe")
& "$framework\csc.exe" @refs @parameters @src "$PSScriptRoot\CalendarTests.cs"
if($LASTEXITCODE){throw 'Calendar checks failed to build'}
$options=@()
if($Tables) { $options=@((Resolve-Path -LiteralPath $Tables).Path) }
& "$build\CalendarTests.exe" @options
if($LASTEXITCODE){throw 'Calendar checks failed'}
