param([string]$OutputDirectory = (Join-Path $PSScriptRoot '../../docs/branding'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$target = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $target | Out-Null
$originFile = Join-Path $PSScriptRoot '../../docs/branding/provenance.txt'
if (-not (Test-Path -LiteralPath (Join-Path $target 'provenance.txt'))) { Copy-Item -LiteralPath $originFile -Destination (Join-Path $target 'provenance.txt') }
$invariant = [System.Globalization.CultureInfo]::InvariantCulture
function Number([single]$value) { $value.ToString('0.###', $invariant) }
function SvgPath($path) {
    $points=$path.PathPoints; $types=$path.PathTypes; $builder=[System.Text.StringBuilder]::new()
    for ($i=0; $i -lt $points.Length; $i++) {
        $kind=$types[$i] -band 7
        if ($kind -eq 0) { [void]$builder.Append("M$(Number $points[$i].X),$(Number $points[$i].Y) ") }
        elseif ($kind -eq 1) { [void]$builder.Append("L$(Number $points[$i].X),$(Number $points[$i].Y) ") }
        elseif ($kind -eq 3) {
            [void]$builder.Append("C$(Number $points[$i].X),$(Number $points[$i].Y) $(Number $points[$i+1].X),$(Number $points[$i+1].Y) $(Number $points[$i+2].X),$(Number $points[$i+2].Y) ")
            $i+=2
        } else { throw 'Unsupported vector path point' }
        if (($types[$i] -band 128) -ne 0) { [void]$builder.Append('Z ') }
    }
    $builder.ToString().Trim()
}
function Glyph([string]$text,[string]$family,[single]$size,[single]$x,[single]$y,[bool]$bold=$false) {
    $path=[System.Drawing.Drawing2D.GraphicsPath]::new()
    $font=[System.Drawing.FontFamily]::new($family)
    try { $path.AddString($text,$font,[int]$(if($bold){[System.Drawing.FontStyle]::Bold}else{[System.Drawing.FontStyle]::Regular}),$size,[System.Drawing.PointF]::new($x,$y),[System.Drawing.StringFormat]::GenericTypographic) }
    finally { $font.Dispose() }
    return ,$path
}
function Shape($path,[string]$fill,[string]$stroke='',[single]$width=0) { [pscustomobject]@{Path=$path;Fill=$fill;Stroke=$stroke;Width=$width} }
function DrawShape($graphics,$shape) {
    if ($shape.Fill) { $brush=[System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($shape.Fill));try{$graphics.FillPath($brush,$shape.Path)}finally{$brush.Dispose()} }
    if ($shape.Stroke) { $pen=[System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml($shape.Stroke),$shape.Width);$pen.LineJoin=[System.Drawing.Drawing2D.LineJoin]::Round;$pen.StartCap=[System.Drawing.Drawing2D.LineCap]::Round;$pen.EndCap=$pen.StartCap;try{$graphics.DrawPath($pen,$shape.Path)}finally{$pen.Dispose()} }
}
function ExportSvg($shapes,[string]$file,[string]$viewBox,[string]$description) {
    $paths=foreach($shape in $shapes) {
        $fill=if($shape.Fill){$shape.Fill}else{'none'}
        $stroke=if($shape.Stroke){" stroke=`"$($shape.Stroke)`" stroke-width=`"$(Number $shape.Width)`" stroke-linecap=`"round`" stroke-linejoin=`"round`""}else{''}
        "<path d=`"$(SvgPath $shape.Path)`" fill=`"$fill`"$stroke/>"
    }
    $svg="<svg xmlns=`"http://www.w3.org/2000/svg`" viewBox=`"$viewBox`" role=`"img`" aria-labelledby=`"title desc`">`n<title id=`"title`">Mortoize's RealmPortal</title>`n<desc id=`"desc`">$description</desc>`n<!-- Original Mortoize artwork; SPDX-License-Identifier: MIT. Outlined Georgia and Segoe UI wordmark; font software is not included. -->`n$($paths -join "`n")`n</svg>`n"
    [System.IO.File]::WriteAllText($file,$svg,[System.Text.UTF8Encoding]::new($false))
}
foreach($theme in @('dark','light')) {
    $gold=if($theme -eq 'dark'){'#d7b56d'}else{'#8e6526'}
    $blue=if($theme -eq 'dark'){'#76b8e7'}else{'#24628c'}
    $muted=if($theme -eq 'dark'){'#a8b6c5'}else{'#4a5664'}
    $shapes=[System.Collections.Generic.List[object]]::new()
    $ring=[System.Drawing.Drawing2D.GraphicsPath]::new();$ring.AddEllipse(40,45,210,210);$shapes.Add((Shape $ring '' $gold 7))
    $inner=[System.Drawing.Drawing2D.GraphicsPath]::new();$inner.AddArc(56,61,178,178,205,310);$shapes.Add((Shape $inner '' $blue 3))
    $gate=[System.Drawing.Drawing2D.GraphicsPath]::new();$gate.AddLine(89,213,89,145);$gate.AddBezier(89,145,89,73,201,73,201,145);$gate.AddLine(201,145,201,213);$shapes.Add((Shape $gate '' $gold 10))
    $portal=[System.Drawing.Drawing2D.GraphicsPath]::new();$portal.AddBezier(149,113,102,128,117,185,158,183);$portal.AddBezier(158,183,187,182,185,141,158,139);$portal.AddBezier(158,139,138,137,132,161,148,165);$shapes.Add((Shape $portal '' $blue 8))
    $threshold=[System.Drawing.Drawing2D.GraphicsPath]::new();$threshold.AddLine(77,222,213,222);$shapes.Add((Shape $threshold '' $gold 5))
    if($theme -eq 'dark'){ExportSvg $shapes (Join-Path $target 'emblem.svg') '28 33 234 234' 'An open gold gateway with a blue portal, inside a circular realm mark.'}
    $shapes.Add((Shape (Glyph "MORTOIZE'S" 'Georgia' 22 302 57) $muted))
    $realm=Glyph 'Realm' 'Georgia' 86 296 105 $true
    $next=$realm.GetBounds().Right+8
    $shapes.Add((Shape $realm $gold));$shapes.Add((Shape (Glyph 'Portal' 'Georgia' 86 $next 105 $true) $blue))
    $rule=[System.Drawing.Drawing2D.GraphicsPath]::new();$rule.AddLine(302,216,1115,216);$shapes.Add((Shape $rule '' $gold 1))
    $shapes.Add((Shape (Glyph 'SELF-HOSTED WOTLK PORTAL' 'Segoe UI' 19 302 232) $muted))
    ExportSvg $shapes (Join-Path $target "logo-$theme.svg") '0 0 1200 300' 'RealmPortal in the Mortoize gold and blue repository family, with an open gateway and blue portal.'
    $bitmap=[System.Drawing.Bitmap]::new(1200,300,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics=[System.Drawing.Graphics]::FromImage($bitmap)
    try { $graphics.Clear([System.Drawing.Color]::Transparent);$graphics.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias;foreach($shape in $shapes){DrawShape $graphics $shape};$bitmap.Save((Join-Path $target "logo-$theme.png"),[System.Drawing.Imaging.ImageFormat]::Png) }
    finally { $graphics.Dispose();$bitmap.Dispose();foreach($shape in $shapes){$shape.Path.Dispose()} }
}
python (Join-Path $PSScriptRoot 'stamp-provenance.py') $target
if ($LASTEXITCODE -ne 0) { throw 'PNG provenance stamping failed' }
Write-Output 'Exported original 1200x300 light/dark wordmarks, standalone emblem and PNG provenance.'
