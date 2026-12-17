param([ValidateSet('Components','Msi','Setup')][string]$Stage)
$ErrorActionPreference='Stop'
$root="$PSScriptRoot/bin"
$publisher=([xml](Get-Content "$PSScriptRoot/Identity/AppxManifest.xml" -Raw)).Package.Identity.Publisher
if(!$env:SIGNPATH_SUBJECT -or $publisher -cne $env:SIGNPATH_SUBJECT -or $publisher -eq 'CN=weskongxing.FileConverter'){throw 'Unapproved publisher'}
foreach($edition in 'Lite','Full'){
    foreach($item in Get-ChildItem "$root/$Stage/$edition" -File){
        $path="$root/signed-$Stage/$edition/$($item.Name)"
        $sig=Get-AuthenticodeSignature -LiteralPath $path
        if($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or $sig.SignerCertificate.Subject -cne $publisher){throw "Invalid signature: $path"}
        $dest=if($Stage -eq 'Setup'){'dist'}elseif($Stage -eq 'Msi' -or $item.Name -like 'Worker-*'){$root}else{"$root/app$edition"}
        if($dest -eq 'dist'){[void](New-Item -ItemType Directory -Force dist)}
        Copy-Item -LiteralPath $path -Destination $dest -Force
    }
}
