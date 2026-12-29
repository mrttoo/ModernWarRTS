[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SteamCmd,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_]+$')][string]$Account,
    [switch]$Upload
)
$ErrorActionPreference='Stop'
$SteamCmd=(Resolve-Path -LiteralPath $SteamCmd).Path
if((Split-Path -Leaf $SteamCmd) -ne 'steamcmd.exe'){throw 'Specify the Steamworks ContentBuilder steamcmd.exe.'}
& (Join-Path $PSScriptRoot 'Prepare-Windows.ps1')
$folder=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../Program/ModernWarRTS/Builds/SteamRelease')).Path
$mode=if($Upload){'upload'}else{'preview'}
$vdf=Join-Path $folder "app_build_5672880_$mode.vdf"
# SteamCMD handles Steam Guard. No passwords or authentication codes in arguments or files.
& $SteamCmd '+login' $Account '+run_app_build' $vdf '+quit'
if($LASTEXITCODE -ne 0){throw "SteamCMD $mode failed. Check SteamPipe output."}
"SteamCMD $mode finished. Check the manifest and build log in $folder/output."
