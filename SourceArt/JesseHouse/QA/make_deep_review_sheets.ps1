# Arrange all actual deep-inspection images into readable review sheets.
# Does not change a screenshot, hide duplicates, or omit unexpected images.
[CmdletBinding()]
param([Parameter(Mandatory=$true)] [string] $CaptureFolder,
      [Parameter(Mandatory=$true)] [string] $SheetFolder)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $CaptureFolder).Path
if(!(Test-Path -LiteralPath $SheetFolder)){New-Item -ItemType Directory -Path $SheetFolder | Out-Null}
$files=@(Get-ChildItem -LiteralPath $root -File -Filter '*.png' | Sort-Object Name)
if(!$files.Count){throw 'No actual player captures'}
$groups=[ordered]@{}
$members=@{}
function Add-Capture([string]$group,[IO.FileInfo]$file){
    if(!$groups.Contains($group)){$groups[$group]=[System.Collections.Generic.List[IO.FileInfo]]::new()}
    $groups[$group].Add($file)
    if($members.ContainsKey($file.Name)){throw "Duplicate assignment $($file.Name)"}
    $members[$file.Name]=$group
}
foreach($file in $files){
    $name=$file.BaseName
    if($name -match '^Deep_(.+)_(C[1-4]_Eye|FloorGrazing[0-9]+|Ceiling[0-9]+)$'){Add-Capture ('Room_'+$Matches[1]) $file}
    elseif($name -match '^Deep_Walk_(.+)$'){Add-Capture ('Room_'+$Matches[1]) $file}
    elseif($name -match '^Deep_Door_([A-Z0-9_]+)_(ClosedA|ClosedB|HeadJamb|SillJamb|AfterForward)$'){Add-Capture ('Door_'+$Matches[1]) $file}
    elseif($name -match '^Deep_Garage_([A-Z0-9_]+)_'){Add-Capture ('Gate_'+$Matches[1]) $file}
    elseif($name -match '^Deep_Prop_(.+)_(\d+|BasinDown|MirrorMount)$'){Add-Capture ('Prop_'+$Matches[1]) $file}
    elseif($name -match '^Deep_Exterior_'){Add-Capture 'Exterior' $file}
    elseif($name -match '^Deep_Close_'){Add-Capture 'Requested_Closeups' $file}
    elseif($name -match '^Glass_|^(28_|29_)'){Add-Capture 'Gameplay_Actual' $file}
    else{Add-Capture 'Other_Unclassified' $file}
}
$helper=Join-Path $PSScriptRoot 'make_review_sheet.ps1'
$manifest=[System.Collections.Generic.List[object]]::new()
foreach($group in $groups.Keys){
    $list=@($groups[$group] | Sort-Object Name)
    # Each labelled page shows up to 10 originals at readable resolution.
    for($start=0;$start -lt $list.Count;$start+=10){
        $chunk=@($list|Select-Object -Skip $start -First 10)
        # One image remains directly inspectable instead of duplicating a tile.
        if($chunk.Count -eq 1){$manifest.Add([pscustomobject]@{Group=$group;Page='single';Path=$chunk[0].FullName;Frames=@($chunk[0].Name)});continue}
        $filename=($group -replace '[^A-Za-z0-9_-]','_')+'_'+('{0:00}' -f (1+$start/10))+'.jpg'
        $dest=Join-Path $SheetFolder $filename
        $subtitle='Actual local Unity player PNGs, no retouch / '+$group
        & $helper -Destination $dest -Subtitle $subtitle -Paths @($chunk.FullName) -Labels @($chunk.BaseName)|Out-Null
        $manifest.Add([pscustomobject]@{Group=$group;Page=$filename;Path=$dest;Frames=@($chunk.Name)})
    }
}
if($members.Count -ne $files.Count){throw 'Not every screenshot assigned to a visual review group'}
$report=[pscustomobject]@{CaptureCount=$files.Count;GroupCount=$groups.Count;ReviewPages=@($manifest)}
$report|ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $SheetFolder 'ReviewManifest.json') -Encoding UTF8
"Deep survey review groups=$($groups.Count) originals=$($files.Count) pages=$($manifest.Count)"
