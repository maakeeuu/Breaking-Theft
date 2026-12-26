# Aspect-preserving review sheets; no changes to source images and no retouching.
[CmdletBinding()]
param([Parameter(Mandatory=$true)] [string] $Destination,
      [Parameter(Mandatory=$true)] [string] $Subtitle,
      [Parameter(Mandatory=$true)] [string[]] $Paths,
      [Parameter(Mandatory=$true)] [string[]] $Labels)
$ErrorActionPreference='Stop'
if($Paths.Count -ne $Labels.Count -or $Paths.Count -lt 2){throw 'Expected paired paths and labels'}
foreach($p in $Paths){if(-not (Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing: $p"}}
$hashes=@($Paths | ForEach-Object {(Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash})
if(($hashes | Sort-Object -Unique).Count -ne $Paths.Count){throw 'Duplicate evidence frames'}
if($Paths -contains $Destination){throw 'Cannot overwrite an original'}
Add-Type -AssemblyName System.Drawing
$tileW=928; $tileH=522; $margin=24; $gap=16; $row=562; $head=82
$rows=[int][Math]::Ceiling($Paths.Count/2.0)
$sheet=New-Object System.Drawing.Bitmap((2*$tileW+$gap+2*$margin),($rows*$row+$head+$margin))
$g=[System.Drawing.Graphics]::FromImage($sheet)
$hfont=New-Object System.Drawing.Font('Segoe UI',27,[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel)
$lfont=New-Object System.Drawing.Font('Segoe UI',20,[System.Drawing.FontStyle]::Regular,[System.Drawing.GraphicsUnit]::Pixel)
$sub=New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(170,186,199))
try {
    $g.Clear([System.Drawing.Color]::FromArgb(19,24,29))
    $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint=[System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.DrawString('BREAKING THEFT  /  JESSE PINKMAN HOUSE',$hfont,[System.Drawing.Brushes]::White,$margin,12)
    $g.DrawString($Subtitle,$lfont,$sub,$margin,46)
    for($i=0;$i -lt $Paths.Count;$i++){
        $im=[System.Drawing.Image]::FromFile($Paths[$i]); try {
            $x=$margin+($i%2)*($tileW+$gap); $y=$head+[int][Math]::Floor($i/2)*$row
            $scale=[Math]::Min($tileW/[double]$im.Width,$tileH/[double]$im.Height)
            $w=[int][Math]::Round($im.Width*$scale); $h=[int][Math]::Round($im.Height*$scale)
            $g.DrawImage($im,[int]($x+($tileW-$w)/2),[int]($y+($tileH-$h)/2),$w,$h)
            $g.DrawString($Labels[$i],$lfont,$sub,$x,$y+$tileH+6)
        } finally {$im.Dispose()}
    }
    $codec=[System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
    $ps=New-Object System.Drawing.Imaging.EncoderParameters(1)
    $ps.Param[0]=New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality,[long]95)
    try{$sheet.Save($Destination,$codec,$ps)}finally{$ps.Dispose()}
} finally{$sub.Dispose();$lfont.Dispose();$hfont.Dispose();$g.Dispose();$sheet.Dispose()}
Get-Item -LiteralPath $Destination | Select-Object Name,Length