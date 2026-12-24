param([string]$Sdk = "C:\temp\starcitizen-sdk")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# 1. Star Citizen telemetry .proto files (not redistributed in this repository)
$dst = "proto\sc\game\telemetry\v1"
New-Item -ItemType Directory -Force $dst | Out-Null
foreach ($n in "api.proto", "types.proto") {
    $f = Get-ChildItem $Sdk -Recurse -Filter $n -ErrorAction SilentlyContinue |
         Where-Object FullName -like "*telemetry*" | Select-Object -First 1
    if (-not $f) { throw "$n not found under '$Sdk'. Pass the SDK folder with: .\setup.ps1 -Sdk <path>" }
    Copy-Item $f.FullName $dst -Force
}

# 2. OpenVR API from Valve (BSD-3-Clause)
$r = "https://raw.githubusercontent.com/ValveSoftware/openvr/master"
if (-not (Test-Path openvr_api.cs))  { Invoke-WebRequest "$r/headers/openvr_api.cs"    -OutFile openvr_api.cs }
if (-not (Test-Path openvr_api.dll)) { Invoke-WebRequest "$r/bin/win64/openvr_api.dll" -OutFile openvr_api.dll }

# 3. Build a single-file exe
dotnet publish -c Release -r win-x64 -o publish
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Done: $PSScriptRoot\publish\ScHud.exe"
