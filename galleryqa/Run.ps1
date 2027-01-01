param([int]$First=1,[int]$Last=31,[switch]$Prints,
    [string]$Src=(Join-Path $PSScriptRoot '..\src'),
    [string]$Out=(Join-Path $PSScriptRoot 'cards'))
$ErrorActionPreference='Stop'
$null=New-Item -ItemType Directory -Path $Out -Force
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path -LiteralPath "$fw\csc.exe")){$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
$refs=@("/nologo","/optimize+","/platform:anycpu","/codepage:65001","/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\PresentationFramework.dll","/r:System.Xaml.dll")
& "$fw\csc.exe" @refs "/target:exe" "/out:$Out\Proofs.exe" "$Src\SceneData.cs" "$Src\Studio.cs" "$Src\Backdrops.cs" "$Src\Skin.cs" "$PSScriptRoot\Proofs.cs"
if($LASTEXITCODE){throw "Gallery build failed"}
& "$Out\Proofs.exe" $Out $First $Last $Prints.IsPresent
if($LASTEXITCODE){throw "Gallery failed"}
