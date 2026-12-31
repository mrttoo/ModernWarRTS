# PowerShell 7. Read-only, aggregate counters only. No publisher key or Steam login.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$labels = [ordered]@{
    BK_TITLE_READY = '타이틀 준비'
    BK_CAMPAIGN_OPEN = '캠페인 진입'
    BK_M1_BRIEF = '1단계 브리핑'
    BK_M1_START = '1단계 출격'
    BK_GUIDE_START = '첫 안내 시작'
    BK_GUIDE_SELECT = '보병 선택'
    BK_GUIDE_MOVE = '부두로 이동 명령'
    BK_GUIDE_CAPTURE = '안내 중 부두 점령'
    BK_GUIDE_90S = '안내 중 90초 이내 점령'
    BK_GUIDE_SKIP = '안내 도중 건너뜀'
    BK_M1_CAPTURE = '1단계 기지 점령'
    BK_M1_WIN = '1단계 승리'
    BK_M1_LOSS = '1단계 패배'
    BK_M1_EXIT = '1단계 결과 전 종료'
    BK_M1_RETRY = '1단계 재도전'
    BK_M2_START = '2단계 출격'
    BK_TRAINING_START = '훈련 시작'
    BK_STORY_START = '스토리 시작 또는 재개'
    BK_MULTI_START = '멀티플레이 시작'
}
$previous = @{
    BK_CAMPAIGN_OPEN='BK_TITLE_READY'
    BK_M1_BRIEF='BK_CAMPAIGN_OPEN'
    BK_M1_START='BK_M1_BRIEF'
    BK_GUIDE_START='BK_M1_START'
    BK_GUIDE_SELECT='BK_GUIDE_START'
    BK_GUIDE_MOVE='BK_GUIDE_SELECT'
    BK_GUIDE_CAPTURE='BK_GUIDE_MOVE'
    BK_GUIDE_90S='BK_GUIDE_START'
}
$names = @($labels.Keys)
$query = for($index=0; $index -lt $names.Count; $index++){
    "name%5B$index%5D=$($names[$index])"
}
$uri = 'https://api.steampowered.com/ISteamUserStats/GetGlobalStatsForGame/v1/?appid=5672880&count=' + $names.Count + '&' + ($query -join '&')
# Include a rolling history request so a cached pre-release response does not mask
# a new total. The funnel always reads the cumulative total, never the daily delta.
$end = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$uri += "&startdate=$($end - 86400)&enddate=$end"
$response = (Invoke-RestMethod -Uri $uri -Method Get -TimeoutSec 25).response
if($response.result -ne 1 -or $null -eq $response.globalstats){
    throw 'Steam 통계 응답을 확인할 수 없습니다.'
}
$counts = @{}
foreach($name in $names){
    $value = $response.globalstats.$name.total
    if($null -ne $value -and "$value" -match '^\d+$'){ $counts[$name]=[long]$value }
}
foreach($name in $names){
    $base = $previous[$name]
    $total = $counts[$name]
    $rate = $gap = $null
    if($base -and $null -ne $total -and $counts[$base] -gt 0 -and $counts[$base] -ge $total){
        $rate = [math]::Round(100.0 * $total / $counts[$base],1)
        $gap = $counts[$base] - $total
    }
    [pscustomobject]@{
        '단계'=$labels[$name]
        '도달계정'=$total
        '기준'=if($base){$labels[$base]}
        '도달률(%)'=$rate
        '차이(계정)'=$gap
        'API'=$name
    }
}
if($counts.Count -lt $names.Count){ Write-Warning '빈칸은 Steam 집계 미제공 또는 계산 불가입니다. 0명으로 해석하지 마세요.' }

