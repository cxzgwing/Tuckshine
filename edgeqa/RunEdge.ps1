param([string]$Source=(Join-Path $PSScriptRoot '..\src'))
$ErrorActionPreference='Stop'
$sourceDir=(Resolve-Path -LiteralPath $Source).Path
$build=Join-Path $PSScriptRoot 'bin'
$null=New-Item -ItemType Directory -Path $build -Force
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path -LiteralPath "$framework\csc.exe")) {
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$refs=@('/nologo','/optimize+','/platform:anycpu','/codepage:65001',
    "/r:$framework\WPF\WindowsBase.dll","/r:$framework\WPF\PresentationCore.dll",
    "/r:$framework\WPF\PresentationFramework.dll",'/r:System.Web.Extensions.dll','/r:System.Xaml.dll','/r:System.IO.Compression.dll',
    '/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$src=@(Get-ChildItem -LiteralPath $sourceDir -File -Filter '*.cs' |
    Where-Object { $_.Name -ne 'Verify.cs' } | ForEach-Object { $_.FullName })
$parameters=@("/win32manifest:$sourceDir\app.manifest","/win32icon:$sourceDir\Tuckshine.ico","/resource:$sourceDir\Tuckshine.ico,Tuckshine.ico",'/main:Tuckshine.NativeEdgeQA','/target:exe',"/out:$build\NativeEdgeQA.exe")
& "$framework\csc.exe" @refs @parameters @src "$PSScriptRoot\NativeEdgeQA.cs"
if($LASTEXITCODE){throw 'Native edge QA compilation failed'}
& "$build\NativeEdgeQA.exe"
if($LASTEXITCODE){throw 'Native edge QA checks failed'}
