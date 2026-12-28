# Rebuild the transparent title plates from their type outlines on Windows.
using namespace System.Drawing
using namespace System.Drawing.Drawing2D
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$folder=Join-Path $PWD 'Albuquerque/Assets/Interface/Resources/NM'
$r=[Random]::new(782)
function New-TitlePlate($w,$h){
    $script:b=[Bitmap]::new($w,$h)
    $script:g=[Graphics]::FromImage($b)
    $g.SmoothingMode='AntiAlias'
    $g.TextRenderingHint='AntiAliasGridFit'
}
function Save-TitlePlate($name){
    $b.Save((Join-Path $folder "$name.png"),[Imaging.ImageFormat]::Png)
    $b.GetThumbnailImage(512,[int](512*$b.Height/$b.Width),$null,[IntPtr]::Zero).Save("$pwd/../work/$name.png",[Imaging.ImageFormat]::Png)
    $b.Dispose();$g.Dispose()
}
function Draw-TitleText($s,$x,$y,$w,$h,$brush,$face='Arial',$weight=0){
    $path=[GraphicsPath]::new()
    $family=[FontFamily]::new($face)
    $path.AddString($s,$family,$weight,240,[PointF]::new(0,0),[StringFormat]::GenericTypographic)
    $z=$path.GetBounds()
    $m=[Matrix]::new($w/$z.Width,0,0,$h/$z.Height,$x-$z.X*$w/$z.Width,$y-$z.Y*$h/$z.Height)
    $path.Transform($m)
    $g.FillPath($brush,$path)
    $m.Dispose();$family.Dispose();$path.Dispose()
}
function Draw-Wordmark($s,$x,$y,$centered){
    $path=[GraphicsPath]::new()
    $family=[FontFamily]::new('Arial')
    $path.AddString($s,$family,1,266,[PointF]::new(0,0),[StringFormat]::GenericTypographic)
    $z=$path.GetBounds()
    $m=[Matrix]::new()
    if($centered){$x-=.5*$z.Width}
    $m.Translate(($x-$z.X),$y)
    $path.Transform($m)
    $g.FillPath([Brushes]::White,$path)
    $m.Dispose();$family.Dispose();$path.Dispose()
}
function Draw-ElementTile($x,$y,$symbol,$number,$mass,$levels,$charge){
    $sheet=[Rectangle]::new($x,$y,424,424)
    $wash=[LinearGradientBrush]::new($sheet,[Color]::FromArgb(157,233,206),[Color]::FromArgb(3,43,32),53)
    $steps=[ColorBlend]::new(5)
    $steps.Colors=[Color[]]@([Color]::FromArgb(41,134,116),[Color]::FromArgb(74,164,132),[Color]::FromArgb(23,105,78),[Color]::FromArgb(9,65,46),[Color]::FromArgb(7,37,29))
    $steps.Positions=[single[]]@(0,.21,.53,.77,1)
    $wash.InterpolationColors=$steps
    $g.FillRectangle($wash,$sheet)
    $wash.Dispose()
    $g.SetClip($sheet)
    for($i=0;$i -lt 400;$i++){
        $p=[SolidBrush]::new([Color]::FromArgb($r.Next(2,9),183,255,201))
        $g.FillEllipse($p,($x+$r.Next(-80,390)),($y+$r.Next(-20,405)),$r.Next(12,134),$r.Next(4,70))
        $p.Dispose()
    }
    $g.ResetClip()
    $g.DrawRectangle([Pen]::new([Color]::FromArgb(205,244,227),4),$sheet)
    $g.DrawRectangle([Pen]::new([Color]::FromArgb(110,229,245,219),1),($x+5),($y+5),414,414)
    $white=[Brushes]::White
    Draw-Wordmark $symbol ($x+212) ($y+45) $true
    Draw-TitleText $number ($x+17) ($y+311) 65 49 $white Arial 1
    Draw-TitleText $mass ($x+17) ($y+20) 116 28 $white
    Draw-TitleText $levels ($x+17) ($y+375) ($levels.Length*17) 27 $white
    $k=0
    foreach($line in $charge){Draw-TitleText $line ($x+371) ($y+17+39*$k) 36 24 $white;$k++}
}
New-TitlePlate 1450 940
Draw-ElementTile 22 32 Br 35 '79.904' '2-8-18-7' @('-1','+1','+5')
Draw-ElementTile 460 470 Th 90 '232.04' '2-8-18-32-18-10-2' @('+4')
Draw-Wordmark 'eaking' 465 77 0
Draw-Wordmark 'eft' 904 515 0
Save-TitlePlate 'BrTh'
New-TitlePlate 1920 1080
$ink=[SolidBrush]::new([Color]::FromArgb(236,245,201))
$sym=@('N','O','F','Ne','P','S','Cl','Ar','As','Se','Br','Kr','Sb','Te','I','Xe','Bi','Po','At','Rn')
$num=@(7,8,9,10,15,16,17,18,33,34,35,36,51,52,53,54,83,84,85,86)
for($j=0;$j -lt 20;$j++){
    $x=1080+($j%4)*192;$y=2+[Math]::Floor($j/4)*192
    $g.DrawRectangle([Pen]::new([Color]::FromArgb(160,235,255,202),2),[int]$x,[int]$y,192,192)
    $w=if($sym[$j].Length -eq 1){51}else{89}
    Draw-TitleText $sym[$j] ($x+96-$w/2) ($y+60) $w 64 $ink Arial 1
    Draw-TitleText ([string]$num[$j]) ($x+10) ($y+153) 38 26 $ink
}
$g.DrawRectangle([Pen]::new([Color]::FromArgb(160,235,255,202),2),756,578,192,192)
Draw-TitleText 'Th' 807 638 89 64 $ink Arial 1
Draw-TitleText '90' 766 731 38 26 $ink
Draw-TitleText 'C₁₀ H₁₅ N' 603 115 205 43 $ink 'Times New Roman' 1
Draw-TitleText '149.24' 879 178 79 21 $ink 'Times New Roman'
Draw-TitleText 'H' 878 837 132 142 $ink 'Times New Roman' 1
Draw-TitleText 'N' 113 894 66 66 $ink 'Times New Roman' 1
Draw-TitleText 'C₁₀ H₁₅ N' 208 829 208 52 $ink 'Times New Roman' 1
Save-TitlePlate 'Elements'
