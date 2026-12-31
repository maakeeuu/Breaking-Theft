$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$directory=Join-Path $PSScriptRoot '../../Albuquerque/Assets/Art/StreetLife'
New-Item $directory -ItemType Directory -Force | Out-Null
function Get-Ink([string]$color){ [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($color)) }
function Write-Lettering($text,$font,$ink,$x,$y,$width,$height){
    $path=[System.Drawing.Drawing2D.GraphicsPath]::new()
    $family=[System.Drawing.FontFamily]::new($font)
    $path.AddString($text,$family,0,200,[System.Drawing.PointF]::new(0,0),[System.Drawing.StringFormat]::GenericTypographic)
    $rect=$path.GetBounds()
    $matrix=[System.Drawing.Drawing2D.Matrix]::new($width/$rect.Width,0,0,$height/$rect.Height,$x-$rect.Left*$width/$rect.Width,$y-$rect.Top*$height/$rect.Height)
    $path.Transform($matrix)
    $brush=Get-Ink $ink
    $graphics.FillPath($brush,$path)
    $matrix.Dispose();$path.Dispose();$family.Dispose();$brush.Dispose()
}
function Start-Print($width,$height,$color){
    $script:image=[System.Drawing.Bitmap]::new($width,$height)
    $script:graphics=[System.Drawing.Graphics]::FromImage($image)
    $graphics.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.ColorTranslator]::FromHtml($color))
}
function Finish-Print($file){
    $graphics.Dispose()
    $image.Save((Join-Path $directory "$file.png"),[System.Drawing.Imaging.ImageFormat]::Png)
    $image.Dispose()
}
$plates='KYM 427','GFR 091','FSW 827','LHA 603','CZY 491','JKS 557','AYP 934','MBB 216'
for($i=0;$i -lt $plates.Length;$i++){
    Start-Print 512 256 '#EDBE4A'
    $pen=[System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml('#AB532D'),5)
    $graphics.DrawRectangle($pen,9,9,494,238)
    $pen.Dispose()
    Write-Lettering 'LAND OF ENCHANTMENT' 'Arial' '#8A3224' 122 22 268 19
    Write-Lettering $plates[$i] 'Impact' '#6E2122' 36 51 441 145
    Write-Lettering 'NEW MEXICO' 'Impact' '#8C2921' 149 206 213 28
    foreach($x in 77,435){foreach($y in 26,224){$graphics.FillEllipse([System.Drawing.Brushes]::Black,$x-5,$y-5,10,10)}}
    Finish-Print "Plate$i"
}
