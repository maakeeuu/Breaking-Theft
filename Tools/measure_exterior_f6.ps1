# Actual game F6 route present timing, matched baseline/final; no graphics changes.
# Windows built-in native DXGI event 42 = Present start. Samples include the
# same six Screenshot/PNG operations, so high percentile is NOT steady FPS.
param([Parameter(Mandatory=$true)][string]$Exe,[Parameter(Mandatory=$true)][string]$OutputDir)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$exePath=(Resolve-Path -LiteralPath $Exe).Path
if(!$exePath.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($exePath) -ne 'Breaking Theft.exe'){throw 'Only the dedicated VEX build executable can be tested'}
if(@(Get-Process -Name Unity,'Breaking Theft' -ErrorAction SilentlyContinue).Count){throw 'User game/editor active; do not launch'}
if(Test-Path -LiteralPath $OutputDir){throw 'Preserve prior evidence; choose a fresh QA directory'}
$check=Join-Path $root 'work\check'
New-Item -ItemType Directory -Path $OutputDir|Out-Null
$out=(Resolve-Path -LiteralPath $OutputDir).Path
if(!$out.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'QA output must stay inside the dedicated VEX workspace'}
$prior=Join-Path $out 'PreviousEvidence';New-Item -ItemType Directory -Path $prior|Out-Null
Get-ChildItem -LiteralPath $check -Filter 'Teleport_*.png' -ErrorAction SilentlyContinue|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $prior}
$trace='VEX_Exterior_'+[Guid]::NewGuid().ToString('N').Substring(0,8)
$etl=Join-Path $out 'DXGI.etl';$log=Join-Path $out 'Player.log'
$res=& logman.exe start $trace -p Microsoft-Windows-DXGI 0x8000000000000002 0xff -o $etl -ets 2>&1
$rc=$LASTEXITCODE;$res|Set-Content -LiteralPath (Join-Path $out 'TraceStart.txt')
if($rc){throw 'DXGI timing capture not available: '+$res}
try {
    if(@(Get-Process -Name Unity,'Breaking Theft' -ErrorAction SilentlyContinue).Count){throw 'User game/editor became active; abort'}
    $p=Start-Process -FilePath $exePath -WorkingDirectory (Split-Path $exePath) -ArgumentList @('-abqTest','-abqTeleport','-force-d3d11','-screen-fullscreen','0','-screen-width','1920','-screen-height','1080','-logFile',('"'+$log+'"')) -PassThru
    'Player '+$p.Id
    $marks=[ordered]@{}
    while(!$p.HasExited){
        if(Test-Path -LiteralPath $log){
            $lines=Get-Content -LiteralPath $log -ErrorAction SilentlyContinue
            foreach($line in $lines){
                if($line -match '^ABQ TEST PASS safe grounded landing: (Walter|Saul|A1A|Jesse|LosPollos),'){$key=$Matches[1]+'_start';if(!$marks.Contains($key)){$marks[$key]=[DateTime]::UtcNow.ToString('o')}}
                elseif($line -match '^ABQ TEST Teleport_(Walter|Saul|A1A|Jesse|LosPollos) avatar='){$key=$Matches[1]+'_end';if(!$marks.Contains($key)){$marks[$key]=[DateTime]::UtcNow.ToString('o')}}
            }
        }
        Start-Sleep -Milliseconds 25
    }
    $p.WaitForExit();'Player exit '+$p.ExitCode
    $marks|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $out 'Markers.json')
    Get-ChildItem -LiteralPath $check -Filter 'Teleport_*.png' -ErrorAction SilentlyContinue|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $out}
    Select-String -Path $log -Pattern '^ABQ TELEPORT complete|^ABQ TEST FAIL'|ForEach-Object {$_.Line}
} finally {& logman.exe stop $trace -ets|Out-Null}
$events=@(Get-WinEvent -Path $etl -Oldest -ErrorAction Stop|Where-Object {$_.ProviderName -eq 'Microsoft-Windows-DXGI' -and $_.Id -eq 42 -and $_.ProcessId -eq $p.Id}|ForEach-Object {$_.TimeCreated.ToUniversalTime()})
$events|ForEach-Object {$_.ToString('o')}|Set-Content -LiteralPath (Join-Path $out 'PresentTimes.txt')
'Owned game present-start events='+$events.Count
$stats=foreach($name in 'Walter','Saul','A1A','Jesse','LosPollos'){
    if(!$marks.Contains($name+'_start')||!$marks.Contains($name+'_end')){continue}
    $a=[DateTime]::Parse($marks[$name+'_start']).ToUniversalTime();$b=[DateTime]::Parse($marks[$name+'_end']).ToUniversalTime()
    $sample=@($events|Where-Object {$_ -ge $a -and $_ -le $b})
    $delta=@(for($i=1;$i -lt $sample.Count;$i++){($sample[$i]-$sample[$i-1]).TotalMilliseconds})|Sort-Object
    if($delta.Count -lt 2){continue};$mid=[int][Math]::Floor($delta.Count/2)
    $median=if($delta.Count%2){$delta[$mid]}else{($delta[$mid-1]+$delta[$mid])/2.0}
    [pscustomobject]@{Site=$name;PresentStarts=$sample.Count;MedianMs=[Math]::Round($median,2);P95Ms=[Math]::Round($delta[[Math]::Ceiling(.95*$delta.Count)-1],2)}
}
$stats|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $out 'Metrics.json')
$stats|Format-Table -AutoSize
exit $p.ExitCode
