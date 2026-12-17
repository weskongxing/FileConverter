# The only step with access to the environment secret. Run before restoring dependencies.
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:FC_RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$env:FC_MENU_IDENTITY){throw 'Missing hosted signing context'}
$bytes=[Convert]::FromBase64String($env:FC_MENU_IDENTITY)
Remove-Item Env:FC_MENU_IDENTITY
$cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new($bytes,'',[Security.Cryptography.X509Certificates.X509KeyStorageFlags]::PersistKeySet)
[Array]::Clear($bytes,0,$bytes.Length)
$fingerprint=$cert.GetCertHashString([Security.Cryptography.HashAlgorithmName]::SHA256)
if(!$cert.HasPrivateKey -or $fingerprint -ne (Get-Content "$PSScriptRoot/MenuSigner.sha256" -Raw).Trim() -or
   $cert.Subject -cne 'CN=weskongxing.FileConverter' -or $cert.NotBefore -gt (Get-Date) -or
   $cert.NotAfter -lt (Get-Date).AddDays(90)){throw 'Invalid menu identity or rotation required'}
$store=[Security.Cryptography.X509Certificates.X509Store]::new('My','CurrentUser')
$store.Open('ReadWrite')
try{
    $store.Add($cert)
    $sdk=(Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" | Sort-Object FullName -Descending | Select-Object -First 1).DirectoryName
    $package="$env:RUNNER_TEMP\Identity.msix"
    & "$sdk\makeappx.exe" pack /d "$PSScriptRoot\Identity" /p $package /nv /o
    if($LASTEXITCODE){throw 'Package failed'}
    & "$sdk\signtool.exe" sign /fd SHA256 /sha1 $cert.Thumbprint /tr http://timestamp.digicert.com /td SHA256 $package
    if($LASTEXITCODE){throw 'Timestamped identity signature failed'}
    $signature=Get-AuthenticodeSignature $package
    if($signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint -or !$signature.TimeStamperCertificate){throw 'Signer or timestamp missing'}
    [IO.File]::WriteAllBytes("$env:RUNNER_TEMP\MenuTrust.cer",$cert.RawData)
    "Menu signer SHA256 $fingerprint thumbprint $($cert.Thumbprint) expires $($cert.NotAfter.ToUniversalTime().ToString('u'))"
}finally{
    $store.Close()
    Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
    $cert.Dispose()
}
