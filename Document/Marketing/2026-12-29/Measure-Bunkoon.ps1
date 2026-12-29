# Run once per observation. No keys, configuration changes or scheduled tasks.
$ErrorActionPreference = 'Stop'
$appId = 5672880
$player = (Invoke-RestMethod -Uri "https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid=$appId" -TimeoutSec 20).response
if ($player.result -ne 1 -or $null -eq $player.player_count) { throw 'No valid Steam player count. No observation written.' }
$time = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(9))
$newsCount = $null
try {
    $news = (Invoke-RestMethod -Uri "https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=$appId&count=20" -TimeoutSec 20).appnews
    if ($news.appid -eq $appId) { $newsCount = $news.count }
} catch { Write-Warning 'Steam News unavailable. News count left blank.' }
$observation = [pscustomobject]@{
    KST = $time.ToString('yyyy-MM-dd HH:mm:ss')
    AppID = $appId
    CurrentPlayers = [int]$player.player_count
    NewsCount = $newsCount
}
$observation | Export-Csv -LiteralPath (Join-Path $PSScriptRoot 'data/observations.csv') -Append -Encoding utf8
$observation
