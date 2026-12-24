# Build a review sheet from untouched screenshots taken by the Saul office Player probe.
# No source image is altered. The only image processing is aspect-preserving placement
# on the sheet; headings and shot names occupy separate margins.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)] [string] $CaptureDir,
    [Parameter(Mandatory=$true)] [string] $Destination,
    [string] $Exterior='02_Facade',
    [string] $Approach='08_Reception',
    [string] $PrivateOffice='09_Office',
    [string] $Night='10_Frontage_Night'
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$shots=@($Exterior,$Approach,$PrivateOffice,$Night)
foreach ($s in $shots) {
    if($s -notmatch '^[0-9]{2}_[A-Za-z0-9_]+$'){throw "Not a probe capture: $s"}
    if(-not (Test-Path -LiteralPath (Join-Path $CaptureDir ($s+'.png')) -PathType Leaf)){throw "Missing capture: $s"}
}
if(($shots | Sort-Object -Unique).Count -ne 4){throw 'Expected four independent shots'}
$source=(Resolve-Path -LiteralPath $CaptureDir).Path
$dir=New-Item -ItemType Directory -Force -Path $Destination
if($dir.FullName -eq $source){throw 'Use a separate destination, leave original player frames intact.'}
$allHash=@($shots | ForEach-Object {(Get-FileHash -LiteralPath (Join-Path $source ($_+'.png')) -Algorithm SHA256).Hash})
if(($allHash | Sort-Object -Unique).Count -ne 4){throw 'Rejected duplicate/possibly black probe frames; check visually first.'}
$tileW=928; $tileH=522; $margin=24; $gap=16; $row=562; $head=82
$sheet=New-Object System.Drawing.Bitmap((2*$tileW+$gap+2*$margin),(2*$row+$head+$margin))
$g=[System.Drawing.Graphics]::FromImage($sheet)
$hfont=New-Object System.Drawing.Font('Segoe UI',27,[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel)
$lfont=New-Object System.Drawing.Font('Segoe UI',20,[System.Drawing.FontStyle]::Regular,[System.Drawing.GraphicsUnit]::Pixel)
$sub=New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(170,186,199))
try {
    $g.Clear([System.Drawing.Color]::FromArgb(19,24,29))
    $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint=[System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.DrawString('BREAKING THEFT  /  SAUL GOODMAN OFFICE',$hfont,[System.Drawing.Brushes]::White,$margin,12)
    $g.DrawString('Windows player | Unity HDRP | Original camera captures',$lfont,$sub,$margin,46)
    $labels=@('Main frontage','Reception','Private office','Night exterior')
    for ($i=0; $i -lt 4; $i++) {
        $s=$shots[$i]; $p=Join-Path $source ($s+'.png')
        $im=[System.Drawing.Image]::FromFile($p)
        try {
            $x=$margin+($i%2)*($tileW+$gap)
            $y=$head+[int][Math]::Floor($i/2)*$row
            $scale=[Math]::Min($tileW/[double]$im.Width,$tileH/[double]$im.Height)
            $w=[int][Math]::Round($im.Width*$scale); $h=[int][Math]::Round($im.Height*$scale)
            $g.DrawImage($im,[int]($x+($tileW-$w)/2),[int]($y+($tileH-$h)/2),$w,$h)
            $g.DrawString(('{0}   /   {1}' -f $s.Substring(0,2),$labels[$i]),$lfont,$sub,$x,$y+$tileH+6)
        } finally { $im.Dispose() }
    }
    $sheet.Save((Join-Path $dir.FullName 'SaulOffice_Review.jpg'),[System.Drawing.Imaging.ImageFormat]::Jpeg)
    foreach($i in 0,2,3) {
        $n=$shots[$i]+'.png'
        Copy-Item -LiteralPath (Join-Path $source $n) -Destination (Join-Path $dir.FullName $n)
        if((Get-FileHash -LiteralPath (Join-Path $dir.FullName $n)).Hash -ne $allHash[$i]){
            throw "Copied pixels do not match: $n"
        }
    }
} finally {$sub.Dispose();$lfont.Dispose();$hfont.Dispose();$g.Dispose();$sheet.Dispose()}
