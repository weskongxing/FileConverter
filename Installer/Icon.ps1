using namespace System.Drawing
using namespace System.Drawing.Drawing2D
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Paint-Panel($x,$y,$w,$h,$r,$a,$b,$angle){
 $p=[GraphicsPath]::new()
 $d=2*$r
 $p.AddArc($x,$y,$d,$d,180,90)
 $p.AddArc(($x+$w-$d),$y,$d,$d,270,90)
 $p.AddArc(($x+$w-$d),($y+$h-$d),$d,$d,0,90)
 $p.AddArc($x,($y+$h-$d),$d,$d,90,90)
 $p.CloseFigure()
 $brush=[LinearGradientBrush]::new([Rectangle]::new($x,$y,$w,$h),[ColorTranslator]::FromHtml($a),[ColorTranslator]::FromHtml($b),[single]$angle)
 $g.FillPath($brush,$p)
 $brush.Dispose();$p.Dispose()
}
$stream=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($stream)
$sizes=16,20,24,32,40,48,64,96,128,256
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$frames=@()
foreach($n in $sizes){
 $img=[Bitmap]::new($n,$n)
 $g=[Graphics]::FromImage($img)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform(($n/256.0),($n/256.0))
 Paint-Panel 65 10 171 217 36 '#72FFE0' '#0077C8' 48
 Paint-Panel 65 82 171 145 35 '#159BD2' '#233298' 68
 Paint-Panel 153 10 83 82 26 '#C2FFDA' '#3DE5E7' 55
 Paint-Panel 19 55 159 184 36 '#6960F5' '#27218E' 68
 Paint-Panel 19 55 159 113 35 '#47CFFF' '#3150F5' 65
 $pen=[Pen]::new([Color]::White,13)
 $pen.StartCap='Round';$pen.EndCap='Round';$pen.LineJoin='Round'
 $g.DrawLines($pen,[Point[]]@([Point]::new(55,121),[Point]::new(139,121),[Point]::new(114,96)))
 $g.DrawLines($pen,[Point[]]@([Point]::new(141,168),[Point]::new(57,168),[Point]::new(82,193)))
 $pen.Dispose();$g.Dispose()
 $mem=[IO.MemoryStream]::new()
 $img.Save($mem,[Imaging.ImageFormat]::Png)
 $data=$mem.ToArray()
 if($n -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot/Identity/Logo.png",$data)}
 $frames+=,$data
 $writer.Write([byte]($n%256));$writer.Write([byte]($n%256));$writer.Write([uint16]0)
 $writer.Write([uint16]1);$writer.Write([uint16]32)
 $writer.Write([int]$data.Length);$writer.Write([int]$offset)
 $offset+=$data.Length
 $img.Dispose();$mem.Dispose()
}
foreach($data in $frames){$writer.Write([byte[]]$data)}
[IO.File]::WriteAllBytes("$PSScriptRoot/../src/App/App.ico",$stream.ToArray())
$writer.Dispose();$stream.Dispose()
