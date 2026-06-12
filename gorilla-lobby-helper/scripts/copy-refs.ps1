<#
.SYNOPSIS
Copies the reference DLLs the plugin builds against from a local Gorilla Tag
install (with BepInEx + Utilla already installed) into lib/.

These DLLs are never committed (SPEC §5) — run this once per machine, and
again after a game/Utilla update.

.EXAMPLE
.\copy-refs.ps1
.\copy-refs.ps1 -GamePath "D:\SteamLibrary\steamapps\common\Gorilla Tag"
#>
[CmdletBinding()]
param(
    [string]$GamePath = "C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag"
)

$ErrorActionPreference = "Stop"

$libDir = Join-Path (Split-Path $PSScriptRoot -Parent) "lib"
New-Item -ItemType Directory -Force -Path $libDir | Out-Null

$managed = Join-Path $GamePath "Gorilla Tag_Data\Managed"
if (-not (Test-Path $managed)) {
    throw "Managed folder not found at '$managed' — pass the right -GamePath."
}

$wanted = @(
    (Join-Path $GamePath "BepInEx\core\BepInEx.dll"),
    (Join-Path $managed "Assembly-CSharp.dll"),
    (Join-Path $managed "PhotonUnityNetworking.dll"),
    (Join-Path $managed "PhotonRealtime.dll"),
    (Join-Path $managed "Photon3Unity3D.dll"),
    (Join-Path $managed "UnityEngine.dll"),
    (Join-Path $managed "UnityEngine.CoreModule.dll")
)

# Utilla lives somewhere under BepInEx\plugins (sometimes in a subfolder).
$utilla = Get-ChildItem -Path (Join-Path $GamePath "BepInEx\plugins") -Filter "Utilla.dll" -Recurse -ErrorAction SilentlyContinue |
    Select-Object -First 1
if ($null -eq $utilla) {
    throw "Utilla.dll not found under BepInEx\plugins — install Utilla into the game first."
}
$wanted += $utilla.FullName

foreach ($file in $wanted) {
    if (-not (Test-Path $file)) {
        throw "Missing reference DLL: $file"
    }
    Copy-Item $file -Destination $libDir -Force
    Write-Host "copied $(Split-Path $file -Leaf)"
}

# The plugin compiles against NuGet Newtonsoft.Json but binds to the game's
# copy at runtime — flag it loudly if the game ever stops shipping one.
if (-not (Test-Path (Join-Path $managed "Newtonsoft.Json.dll"))) {
    Write-Warning "Newtonsoft.Json.dll not found in Managed — the plugin expects the game to ship it. Verify before deploying."
}

Write-Host ""
Write-Host "Done. Build the plugin with:"
Write-Host "  dotnet build src/GorillaLobby -c Release"
