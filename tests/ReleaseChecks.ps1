$ErrorActionPreference='Stop'
. "$PSScriptRoot/../Installer/StageFiles.ps1"
function Reject([scriptblock]$test){
    try{& $test}catch{return}
    throw "Expected failure: $test"
}
$root=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
try{
    foreach($stage in 'Components','Msi','Setup'){
        $dir="$root/$stage"
        foreach($e in 'Full','Lite'){
            $null=New-Item -Type Directory "$dir/$e" -Force
            foreach($name in Get-StageNames $stage $e){Set-Content "$dir/$e/$name" data}
        }
        Assert-StageFiles $stage $dir
        foreach($item in Get-ChildItem "$dir/*/*" -File){
            $path=$item.FullName
            Clear-Content $path
            Reject {Assert-StageFiles $stage $dir}
            Remove-Item -LiteralPath $path
            Reject {Assert-StageFiles $stage $dir}
            Set-Content $path data
        }
        Set-Content "$dir/Full/extra.exe" extra
        Reject {Assert-StageFiles $stage $dir}
        Remove-Item -LiteralPath "$dir/Full/extra.exe"
        Get-ChildItem "$dir/Lite" -File | Remove-Item
        Reject {Assert-StageFiles $stage $dir}
        "PASS $stage inventory"
    }
    $sig=@{Status='Valid';TimeStamperCertificate=$true;SignerCertificate=@{Subject='expected'}}
    Assert-StageSignature $sig expected
    Reject {Assert-StageSignature $sig wrong}
    $sig.TimeStamperCertificate=$null
    Reject {Assert-StageSignature $sig expected}
    'PASS signature policy'
}finally{
    if((Split-Path $root -Leaf) -as [guid]){Remove-Item -LiteralPath $root -Recurse -Force}
}

. "$PSScriptRoot/../Installer/DraftPolicy.ps1"
$d=@{id=123;draft=$true;name='File Converter 1.0.0';target_commitish='approved';tag_name='untagged-abcdef';assets=@()}
Assert-Draft $d 123 approved '1.0.0' 0
$d.tag_name='v1.0.0'
Assert-Draft $d 123 approved '1.0.0' 0
Reject {Assert-Draft $d 123 stale '1.0.0' 0}
Reject {Assert-Draft $d 124 approved '1.0.0' 0}
Reject {Assert-Draft $d 123 approved '1.0.0' 3}
$d.draft=$false
Reject {Assert-Draft $d 123 approved '1.0.0' 0}
'PASS draft policy'
