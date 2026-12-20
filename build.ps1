$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $csc)){throw 'Microsoft .NET Framework 4.x x64 compiler not found.'}
New-Item -ItemType Directory -Path dist -Force | Out-Null
& $csc /nologo /target:winexe /platform:x64 /optimize+ /out:dist\SideDock.exe /win32icon:assets\SideDock.ico /resource:assets\SideDock.ico,SideDock.ico /reference:System.Windows.Forms.dll /reference:System.Drawing.dll src\SideDock.cs
if($LASTEXITCODE -ne 0){throw 'Compile failed'}
