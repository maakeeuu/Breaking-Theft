# Original typeset reconstruction: no image from the programme shipped; legible factual labels only.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$out=Join-Path $root 'Albuquerque\Assets\Art\LosPollos\Textures\LPD_Menu.png'
$w=400; $h=504
$b=New-Object System.Drawing.Bitmap ($w*7),$h
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
function brush($c){New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($c))}
function fill($c,$x,$y,$w,$h){$p=brush $c;$g.FillRectangle($p,$x,$y,$w,$h);$p.Dispose()}
function words($s,$px,$x,$y,$maxw,$align,$color,$bold=$false){
    if(-not $s){return}
    $sty=if($bold){[Drawing.FontStyle]::Bold}else{[Drawing.FontStyle]::Regular}
    $ff=New-Object Drawing.Font('Arial',$px,$sty,[Drawing.GraphicsUnit]::Pixel)
    $fmt=New-Object Drawing.StringFormat;$fmt.Alignment=[Drawing.StringAlignment]::$align
    $fmt.Trimming=[Drawing.StringTrimming]::None;$fmt.FormatFlags=[Drawing.StringFormatFlags]::NoWrap
    $p=brush $color;$rc=New-Object Drawing.RectangleF ([single]$x),([single]$y),([single]$maxw),([single]($px*1.6));$g.DrawString($s,$ff,$p,$rc,$fmt);$p.Dispose();$ff.Dispose();$fmt.Dispose()
}
$ds=@(
    @('BREAKFAST SPECIALTIES','RANCHEROS PLATTERS','Huevos rancheros|Adovada rancheros|Carne asada|Enchiladas rancheros','POLLOS BREAKFAST','Classic breakfast|Breakfast tacos|Breakfast sandwich','#38594D','#4F4260'),
    @('POLLOS BURRITOS','BURRITOS','Basic|Westside|Albuquerque|North Valley|South Valley|Rio Grande|Santa Fe|Vegetarian|Three Meat','','','#514363','#514363'),
    @('LITTLE POLLITOS','POLLOS BASIC BURRITO','Egg|Green chile|Red chile|Cheese|Bacon|Sausage','KIDDIE MEALS','French toast|Chicken nuggets|Corn dog','#3C5E51','#504361'),
    @('POLLOS PLATTERS','PLATTERS','Adovada|Huevos|Rancheros','NEW MEXICO PLATTERS','Enchiladas|Combination platter|Chimichanga|Tacos','#BD913C','#813F39'),
    @('CHICKEN SPECIALTIES','CHICKEN','Pollo Picante|Pollo de Pollo|Pollo Grande','NEW MEXICO SPECIALTIES','Indian taco|Taco salad|Nachos|Chile verde','#406453','#456456'),
    @('BURGERS','BURGERS','All American burger|Cheese burger|Green chile cheese burger|Bacon cheese burger|Double meat burger','POLLOS BY THE BUCKET','6 pc.|8 pc.|12 pc.|16 pc.','#87534D','#8C4438'),
    @('SIDE ORDERS','SIDE ORDERS','French fries|Green chile cheese fries|Curly fries|Taco|Chips and salsa|Rice and beans','BEVERAGES','Soda|Iced tea|Coffee|Orange juice|Bottled water','#C99E3C','#B99C48')
)
for($i=0;$i -lt 7;$i++){
    $x=$i*$w;$v=$ds[$i]
    fill '#34322E' $x 0 $w $h;fill '#BE9D4A' ($x+6) 6 ($w-12) ($h-12)
    fill '#783D37' ($x+11) 11 ($w-22) 50
    words $v[0] 22 ($x+12) 21 ($w-24) Center '#F0E7C4' $true
    $topheight=if($v[3]){211}else{425}
    fill $v[5] ($x+12) 65 ($w-24) $topheight
    words $v[1] 16 ($x+22) 72 ($w-44) Center '#F6E6BC' $true
    $rows=$v[2].Split('|');$step=[math]::Min(34,[int](($topheight-48)/$rows.Count))
    $j=0;foreach($s in $rows){$yy=105+$j*$step;words $s 16 ($x+24) $yy ($w-70) Near '#F2EACC' $false;$j++}
    if($v[3]){
        fill '#653F46' ($x+11) 280 ($w-22) 34
        words $v[3] 18 ($x+14) 284 ($w-28) Center '#F2E7B9' $true
        fill $v[6] ($x+12) 318 ($w-24) 173
        $j=0;foreach($s in $v[4].Split('|')){words $s 16 ($x+22) (328+$j*28) ($w-44) Near '#F7ECCD';$j++}
    }
}
$b.Save($out,[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$b.Dispose()
Write-Output "Original menu atlas: 2800 x 504, 7 distinct panels. $out"

