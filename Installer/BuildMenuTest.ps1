$ErrorActionPreference='Stop'
. "$PSScriptRoot/StageContent.ps1"
$public="$env:RUNNER_TEMP\MenuTrust.cer"
$identity="$env:RUNNER_TEMP\Identity.msix"
$cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new($public)
if($cert.GetCertHashString([Security.Cryptography.HashAlgorithmName]::SHA256) -ne (Get-Content "$PSScriptRoot/MenuSigner.sha256" -Raw).Trim() -or
   (Get-AuthenticodeSignature $identity).SignerCertificate.Thumbprint -ne $cert.Thumbprint){throw 'Unexpected menu signer'}
New-Item -ItemType Directory -Path 'menu-test' | Out-Null
foreach($edition in 'Full','Lite'){
    $params=@{Edition=$edition;MenuCertificate=$public}
    & "$PSScriptRoot/Pack.ps1" @params -Stage Components
    $bin="$PSScriptRoot/bin"
    $app="$bin/app$edition/App"
    Assert-StageContent "$app/Identity.msix" $identity
    Copy-Item $identity "$app/Identity.msix" -Force
    Copy-Item $identity "$bin/Components/$edition/Identity.msix" -Force
    & "$PSScriptRoot/Pack.ps1" @params -Stage Msi
    & "$PSScriptRoot/Pack.ps1" @params -Stage Setup
    $setup=(Get-Item "$bin/Setup/$edition/*.exe").FullName
    foreach($file in @($setup,"$bin/FileConverter-$edition-x64.msi") + @(Get-ChildItem "$bin/Components/$edition" -File -Exclude *.msix | ForEach-Object FullName)){
        if((Get-AuthenticodeSignature $file).SignerCertificate){throw "Unexpected outer signature: $file"}
    }
    foreach($binary in @($setup,"$bin/Worker-$edition.exe")){
        $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary))
        $stream=$assembly.GetManifestResourceStream('MenuTrust.cer')
        if(!$stream){throw 'Missing consent certificate'}
        try{
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash $public).Hash){throw 'Wrong embedded certificate'}
        }finally{$stream.Dispose()}
    }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/InstallerDesktop.ps1 -Exe $setup -StageRoot Installer/bin
    if($LASTEXITCODE){throw 'Setup verification failed'}
    Copy-Item -LiteralPath $setup -Destination menu-test
    (Get-FileHash $setup).Hash+'  '+(Split-Path $setup -Leaf) | Tee-Object -FilePath menu-test/SHA256SUMS.txt -Append
}
& ./tests/Layout.ps1
