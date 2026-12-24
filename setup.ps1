$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$dst = "proto\sc\game\telemetry\v1"
New-Item -ItemType Directory -Force $dst | Out-Null
foreach ($n in "api.proto", "types.proto") {
    $f = Get-ChildItem C:\temp\starcitizen-sdk -Recurse -Filter $n |
         Where-Object FullName -like "*telemetry*" | Select-Object -First 1
    if (-not $f) { throw "$n introuvable dans le SDK" }
    Copy-Item $f.FullName $dst -Force
}
$r = "https://raw.githubusercontent.com/ValveSoftware/openvr/master"
Invoke-WebRequest "$r/headers/openvr_api.cs" -OutFile openvr_api.cs
Invoke-WebRequest "$r/bin/win64/openvr_api.dll" -OutFile openvr_api.dll
dotnet run -c Release
