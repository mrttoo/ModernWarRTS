[CmdletBinding()]
param(
    [string]$Project=(Join-Path $PSScriptRoot '../../Program/ModernWarRTS'),
    [string]$Unity='D:\Program Files\Unity Hub\Editor\6000.3.20f1\Editor\Unity.exe',
    [switch]$Build,
    [switch]$Zip
)
$ErrorActionPreference='Stop'
$Project=(Resolve-Path -LiteralPath $Project).Path
& (Join-Path $PSScriptRoot 'Test-Locales.ps1') -Project $Project
$out=Join-Path $Project 'Builds/SteamRelease'
$depot=Join-Path $out '5672881'
if($Build){
    if(Test-Path -LiteralPath (Join-Path $Project 'Temp/UnityLockfile')){throw 'Use Coast > Build Bunkoon Steam Windows in the running editor.'}
    $log=Join-Path $Project 'Logs/steam-release.log'
    New-Item -ItemType Directory -Force -Path (Split-Path $log) | Out-Null
    $proc=Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-nographics','-quit','-projectPath',('"'+$Project+'"'),'-executeMethod','SteamBuild.Windows','-logFile',('"'+$log+'"')) -WindowStyle Hidden -PassThru -Wait
    if($proc.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -Pattern 'BUNKOON_BUILD_OK .*QA=False' -Quiet)){throw "Build failed. See $log"}
}
foreach($item in 'Bunkoon.exe','steam_api64.dll','UnityPlayer.dll','Bunkoon_Data/app.info','Bunkoon_Data/Managed/Assembly-CSharp.dll'){
    if(!(Test-Path -LiteralPath (Join-Path $depot $item) -PathType Leaf)){throw "Missing $item"}
}
$info=Get-Content -LiteralPath (Join-Path $depot 'Bunkoon_Data/app.info')
if(($info -join '/') -cne 'Bunkoon/Bunkoon'){throw 'Wrong save namespace'}
if((Get-FileHash -LiteralPath (Join-Path $depot 'steam_api64.dll')).Hash -ne '8DE54D32508E216C9135B8BF025749243D44E404C1C22A8E5FE35ACECABE7A9C'){throw 'Unverified Steam library'}
$assembly=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes((Join-Path $depot 'Bunkoon_Data/Managed/Assembly-CSharp.dll')))
if($assembly -match 'CheckSteam|BUNKOON_STEAM_QA' -or $assembly -notmatch 'SteamAPI_ISteamApps_BIsDlcInstalled'){throw 'Not the Steam release assembly'}
if(!$assembly.Contains('Release-5672880-5672881-2.0.0')){throw 'Missing release build marker'}
$files=Get-ChildItem -LiteralPath $depot -Recurse -Force
foreach($file in $files){
    if(($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $file.Name -match '(DoNotShip|DoNotShipIt|Verification|steam_appid\.txt|\.pdb$|\.log$|\.vdf$|\.pem$|\.key$|\.env$|content\.json$|\.bak$)'){
        throw "Unexpected item $($file.FullName)"
    }
}
$utf8=New-Object System.Text.UTF8Encoding($false)
foreach($mode in 'preview','upload'){
    $body=@'
"AppBuild"
{
    "AppID" "5672880"
    "Desc" "Bunkoon 2.0.0 Windows x64"
    "ContentRoot" "5672881"
    "BuildOutput" "output"
    "Preview" "PREVIEW_FLAG"
    "Depots"
    {
        "5672881"
        {
            "FileMapping" { "LocalPath" "*" "DepotPath" "." "Recursive" "1" }
            "FileExclusion" "steam_appid.txt"
            "FileExclusion" "*.pdb"
            "FileExclusion" "*.log"
        }
    }
}
'@
    $body=$body.Replace('PREVIEW_FLAG',$(if($mode -eq 'preview'){'1'}else{'0'}))
    [IO.File]::WriteAllText((Join-Path $out "app_build_5672880_$mode.vdf"),$body,$utf8)
}
New-Item -ItemType Directory -Path (Join-Path $out 'output') -Force|Out-Null
$manifest=foreach($file in $files){
    if(!$file.PSIsContainer){
        (Get-FileHash -LiteralPath $file.FullName).Hash+'  '+$file.FullName.Substring($depot.Length+1).Replace('\','/')
    }
}
[IO.File]::WriteAllLines((Join-Path $out 'manifest.sha256'),[string[]]$manifest,$utf8)
if($Zip){
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive=Join-Path $out 'Bunkoon-Steam-Win64.zip'
    if(Test-Path -LiteralPath $archive){throw "Existing archive $archive. Choose a fresh build directory."}
    [IO.Compression.ZipFile]::CreateFromDirectory($depot,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
    $verify=[IO.Compression.ZipFile]::OpenRead($archive)
    try{
        $entries=@($verify.Entries|Where-Object {$_.Name})
        if($entries.Count -ne $manifest.Count){throw 'Archive count mismatch'}
        foreach($entry in $entries){
            $stream=$entry.Open()
            try{$hash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash}finally{$stream.Dispose()}
            if($manifest -cnotcontains ($hash+'  '+$entry.FullName.Replace('\','/'))){throw "Archive mismatch $($entry.FullName)"}
        }
    }finally{$verify.Dispose()}
    Get-FileHash -LiteralPath $archive
}
"STEAM_PREFLIGHT_OK app=5672880 depot=5672881 files=$($manifest.Count)"
