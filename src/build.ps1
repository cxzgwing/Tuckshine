param([string]$Out="bin",[switch]$Test,[switch]$Release)
$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$fw=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
if(!(Test-Path -LiteralPath "$fw\csc.exe")){$fw=Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319"}
if(!(Test-Path -LiteralPath "$fw\csc.exe")){throw "Install .NET Framework 4.8 with the C# compiler to build Tuckshine."}
$Out=(New-Item -ItemType Directory -Force -Path $Out).FullName
$refs=@("/nologo","/optimize+","/platform:anycpu","/codepage:65001","/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\PresentationFramework.dll","/r:System.Web.Extensions.dll","/r:System.Xaml.dll","/r:System.IO.Compression.dll","/r:System.Windows.Forms.dll")
$files=@(Get-ChildItem -Filter *.cs | Where-Object { $_.Name -ne "Verify.cs" } | ForEach-Object { $_.Name })
$icon=@("/win32icon:Tuckshine.ico","/resource:Tuckshine.ico,Tuckshine.ico")
& "$fw\csc.exe" @refs @icon "/target:winexe" "/win32manifest:app.manifest" "/out:$Out\Tuckshine.exe" @files
if($LASTEXITCODE){throw "Build failed"}
if($Test){
 & "$fw\csc.exe" @refs @icon "/r:$fw\WPF\UIAutomationTypes.dll" "/r:$fw\WPF\UIAutomationProvider.dll" "/main:Tuckshine.Verify" "/target:exe" "/out:$Out\Verify.exe" @files Verify.cs
 if($LASTEXITCODE){throw "Test build failed"}
 & "$Out\Verify.exe" "$Out\checks"
 if($LASTEXITCODE){throw "Verification failed"}
}
if($Release){
    $exe=Get-Item -LiteralPath "$Out\Tuckshine.exe"
    $version=$exe.VersionInfo.ProductVersion
    $manifest=[xml](Get-Content -LiteralPath "$PSScriptRoot\app.manifest" -Raw -Encoding UTF8)
    $assemblyVersion=[Reflection.AssemblyName]::GetAssemblyName($exe.FullName).Version.ToString()
    if($version -notmatch '^\d+\.\d+\.\d+$' -or $exe.VersionInfo.FileVersion -ne "$version.0" -or
       $assemblyVersion -ne "$version.0" -or $manifest.assembly.assemblyIdentity.version -ne "$version.0"){
        throw "Version mismatch in executable and manifest."
    }
    $dist=Join-Path (Split-Path -Parent $PSScriptRoot) 'dist'
    $null=New-Item -ItemType Directory -Force -Path $dist
    Copy-Item -LiteralPath "$PSScriptRoot\..\LICENSE" -Destination $dist -Force
    $name="Tuckshine-v$version.exe"
    $output=Join-Path $dist $name
    Copy-Item -LiteralPath $exe.FullName -Destination $output -Force
    $sha=[Security.Cryptography.SHA256]::Create()
    try {
        $bytes=$sha.ComputeHash([IO.File]::ReadAllBytes($output))
        $hash=[BitConverter]::ToString($bytes).Replace('-','').ToLowerInvariant()
    } finally { $sha.Dispose() }
    Set-Content -LiteralPath (Join-Path $dist 'SHA256.txt') -Value "$hash  $name" -Encoding ASCII
    Write-Host "Built $output"
}
