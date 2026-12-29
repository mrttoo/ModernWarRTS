[CmdletBinding()]
param([string]$Project=(Join-Path $PSScriptRoot '../../Program/ModernWarRTS'))
$ErrorActionPreference='Stop'
$root=Join-Path $Project 'Assets/Coast/Resources/Steam'
$utf8=[Text.UTF8Encoding]::new($false,$true)
$source=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$pattern=[regex]'\{[0-9]+(?::[^}]+)?\}'
function Get-FormatTokens([string]$value) {
    return (($pattern.Matches($value) | ForEach-Object Value | Sort-Object) -join '|')
}
foreach($name in 'Controls','QueueControls','Catalog'){
    $lines=[IO.File]::ReadAllLines((Join-Path $root "$name.txt"),$utf8)
    $offset=[int]($name -eq 'Catalog')
    if($offset -and $lines[0].Replace([char]9,' ') -cne 'key ko en ja zh-Hans zh-Hant es fr de pt-BR it ru id'){throw 'Invalid Catalog header'}
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    for($i=$offset;$i -lt $lines.Length;$i++){
        $fields=$lines[$i].Split([char]9)
        $where="$name line $($i+1)"
        if($fields.Length -ne (12+$offset) -or !$seen.Add($fields[0])){throw "Invalid or duplicate key at $where"}
        if(!$offset){[void]$source.Add($fields[0])}
        $tokens=Get-FormatTokens $fields[$offset]
        for($j=$offset;$j -lt $fields.Length;$j++){
            $s=$fields[$j]
            if([string]::IsNullOrWhiteSpace($s) -or $s.Contains([char]0xfffd) -or $s.Contains([char]0x2047) -or ($j -gt $offset -and $s -match '[\uac00-\ud7a3]')){
                throw "Invalid translation at $where column $($j+1)"
            }
            if((Get-FormatTokens $s) -cne $tokens -or $pattern.Replace($s,'') -match '[{}]'){
                throw "Invalid format parameters at $where column $($j+1)"
            }
        }
    }
    if(!$seen.Count){throw "Empty $name"}
    if($name -eq 'Catalog'){
        $radio=Join-Path $Project 'Assets/Coast/Resources/Audio/Radio'
        $scriptFile=Join-Path $PSScriptRoot '../../Document/EnglishStory.csv'
        $briefings=@(Import-Csv -LiteralPath $scriptFile -Encoding utf8)
        if($briefings.Count -ne 300){throw 'Expected 300 English briefings'}
        $english=@{}
        foreach($row in $lines){
            $fields=$row.Split([char]9)
            if($fields[0].StartsWith('steam_story_body_')){$english[$fields[0]]=$fields[2]}
        }
        foreach($n in 1..300){
            $keys=@("steam_story_body_$n")
            if($n -le 12){$keys+="steam_story_title_$n";$keys+="steam_phase_$n";$keys+="steam_tactic_$n"}
            if($n -le 24){$keys+="steam_sector_$n"}
            foreach($key in $keys){if(!$seen.Contains($key)){throw "Missing $key"}}
            $clip=Join-Path $radio ('Story{0:D3}.wav' -f $n)
            if(!(Test-Path -LiteralPath $clip -PathType Leaf) -or (Get-Item -LiteralPath $clip).Length -le 44){throw "Missing $clip"}
            $take=$briefings[$n-1]
            if($take.Clip -cne ('Story{0:D3}' -f $n) -or $take.English -cne $english["steam_story_body_$n"]){
                throw "Recording script and English subtitles differ for story $n"
            }
            $seconds=[double]::Parse($take.Seconds,[Globalization.CultureInfo]::InvariantCulture)
            # The exported story clips use a standard 44-byte PCM header.
            $header=[byte[]]::new(44)
            $stream=[IO.File]::OpenRead($clip)
            try {
                if($stream.Read($header,0,44) -ne 44 -or
                   [Text.Encoding]::ASCII.GetString($header,0,4) -cne 'RIFF' -or
                   [Text.Encoding]::ASCII.GetString($header,8,8) -cne 'WAVEfmt ' -or
                   [BitConverter]::ToUInt16($header,20) -ne 1 -or
                   [BitConverter]::ToUInt16($header,22) -ne 1 -or
                   [BitConverter]::ToUInt32($header,24) -ne 32000 -or
                   [BitConverter]::ToUInt16($header,34) -ne 16 -or
                   [Text.Encoding]::ASCII.GetString($header,36,4) -cne 'data' -or
                   [BitConverter]::ToUInt32($header,40) -ne ($stream.Length-44) -or
                   [Math]::Abs(($stream.Length-44)/64000.0-$seconds) -gt 0.001){
                    throw "Unexpected WAV format or narration duration for story $n"
                }
            } finally { $stream.Dispose() }
        }
        Write-Output 'Story briefing texts and voice files OK (300)'
    }
    Write-Output "$name OK ($($seen.Count) x 12)"
}
$messages=[IO.File]::ReadAllLines((Join-Path $root 'Receipts.txt'),$utf8)
foreach($key in $messages){
    if(!$source.Contains($key)){throw "Missing receipt template $key"}
    $n=0
    foreach($match in $pattern.Matches($key)){
        if($match.Value -cne "{$n}"){throw "Invalid receipt order $key"}
        $n++
    }
}
Write-Output "Network templates OK ($($messages.Count))"
