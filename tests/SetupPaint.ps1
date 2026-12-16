param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
[Windows.Forms.Application]::EnableVisualStyles()
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
foreach($lang in 'zh-CN','en-US'){
    [Threading.Thread]::CurrentThread.CurrentUICulture=$lang
    $form=[Activator]::CreateInstance($assembly.GetType('Wizard'),[Reflection.BindingFlags]'Instance,NonPublic',$null,@($false,$false),$null)
    try{
        $form.Show()
        $panel=$form.Controls|Where-Object {$_ -is [Windows.Forms.Panel]}
        $rows=@($panel.Controls|Where-Object {$_ -is [Windows.Forms.RadioButton]})
        if($rows.Count -ne 3){throw 'Missing options'}
        foreach($index in (0,2,1,0,1,2)*3){
            $rows[$index].Checked=$true
            [Windows.Forms.Application]::DoEvents()
            if(@($rows|Where-Object Checked).Count -ne 1){throw 'Invalid selection'}
            foreach($row in $rows){
                $paint=$row.GetType().GetMethod('OnPaint',[Reflection.BindingFlags]'Instance,NonPublic')
                $images=foreach($color in [Drawing.Color]::Black,[Drawing.Color]::Magenta){
                    $bmp=[Drawing.Bitmap]::new($row.Width,$row.Height)
                    $g=[Drawing.Graphics]::FromImage($bmp)
                    $stream=[IO.MemoryStream]::new()
                    try{
                        $g.Clear($color)
                        $null=$paint.Invoke($row,@([Windows.Forms.PaintEventArgs]::new($g,$row.ClientRectangle)))
                        $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
                        [Convert]::ToBase64String($stream.ToArray())
                    }finally{$stream.Dispose();$g.Dispose();$bmp.Dispose()}
                }
                if($images.Count -ne 2){throw "bad count $($images.Count)"};if($images[0] -cne $images[1]){throw "Stale background in $lang row $($row.Text)"}
            }
        }
        "PASS $lang 18 switches"
    }finally{$form.Dispose()}
}
