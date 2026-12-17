param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference='Stop'
# Read the embedded MSI without installing or invoking any custom action.
$setup=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
$display=([xml](Get-Content "$PSScriptRoot/../version.xml" -Raw)).Version.Latest.Display
if((Get-Item $Exe).VersionInfo.ProductVersion -cne $display){throw 'Incorrect setup display version'}
"PASS display version = $display"
$msi=Join-Path $env:TEMP ("fc-desktop-"+[Guid]::NewGuid()+".msi")
$stream=$setup.GetManifestResourceStream('FileConverter.msi')
try{
    $file=[IO.File]::Open($msi,[IO.FileMode]::CreateNew)
    try{$stream.CopyTo($file)}finally{$file.Dispose()}
    $installer=New-Object -ComObject WindowsInstaller.Installer
    $db=$installer.OpenDatabase($msi,0)
    $expected=@{MSIRESTARTMANAGERCONTROL='Disable';REBOOT='ReallySuppress';ProductVersion=$setup.GetName().Version.ToString(3)}
    foreach($key in $expected.Keys){
        $view=$db.OpenView("SELECT Value FROM Property WHERE Property='$key'")
        try{
            $view.Execute()
            $record=$view.Fetch()
            if(!$record -or $record.StringData(1) -cne $expected[$key]){throw "Unexpected $key"}
            "PASS $key = $($expected[$key])"
        }finally{
            $view.Close()
            [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
        }
    }
}finally{
    $stream.Dispose()
    if($db){[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)}
    if($file){Remove-Item -LiteralPath $msi -Force}
}
