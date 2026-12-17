param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App\FileConverter.App.exe'
foreach($case in 'broken','future','missing'){
    $env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-settings-"+[guid]::NewGuid()))).FullName
    $file=Join-Path $env:FC_TEST_HOME 'Settings.user.xml'
    $request=New-Item -ItemType Directory -Path "$env:FC_TEST_HOME/Requests"
    $expired=New-Item -Type File -Path "$request/$([guid]::NewGuid().ToString('B')).txt"
    $expired.LastWriteTimeUtc=[datetime]::UtcNow.AddDays(-2)
    $other=New-Item -Type File -Path "$request/other.txt"
    $other.LastWriteTimeUtc=$expired.LastWriteTimeUtc
    if($case -ne 'missing'){
        $xml=if($case -eq 'broken'){'<Settings invalid'}else{'<Settings SerializationVersion="99"><Future/></Settings>'}
        Set-Content -LiteralPath $file -Value $xml
        $before=(Get-FileHash $file).Hash
    }
    $proc=Start-Process -FilePath $child -ArgumentList '--settings' -WindowStyle Hidden -PassThru
    try{
        for($i=0;$i -lt 100;$i++){
            Start-Sleep -Milliseconds 150
            $proc.Refresh()
            if($proc.HasExited){throw "Unexpected exit $($proc.ExitCode)"}
            if($proc.MainWindowHandle -ne [IntPtr]::Zero -and !(Test-Path $expired.FullName)){break}
        }
        if($proc.MainWindowHandle -eq [IntPtr]::Zero -or (Test-Path $expired.FullName) -or !(Test-Path $other.FullName)){throw 'Request cleanup failure'}
        if($case -eq 'future'){
            if((Get-FileHash $file).Hash -ne $before){throw 'Overwrote newer XML'}
        }else{
            if(([xml](Get-Content $file -Raw)).Settings.SerializationVersion -ne '4'){throw 'Invalid recovery'}
            if($case -eq 'broken'){
                $backup=@(Get-ChildItem "$file.*.bak")
                if($backup.Count -ne 1 -or (Get-FileHash $backup[0].FullName).Hash -ne $before){throw 'Invalid backup'}
            }
        }
    }finally{
        if(!$proc.HasExited){$null=$proc.CloseMainWindow();if(!$proc.WaitForExit(6000)){throw 'Did not exit'}}
    }
    if($proc.ExitCode){throw "Unexpected shutdown $($proc.ExitCode)"}
    "PASS $case XML and selective expiry"
}
