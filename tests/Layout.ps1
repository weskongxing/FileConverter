param([string]$Base='Installer/bin/app')
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../Installer/StageContent.ps1"
foreach($edition in 'Full','Lite'){
    $root=(Resolve-Path "$Base$edition").Path
    $app="$root/App"
    $top=@(Get-ChildItem $root -Force)
    if($top.Count -ne 4 -or (Compare-Object @('App','FileConverter.exe','Uninstall.exe','LICENSE.md') $top.Name)){throw "Unexpected root layout $edition"}
    # Invoke only the matching predicate, never the uninstall entry point.
    $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/Uninstall.exe"))
    $match=$assembly.GetType('Uninstall').GetMethod('Matches',[Reflection.BindingFlags]'NonPublic,Static')
    $code=[guid]::NewGuid().ToString('B')
    if(!$match.Invoke($null,@($root,"$root\",$code,$code)) -or
        $match.Invoke($null,@($root,$app,$code,$code)) -or
        $match.Invoke($null,@($root,$root,$code,[guid]::NewGuid().ToString('B'))) -or
        $match.Invoke($null,@($root,$root,'bad','bad'))){throw 'Uninstall product matching failed'}
    "PASS $edition uninstall product and directory matching"
    $languages=@(Get-ChildItem "$app/Languages" -Directory)
    if(Compare-Object @('en','en-US','zh-CN') $languages.Name){throw 'Unexpected locale directories'}
    $resources=@(Get-ChildItem "$app/Languages" -Recurse -File | Where-Object Name -Match '(\.mui|^Core\.resources\.dll)$')
    if($resources.Count -ne 6){throw 'Unexpected resource count'}
    foreach($item in $resources){
        if($item.Directory.Parent.FullName -ne "$root\App\Languages"){throw "Misplaced resource $item"}
    }
    foreach($locale in 'zh-CN','en-US'){
        foreach($mui in Get-ChildItem "$app/Languages/$locale/*.mui"){
            if((Get-FileHash "$app/$locale/$($mui.Name)").Hash -ne (Get-FileHash $mui.FullName).Hash){throw 'Native MUI mismatch'}
        }
    }
    foreach($name in 'FileConverter.App.exe','FileConverter.App.pri','Core.dll','FileConverterShell.dll','Identity.msix','ffmpeg.exe'){
        if(!(Test-Path "$app/$name" -PathType Leaf)){throw "Missing $name"}
    }
    if((Test-Path "$app/coreclr.dll") -ne ($edition -eq 'Full')){throw 'Runtime mismatch'}
    Assert-StageContent "$app/Identity.msix" "$app/Identity.msix"
    Assert-StageContent "$root/FileConverter.exe" "$root/FileConverter.exe"
    try{
        Assert-StageContent "$root/FileConverter.exe" "$app/FileConverter.App.exe"
        throw 'Wrong binary accepted'
    }catch{if($_.Exception.Message -notlike 'Signed payload differs*'){throw}}
    "PASS $edition layout, $($resources.Count) resources, $(($resources | Measure-Object Length -Sum).Sum) bytes, content mismatch rejected"
}
