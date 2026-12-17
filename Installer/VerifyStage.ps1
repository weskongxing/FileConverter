param([Parameter(Mandatory)][ValidateSet('Components','Msi','Setup')][string]$Stage)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/StageFiles.ps1"
. "$PSScriptRoot/StageContent.ps1"
$root="$PSScriptRoot/bin"
$publisher=([xml](Get-Content "$PSScriptRoot/Identity/AppxManifest.xml" -Raw)).Package.Identity.Publisher
if(!$env:SIGNPATH_SUBJECT -or $publisher -cne $env:SIGNPATH_SUBJECT -or $publisher -eq 'CN=weskongxing.FileConverter'){throw 'Unapproved publisher'}
Assert-StageFiles $Stage "$root/$Stage"
Assert-StageFiles $Stage "$root/signed-$Stage"
$copies=foreach($edition in 'Lite','Full'){
    foreach($name in Get-StageNames $Stage $edition){
        $path="$root/signed-$Stage/$edition/$name"
        Assert-StageSignature (Get-AuthenticodeSignature -LiteralPath $path) $publisher
        Assert-StageContent "$root/$Stage/$edition/$name" $path
        $dest=if($Stage -eq 'Setup'){'dist'}elseif($Stage -eq 'Msi' -or $name -like 'Worker-*'){$root}elseif($name -in "FileConverter.exe","Uninstall.exe"){"$root/app$edition"}else{"$root/app$edition/App"}
        @{Source=$path; Target="$dest/$name"}
    }
}
if($Stage -eq 'Setup'){[void](New-Item -ItemType Directory -Force dist)}
foreach($copy in $copies){
    Copy-Item -LiteralPath $copy.Source -Destination $copy.Target -Force
    if((Get-FileHash $copy.Source).Hash -ne (Get-FileHash $copy.Target).Hash){throw 'Stage copy mismatch'}
}
