$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path -LiteralPath "$fw\csc.exe")){$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
$null=New-Item -ItemType Directory -Force -Path 'bin'
& "$fw\csc.exe" /nologo /codepage:65001 /optimize+ /out:bin\Test.exe ..\src\Data.cs ..\src\Catalog.cs ..\src\Writer.cs ..\src\Changes.cs ..\src\JournalXml.cs Test.cs
if($LASTEXITCODE){throw 'Journal tests failed to build'}
& '.\bin\Test.exe'
if($LASTEXITCODE){throw 'Journal tests failed'}
