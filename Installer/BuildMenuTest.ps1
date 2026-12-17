# Run only on a disposable Windows hosted runner. No PFX, repository secrets or release credentials.
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:FC_RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Hosted Actions runner required'}
$public=Join-Path $env:RUNNER_TEMP 'MenuTrust.cer'
$tool=(Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
function Invoke-MenuSignature([string[]]$Files){
    & $tool sign /q /fd SHA256 /sha1 $cert.Thumbprint @Files
    if($LASTEXITCODE){throw 'Signing failed'}
    foreach($file in $Files){
        if((Get-AuthenticodeSignature -LiteralPath $file).SignerCertificate.Thumbprint -ne $cert.Thumbprint){throw "Signer mismatch $file"}
    }
}
$cert=New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=weskongxing.FileConverter' -KeyExportPolicy NonExportable -KeyLength 3072 -HashAlgorithm SHA256 -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddDays(30)
try {
    [IO.File]::WriteAllBytes($public,$cert.RawData)
    New-Item -ItemType Directory -Path 'menu-test' | Out-Null
    foreach($edition in 'Full','Lite'){
        $params=@{Edition=$edition;MenuCertificate=$public}
        & "$PSScriptRoot/Pack.ps1" @params -Stage Components
        $bin="$PSScriptRoot/bin"
        $root="$bin/app$edition"
        $app="$root/App"
        Invoke-MenuSignature @("$root/FileConverter.exe","$root/Uninstall.exe","$app/FileConverter.App.exe",
            "$app/FileConverter.dll","$app/Core.dll","$app/FileConverterShell.dll","$app/Identity.msix","$bin/Worker-$edition.exe")
        & "$PSScriptRoot/Pack.ps1" @params -Stage Msi
        Invoke-MenuSignature @("$bin/FileConverter-$edition-x64.msi")
        & "$PSScriptRoot/Pack.ps1" @params -Stage Setup
        $setup=(Get-Item "$bin/Setup/$edition/*.exe").FullName
        Invoke-MenuSignature @($setup)
        foreach($binary in @($setup,"$bin/Worker-$edition.exe")){
            $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary))
            $stream=$assembly.GetManifestResourceStream('MenuTrust.cer')
            if(!$stream){throw 'Missing consent certificate'}
            try{
                $hash=(Get-FileHash -InputStream $stream).Hash
                if($hash -ne (Get-FileHash $public).Hash){throw 'Wrong embedded certificate'}
            }finally{$stream.Dispose()}
        }
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/InstallerDesktop.ps1 -Exe $setup
        if($LASTEXITCODE){throw 'Setup verification failed'}
        Copy-Item -LiteralPath $setup -Destination menu-test
        Get-FileHash $setup | Format-List Hash
    }
    & ./tests/Layout.ps1
    "Test signer: $($cert.Thumbprint)"
}finally{
    Remove-Item -LiteralPath $public -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
}
