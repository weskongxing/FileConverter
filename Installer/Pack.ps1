param([string]$SigningThumbprint,[switch]$SkipPublish,[ValidatePattern('^app(-[0-9.]+)?$')][string]$PayloadName='app')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 function Assert-ToolExit([string]$operation){if($LASTEXITCODE -ne 0){throw "$operation failed ($LASTEXITCODE)"}}
 $sdk='C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64'
 if(!(Test-Path bin/tools/wix.exe)){dotnet tool install wix --version 5.0.2 --tool-path bin/tools;Assert-ToolExit 'WiX'}
 if(!$SkipPublish){
    dotnet publish ../src/App -c Release -r win-x64 --self-contained -p:DisableTransitiveFrameworkReferenceDownloads=true -p:WindowsAppSDKSelfContained=true -o bin/$PayloadName
    Assert-ToolExit 'Publish'
 }
 if(Test-Path bin/$PayloadName/onnxruntime.dll){throw 'Stale SDK files. Publish into a clean -PayloadName app-<version> directory.'}
 $vs=& "$env:ProgramFiles (x86)\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
 $crt=Get-ChildItem "$vs/VC/Redist/MSVC/*/x64/Microsoft.VC*.CRT/vcruntime140.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
 if(!$crt){throw 'Missing Visual C++ x64 redistributable files'}
 foreach($dll in 'vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll'){
    Copy-Item (Join-Path $crt.DirectoryName $dll) bin/$PayloadName -Force
 }
 & ../src/Shell/build.cmd
 Assert-ToolExit 'Shell'
 Copy-Item ../src/Shell/bin/FileConverterShell.dll,../LICENSE.md bin/$PayloadName -Force
 [xml]$xml=Get-Content bin/$PayloadName/Settings.default.xml -Raw
 $xml.Settings.ConversionPreset|ForEach-Object {$_.Name+"`t"+($_.InputTypes -join ",")}|Set-Content bin/$PayloadName/default.tsv -Encoding Unicode
 & "$sdk/makeappx.exe" pack /d Identity /p bin/$PayloadName/Identity.msix /nv /o
 Assert-ToolExit 'MakeAppx'
 $files=@("bin/$PayloadName/FileConverter.exe","bin/$PayloadName/FileConverterShell.dll","bin/$PayloadName/Identity.msix")
 if($SigningThumbprint){
   if(Test-Path bin/$PayloadName/DeveloperIdentity){throw 'Use a clean publish directory for production signing'}
   $sign=@('/sha1' ,$SigningThumbprint)
 }else{
   $null=New-Item -ItemType Directory -Force bin/$PayloadName/DeveloperIdentity
   Copy-Item Identity/AppxManifest.xml,Identity/Logo.png bin/$PayloadName/DeveloperIdentity -Force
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
 & ./bin/tools/wix.exe build Product.wxs -d "PayloadName=$PayloadName" -arch x64 -intermediateFolder bin/obj -o bin/FileConverter-x64.msi
 Assert-ToolExit 'MSI'
 & "$sdk/signtool.exe" sign /fd SHA256 @sign bin/FileConverter-x64.msi
 Assert-ToolExit 'MSI signing'
 $version=([xml](Get-Content Identity/AppxManifest.xml -Raw)).Package.Identity.Version
 Set-Content bin\SetupVersion.cs ('[assembly: System.Reflection.AssemblyVersion("'+$version+'")]') -Encoding ASCII
 $setup="bin\FileConverter-$($version -replace '\.0$','')-Setup-x64.exe"
 & "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:..\src\App\App.ico /resource:bin\FileConverter-x64.msi,FileConverter.msi "/out:$setup" Setup.cs bin\SetupVersion.cs
 Assert-ToolExit 'Setup EXE'
 & "$sdk/signtool.exe" sign /fd SHA256 @sign $setup
 Assert-ToolExit 'Setup EXE signing'
}finally{
 if($tempKey -and (Test-Path -LiteralPath $tempKey)){Remove-Item -LiteralPath $tempKey}
 Pop-Location
}
