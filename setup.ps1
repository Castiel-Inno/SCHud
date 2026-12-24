param([string]$Sdk)   # path to the SDK .zip or folder; auto-detected if omitted
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# 1. Locate the Star Citizen SDK (zip or folder, any version in the name)
if (-not $Sdk) {
    $dirs = @("C:\temp")
    try { $dirs += (New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path } catch { }
    $dirs += Join-Path $env:USERPROFILE "Downloads"
    $Sdk = $dirs | Where-Object { $_ -and (Test-Path $_) } | Select-Object -Unique |
        ForEach-Object { Get-ChildItem $_ -ErrorAction SilentlyContinue } |
        Where-Object { $_.Name -match 'star.?citizen.*sdk' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Sdk -or -not (Test-Path $Sdk)) {
    throw "Star Citizen SDK not found. Download it (zip), leave it in Downloads or C:\temp, or run: .\setup.ps1 -Sdk <zip or folder>"
}
Write-Host "Using SDK: $Sdk"

$tmp = $null
if ($Sdk -like "*.zip") {
    $tmp = Join-Path $env:TEMP "schud-sdk"
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Expand-Archive $Sdk $tmp -Force
    $root = $tmp
} else { $root = $Sdk }

# 2. Telemetry .proto files (not redistributed in this repository)
$dst = "proto\sc\game\telemetry\v1"
New-Item -ItemType Directory -Force $dst | Out-Null
foreach ($n in "api.proto", "types.proto") {
    $f = Get-ChildItem $root -Recurse -Filter $n -ErrorAction SilentlyContinue |
         Where-Object FullName -like "*telemetry*" |
         Sort-Object { $_.FullName -notlike "*\v1\*" } | Select-Object -First 1
    if (-not $f) { throw "$n not found in '$Sdk'" }
    Copy-Item $f.FullName $dst -Force
}
if ($tmp) { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }

# 3. OpenVR API from Valve (BSD-3-Clause)
$r = "https://raw.githubusercontent.com/ValveSoftware/openvr/master"
if (-not (Test-Path openvr_api.cs))  { Invoke-WebRequest "$r/headers/openvr_api.cs"    -OutFile openvr_api.cs }
if (-not (Test-Path openvr_api.dll)) { Invoke-WebRequest "$r/bin/win64/openvr_api.dll" -OutFile openvr_api.dll }

# 4. Build a single-file exe
dotnet publish -c Release -r win-x64 -o publish
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Done: $PSScriptRoot\publish\ScHud.exe"
