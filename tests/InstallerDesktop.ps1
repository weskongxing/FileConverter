param([Parameter(Mandatory)][string]$Exe,[string]$StageRoot,[switch]$Signed)
$ErrorActionPreference='Stop'
# Read the embedded MSI without installing or invoking any custom action.
$setup=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
$display=([xml](Get-Content "$PSScriptRoot/../version.xml" -Raw)).Version.Latest.Display
if((Get-Item $Exe).VersionInfo.ProductVersion -cne $display){throw 'Incorrect setup display version'}
"PASS display version = $display"
$msi=Join-Path $env:TEMP ("fc-desktop-"+[Guid]::NewGuid()+".msi")
$work=$null
$stream=$setup.GetManifestResourceStream('FileConverter.msi')
try{
    $file=[IO.File]::Open($msi,[IO.FileMode]::CreateNew)
    try{$stream.CopyTo($file)}finally{$file.Dispose()}
    if($StageRoot){
        . "$PSScriptRoot/../Installer/StageFiles.ps1"
        if((Split-Path $Exe -Leaf) -notmatch '-(Full|Lite)-Setup-x64\.exe$'){throw 'Missing edition'}
        $edition=$Matches[1]
        $prefix=if($Signed){'signed-'}else{''}
        $expectedMsi="$StageRoot/$($prefix)Msi/$edition/FileConverter-$edition-x64.msi"
        if((Get-FileHash $msi).Hash -ne (Get-FileHash $expectedMsi).Hash){throw 'Embedded MSI mismatch'}
        $work=New-Item -ItemType Directory -Path "$msi.inspect"
        & "$StageRoot/tools/wix.exe" msi decompile $msi -o "$work/package.wxs" -x "$work/extract"
        if($LASTEXITCODE){throw 'Payload inspection failed'}
        $xml=[xml](Get-Content "$work/package.wxs" -Raw -Encoding UTF8)
        $registration=$xml.SelectNodes("//*[local-name()='RegistryValue' and @Name='ProductCode' and @Value='[ProductCode]']")
        if($registration.Count -ne 1){throw 'Missing MSI product code registration'}
        foreach($name in Get-StageNames Components $edition){
            if($name -like 'Worker-*'){
                $embedded="$work/extract/Binary/Worker"
            }else{
                $nodes=$xml.SelectNodes("//*[local-name()='File' and @Name='$name']")
                if($nodes.Count -ne 1){throw "Missing or duplicate $name"}
                $embedded="$work/extract/File/$($nodes[0].Id)"
            }
            $expectedFile="$StageRoot/$($prefix)Components/$edition/$name"
            if((Get-FileHash $embedded).Hash -ne (Get-FileHash $expectedFile).Hash){throw "Payload mismatch: $name"}
        }
        "PASS $edition embedded MSI and components"
    }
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
    if($work -and $work.FullName -eq "$msi.inspect"){Remove-Item -LiteralPath $work.FullName -Recurse -Force}
    if($file){Remove-Item -LiteralPath $msi -Force}
}
