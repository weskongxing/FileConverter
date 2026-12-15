param([string]$SigningThumbprint,[switch]$SkipPublish)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 function Assert-ToolExit([string]$operation){if($LASTEXITCODE -ne 0){throw "$operation failed ($LASTEXITCODE)"}}
 $sdk='C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64'
 if(!(Test-Path bin/tools/wix.exe)){dotnet tool install wix --version 5.0.2 --tool-path bin/tools;Assert-ToolExit 'WiX'}
 if(!$SkipPublish){
    dotnet publish ../src/App -c Release -r win-x64 --self-contained -p:DisableTransitiveFrameworkReferenceDownloads=true -p:WindowsAppSDKSelfContained=true -o bin/full
    Assert-ToolExit 'Publish'
 }
 & ../src/Shell/build.cmd
 Assert-ToolExit 'Shell'
 Copy-Item ../src/Shell/bin/FileConverterShell.dll,../LICENSE.md bin/full -Force
 [xml]$xml=Get-Content bin/full/Settings.default.xml -Raw
 $xml.Settings.ConversionPreset|ForEach-Object {$_.Name+"`t"+($_.InputTypes -join ",")}|Set-Content bin/full/default.tsv -Encoding Unicode
 & "$sdk/makeappx.exe" pack /d Identity /p bin/full/Identity.msix /nv /o
 Assert-ToolExit 'MakeAppx'
 $files=@('bin/full/FileConverter.exe','bin/full/FileConverterShell.dll','bin/full/Identity.msix')
 if($SigningThumbprint){
   if(Test-Path bin/full/DeveloperIdentity){throw 'Use a clean publish directory for production signing'}
   $sign=@('/sha1' ,$SigningThumbprint)
 }else{
   $null=New-Item -ItemType Directory -Force bin/full/DeveloperIdentity
   Copy-Item Identity/AppxManifest.xml,Identity/Logo.png bin/full/DeveloperIdentity -Force
   $key=[Security.Cryptography.RSA]::Create(3072)
   $req=[Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=weskongxing.FileConverter',$key,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
   $oids=[Security.Cryptography.OidCollection]::new()
   $null=$oids.Add([Security.Cryptography.Oid]::new("1.3.6.1.5.5.7.3.3"))
   $req.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($oids,$true))
   $req.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false,$false,0,$true))
   $cert=$req.CreateSelfSigned([DateTimeOffset]::Now.AddMinutes(-15),[DateTimeOffset]::Now.AddMonths(3))
   $tempKey=Join-Path $env:TEMP ([Guid]::NewGuid().ToString()+'.pfx')
   $pass=[Guid]::NewGuid().ToString()
   [IO.File]::WriteAllBytes($tempKey,$cert.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx,$pass))
   [IO.File]::WriteAllBytes("$PSScriptRoot/bin/TestOnly.cer",$cert.RawData)
   $sign=@('/f',$tempKey,'/p',$pass)
 }
 & "$sdk/signtool.exe" sign /fd SHA256 @sign @files
 Assert-ToolExit 'Signing'
 & ./bin/tools/wix.exe build Product.wxs -arch x64 -intermediateFolder bin/obj -o bin/FileConverter-x64.msi
 Assert-ToolExit 'MSI'
 & "$sdk/signtool.exe" sign /fd SHA256 @sign bin/FileConverter-x64.msi
 Assert-ToolExit 'MSI signing'
}finally{
 if($tempKey -and (Test-Path -LiteralPath $tempKey)){Remove-Item -LiteralPath $tempKey}
 Pop-Location
}
