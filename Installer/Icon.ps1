using namespace System.Drawing
using namespace System.Drawing.Drawing2D
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -Path "$PSScriptRoot/LogoArt.cs" -ReferencedAssemblies System.Drawing,System.Xml
$svg=[xml](Get-Content "$PSScriptRoot/../src/App/Logo.svg" -Raw)
$stream=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($stream)
$sizes=16,20,24,28,32,36,40,44,48,56,60,64,72,80,96,120,128,144,160,192,224,256
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$frames=@()
foreach($n in $sizes){
 $img=[Bitmap]::new($n,$n)
 $g=[Graphics]::FromImage($img)
 [LogoArt]::Draw($g,$svg,[Rectangle]::new(0,0,$n,$n))
 $g.Dispose()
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
