param([string]$Out=(Join-Path $PSScriptRoot "dist\plugins"))
$ErrorActionPreference="Stop"
$fw=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
if(!(Test-Path -LiteralPath "$fw\csc.exe")){$fw=Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319"}
foreach($name in @("markdown-demo","summary-demo","progress-card","half-hour","weekly-svg")) {
    $folder=Join-Path $Out $name
    $src=Join-Path $PSScriptRoot $name
    $manifest=[xml](Get-Content -LiteralPath "$src\manifest.xml" -Raw -Encoding UTF8)
    if($manifest.plugin.api -ne "1" -or $manifest.plugin.id -cne $name){throw "Invalid API or id for $name"}
    $null=New-Item -ItemType Directory -Path $folder -Force
    if($name -eq "progress-card") {
        $references=@("/r:System.Runtime.Serialization.dll")
    } else {
        $references=@("/r:System.Web.Extensions.dll","$PSScriptRoot\Shared.cs")
    }
    & "$fw\csc.exe" /nologo /optimize+ /platform:anycpu /codepage:65001 /target:exe "/out:$folder\plugin.exe" @references "$PSScriptRoot\PluginInfo.cs" "$src\Main.cs"
    if($LASTEXITCODE){throw "Build failed for $name"}
    $exe=Get-Item -LiteralPath "$folder\plugin.exe"
    if($exe.VersionInfo.ProductVersion -ne $manifest.plugin.version -or $exe.VersionInfo.FileVersion -ne "$($manifest.plugin.version).0"){
        throw "Manifest and executable versions do not match for $name"
    }
    Copy-Item -LiteralPath "$src\manifest.xml" -Destination $folder -Force
    Write-Output "OK $folder"
}
