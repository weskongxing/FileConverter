param([Parameter(Mandatory)][string]$Exe,[string]$Screenshot)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
[Windows.Forms.Application]::EnableVisualStyles()
$a=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
$f=[Activator]::CreateInstance($a.GetType('Wizard'),[Reflection.BindingFlags]'Instance,NonPublic',$null,@($false,$false),$null)
$other=New-Object Windows.Forms.Form
try{
    $f.Show()
    $panel=$f.Controls|Where-Object {$_ -is [Windows.Forms.Panel]}
    $panel.Controls[2].Checked=$true
    $other.Show()
    $other.Activate()
    [Windows.Forms.Application]::DoEvents()
    if($f.ContainsFocus -or $f.BackColor.R -gt 100){throw 'Expected an inactive dark setup window'}
    $buttons=@($f.Controls)+@($panel.Controls)|Where-Object {$_ -is [Windows.Forms.Button] -and $_.Visible}
    if($buttons.Count -ne 3){throw 'Missing buttons'}
    $b=[Drawing.Bitmap]::new($f.Width,$f.Height)
    $f.DrawToBitmap($b,[Drawing.Rectangle]::new(0,0,$f.Width,$f.Height))
    $origin=$f.PointToScreen([Drawing.Point]::Empty)
    foreach($btn in $buttons){
        $pt=$btn.PointToScreen([Drawing.Point]::Empty)
        foreach($x in 0..($btn.Width-1)){
            foreach($y in 0,1,($btn.Height-2),($btn.Height-1)){
                $c=$b.GetPixel(($pt.X-$f.Left+$x),($pt.Y-$f.Top+$y))
                if($c.R -gt 220 -and $c.G -gt 220 -and $c.B -gt 220){throw "White edge on $($btn.Text)"}
            }
        }
        "PASS inactive $($btn.Text)"
    }
    if($Screenshot){
        $crop=$b.Clone([Drawing.Rectangle]::new(($origin.X-$f.Left),($origin.Y-$f.Top),$f.ClientSize.Width,$f.ClientSize.Height),$b.PixelFormat)
        $crop.Save($Screenshot,[Drawing.Imaging.ImageFormat]::Png)
        $crop.Dispose()
    }
}finally{
    if($b){$b.Dispose()}
    $other.Dispose()
    $f.Dispose()
}
