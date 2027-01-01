# A single print sheet for the course flags, safety panels and freight markings.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$directory=Join-Path $PSScriptRoot '../../Albuquerque/Assets/Art/StreetLife'
function New-Pigment([string]$color){ [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($color)) }
function Write-Plate($text,$font,$ink,$x,$y,$width,$height){
    $path=[System.Drawing.Drawing2D.GraphicsPath]::new()
    $family=[System.Drawing.FontFamily]::new($font)
    $path.AddString($text,$family,0,180,[System.Drawing.PointF]::new(0,0),[System.Drawing.StringFormat]::GenericTypographic)
    $rect=$path.GetBounds()
    $matrix=[System.Drawing.Drawing2D.Matrix]::new($width/$rect.Width,0,0,$height/$rect.Height,$x-$rect.Left*$width/$rect.Width,$y-$rect.Top*$height/$rect.Height)
    $path.Transform($matrix)
    $brush=New-Pigment $ink
    $graphics.FillPath($brush,$path)
    $matrix.Dispose();$path.Dispose();$family.Dispose();$brush.Dispose()
}
function Paint-Block($color,$x,$y,$w,$h){
    $b=New-Pigment $color
    $graphics.FillRectangle($b,[float]$x,[float]$y,[float]$w,[float]$h)
    $b.Dispose()
}
$image=[System.Drawing.Bitmap]::new(2048,2048)
$graphics=[System.Drawing.Graphics]::FromImage($image)
$graphics.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.ColorTranslator]::FromHtml('#2D2B26'))
$white='#E5DBBF'
$ink='#232424'
$sun='#EFA82F'
$red='#B64927'
$teal='#2E6161'
$panels=@('CEMENT WORKS','CABLE YARD','PORT OF ENTRY','RAIL CROSSING','START','FINISH','SPEED CHECK','SLALOM')
$lines=@('EUBANK   /   NM','MENAUL   /   NM','SOUTH VALLEY   /   NM','WEST SPUR   /   NM','RIO NORTE   /   NM','RIO NORTE   /   NM','RADAR   /   MPH','SKILL TEST   /   NM')
for($i=0;$i -lt 8;$i++){
    $graphics.ResetTransform()
    $graphics.TranslateTransform(1024*($i%2),256*[Math]::Floor($i/2))
    $tone=if($i -lt 4){$sun}elseif($i -eq 6){$red}else{$teal}
    Paint-Block $ink 0 0 1024 256
    Paint-Block $white 8 8 1008 240
    Paint-Block $ink 14 14 996 228
    Paint-Block $tone 23 23 208 210
    if($i -lt 4){ Write-Plate ('0'+[string]($i+1)) 'Impact' $ink 47 49 152 156 }
    else{
        for($iy=0;$iy -lt 6;$iy++){for($ix=0;$ix -lt 6;$ix++){
            if(($iy+$ix)%2 -eq 0){Paint-Block $white (34+$ix*31) (34+$iy*31) 31 31}
        }}
    }
    Write-Plate $lines[$i] 'Arial' $white 267 36 ([Math]::Min(424,$lines[$i].Length*19)) 26
    $w=[Math]::Min(705,$panels[$i].Length*68)
    Write-Plate $panels[$i] 'Impact' $white 260 86 $w 122
    Paint-Block $tone 761 42 204 10
}
$logos=@('SUNLAND','SOUTHWEST','LANE CLOSED','MESA STEEL','RMCU  862019  0','RIO GRANDE','ABQ  34612','HIGH PRESSURE')
$tag=@('INTERMODAL','POWER & LIGHT','ROAD WORK','FABRICATION CO.','45G1      32 500 KG','CEMENT COMPANY','LD LMT     187 000 LB','KEEP CLEAR')
for($i=0;$i -lt 8;$i++){
    $graphics.ResetTransform()
    $graphics.TranslateTransform(512*($i%4),1024+256*[Math]::Floor($i/4))
    $tone=@($teal,$sun,$white,$red,$ink,$ink,$ink,$sun)[$i]
    $type=if($i -in (1,2,7)){$ink}else{$white}
    Paint-Block $tone 0 0 512 256
    Paint-Block $type 13 13 486 230
    Paint-Block $tone 18 18 476 220
    Write-Plate $logos[$i] 'Impact' $type 38 47 436 96
    Write-Plate $tag[$i] 'Arial' $type 41 170 430 35
}
# 256px course numbers and distance boards along the bottom edge.
for($i=0;$i -lt 16;$i++){
    $graphics.ResetTransform()
    $graphics.TranslateTransform(256*($i%8),1536+256*[Math]::Floor($i/8))
    $label=@('1','2','3','4','5','6','7','8','25','50','75','100','125','150','175','200')[$i]
    $tone=if($i -lt 8){$teal}else{$ink}
    Paint-Block $white 0 0 256 256
    Paint-Block $tone 10 10 236 236
    Paint-Block $white 15 15 226 226
    $w=[Math]::Min(189,78*$label.Length)
    Write-Plate $label 'Impact' $tone (128-$w/2) 32 $w 151
    Paint-Block $sun 28 199 200 23
}
$graphics.Dispose()
$image.Save((Join-Path $directory 'CourseInk.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$image.Dispose()
