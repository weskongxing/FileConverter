param([Parameter(Mandatory)][string]$Exe,[string]$Preview)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$a=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
$svg=[Xml.XmlDocument]::new()
$svg.Load($a.GetManifestResourceStream('Logo.svg'))
$draw=$a.GetType('LogoArt').GetMethod('Draw')
$ico=[IO.BinaryReader]::new($a.GetManifestResourceStream('App.ico'))
$ico.BaseStream.Position=4
$count=$ico.ReadUInt16()
$sizes=for($i=0;$i -lt $count;$i++){
    $ico.BaseStream.Position=6+16*$i
    $n=$ico.ReadByte()
    if($n){$n}else{256}
}
$ico.Dispose()
foreach($n in 16,20,24,28,32,40,48,64,96,128,256){
    if($n -notin $sizes){throw "Missing ICO frame $n"}
}
$sheet=[Drawing.Bitmap]::new(664,304)
$canvas=[Drawing.Graphics]::FromImage($sheet)
$canvas.Clear([Drawing.Color]::FromArgb(32,32,32))
$x=24
foreach($n in 64,96,128,256){
    $rect=[Drawing.Rectangle]::new($x,([int](152-$n/2)),$n,$n)
    $null=$draw.Invoke($null,@($canvas,$svg,$rect))
    $pixel=$sheet.GetPixel(($x+[int]($n*.35)),($rect.Y+[int]($n*121/256)))
    if($pixel.R -lt 215){throw "Arrow missing at $n"}
    $x+=$n+24
}
if($Preview){$sheet.Save($Preview,[Drawing.Imaging.ImageFormat]::Png)}
$canvas.Dispose()
$sheet.Dispose()
"PASS $count ICO frames, 100/150/200/400 percent"
