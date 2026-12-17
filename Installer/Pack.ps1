param([ValidateSet('Local','Components','Msi','Setup')][string]$Stage='Local',[string]$SigningThumbprint,[switch]$SkipPublish,[ValidatePattern('^app(-[0-9.]+)?$')][string]$PayloadName='app',
      [ValidateSet('Full','Lite')][string]$Edition='Full')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 function Assert-ToolExit([string]$operation){if($LASTEXITCODE -ne 0){throw "$operation failed ($LASTEXITCODE)"}}
 $sdk=(Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" | Sort-Object FullName -Descending | Select-Object -First 1).DirectoryName
 if(!$sdk){throw 'Windows SDK missing'}
 if(!(Test-Path bin/tools/wix.exe)){dotnet tool install wix --version 5.0.2 --tool-path bin/tools;Assert-ToolExit 'WiX'}

 $payload=$PayloadName+$Edition
 $root="bin\$payload"
 $dir="$root\App"
 $publish="../artifacts/$payload-$([guid]::NewGuid().ToString('N'))"
 $version=([xml](Get-Content Identity/AppxManifest.xml -Raw)).Package.Identity.Version
 $release=([xml](Get-Content "$PSScriptRoot/../version.xml" -Raw)).Version.Latest.Display
 $compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 Set-Content bin\SetupVersion.cs ('[assembly: System.Reflection.AssemblyVersion("'+$version+'")]') -Encoding ASCII
 Add-Content bin\SetupVersion.cs ('[assembly: System.Reflection.AssemblyInformationalVersion("'+$release+'")]') -Encoding ASCII
 if($Stage -in 'Local','Components'){
 if(!$SkipPublish){
    $common=@('publish','../src/App','-c','Release','-r','win-x64','-p:DisableTransitiveFrameworkReferenceDownloads=true','-p:WindowsAppSDKSelfContained=true')
    if(Test-Path $root){throw "Use a clean payload name: $root"}
    $contained=if($Edition -eq 'Full'){'true'}else{'false'}
    dotnet @common --self-contained $contained -p:PublishTrimmed=false --artifacts-path "../artifacts/pack$Edition" -o $publish
    Assert-ToolExit 'Publish'
    $null=New-Item -ItemType Directory "$dir/Languages" -Force
    foreach($item in Get-ChildItem $publish -Force){
        if($item.PSIsContainer -and (Get-ChildItem $item.FullName -File | Where-Object Name -Match '\.(mui|resources\.dll)$')){
            if($item.Name -in 'en','en-US','zh-CN'){
                Move-Item -LiteralPath $item.FullName -Destination "$dir/Languages"
            }
        }else{Move-Item -LiteralPath $item.FullName -Destination $dir}
    }
    # Native XAML needs MUI probes adjacent to its DLLs. Keep this pair fixed,
    # independent of future application translations in Languages.
    foreach($locale in 'zh-CN','en-US'){
        $null=New-Item -ItemType Directory "$dir/$locale" -Force
        foreach($mui in Get-ChildItem "$dir/Languages/$locale/*.mui"){
            $null=New-Item -ItemType HardLink -Path "$dir/$locale/$($mui.Name)" -Target $mui.FullName
        }
    }
    Move-Item "$dir/FileConverter.exe" "$dir/FileConverter.App.exe"
    Move-Item "$dir/FileConverter.pri" "$dir/FileConverter.App.pri"
 }
 if(Test-Path "$dir\onnxruntime.dll"){throw 'Stale SDK files. Use a new -PayloadName.'}
 $runtime=(Get-Content "$dir\FileConverter.runtimeconfig.json" -Raw|ConvertFrom-Json).runtimeOptions
 if($Edition -eq 'Lite'){
   if($runtime.framework.name -ne 'Microsoft.NETCore.App' -or $runtime.framework.version -notlike '10.*'){throw 'Unexpected Lite runtime'}
   foreach($file in 'coreclr.dll','hostfxr.dll','System.Private.CoreLib.dll','hostpolicy.dll'){
     if(Test-Path "$dir\$file"){throw "Lite must not contain $file"}
   }
 }elseif(!$runtime.includedFrameworks -or !(Test-Path "$dir\coreclr.dll")){throw 'Missing Full runtime'}
 foreach($file in 'FileConverter.App.exe','FileConverter.App.pri','Languages/en/Core.resources.dll','Languages/zh-CN/Core.resources.dll','Languages/en-US/Microsoft.ui.xaml.dll.mui','Languages/zh-CN/Microsoft.ui.xaml.dll.mui'){
    if(!(Test-Path "$dir/$file")){throw "Missing $file"}
 }
 & $compiler /nologo /target:winexe /platform:x64 /optimize+ /win32icon:..\src\App\App.ico "/out:$root\FileConverter.exe" "/define:$Edition" LiteLauncher.cs bin\SetupVersion.cs
 Assert-ToolExit 'Launcher'
 & $compiler /nologo /target:winexe /platform:x64 /optimize+ /win32icon:..\src\App\App.ico "/out:$root\Uninstall.exe" Uninstall.cs bin\SetupVersion.cs
 Assert-ToolExit 'Uninstaller'
 $vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
 $crt=Get-ChildItem "$vs/VC/Redist/MSVC/*/x64/Microsoft.VC*.CRT/vcruntime140.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
 if(!$crt){throw 'Missing Visual C++ x64 redistributable files'}
 foreach($dll in 'vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll'){
    Copy-Item (Join-Path $crt.DirectoryName $dll) $dir -Force
 }
 & ../src/Shell/build.cmd
 Assert-ToolExit 'Shell'
 Copy-Item ../src/Shell/bin/FileConverterShell.dll $dir -Force
 Copy-Item ../LICENSE.md $root -Force
 [xml]$xml=Get-Content $dir/Settings.default.xml -Raw
 $xml.Settings.ConversionPreset|ForEach-Object {$_.Name+"`t"+($_.InputTypes -join ",")}|Set-Content $dir/default.tsv -Encoding Unicode
 & "$sdk/makeappx.exe" pack /d Identity /p $dir/Identity.msix /nv /o
 Assert-ToolExit 'MakeAppx'
 $files=@("$root/FileConverter.exe","$root/Uninstall.exe","$dir/FileConverterShell.dll","$dir/Identity.msix")
 $files+="$dir\FileConverter.App.exe"
 if($Stage -eq 'Local'){
 if($SigningThumbprint){
   if(Test-Path $dir/DeveloperIdentity){throw 'Use a clean publish directory for production signing'}
   $sign=@('/sha1' ,$SigningThumbprint)
 }else{
   $null=New-Item -ItemType Directory -Force $dir/DeveloperIdentity
   Copy-Item Identity/AppxManifest.xml,Identity/Logo.png $dir/DeveloperIdentity -Force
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
   [IO.File]::WriteAllBytes("$PSScriptRoot/bin/TestOnly-$Edition.cer",$cert.RawData)
   $sign=@('/f',$tempKey,'/p',$pass)
 }
 & "$sdk/signtool.exe" sign /fd SHA256 @sign @files
 Assert-ToolExit 'Signing'
 }
 & $compiler /nologo /target:winexe /platform:x64 /optimize+ "/out:bin\Worker-$Edition.exe" /resource:Identity\AppxManifest.xml,ShellManifest.xml Worker.cs ShellIdentity.cs
 Assert-ToolExit 'Windowless MSI helper'
 if($Stage -eq 'Components'){
    $out=New-Item -ItemType Directory -Force "bin/Components/$Edition"
    Copy-Item ($files+@("$dir/FileConverter.dll","$dir/Core.dll","bin/Worker-$Edition.exe")) $out.FullName
    return
 }
 }
 if($Stage -eq 'Msi' -and (Test-Path "$dir/DeveloperIdentity")){throw 'Development payload cannot be staged'}
 if($Stage -ne 'Setup'){
 $appPri="FileConverter.App.pri"
 & ./bin/tools/wix.exe build Product.wxs -d "PayloadName=$payload" -d "Edition=$Edition" -d "AppPri=$appPri" -arch x64 -intermediateFolder bin/obj$Edition -o bin/FileConverter-$Edition-x64.msi
 Assert-ToolExit 'MSI'
 if($Stage -eq 'Msi'){
    $out=New-Item -ItemType Directory -Force "bin/Msi/$Edition"
    Copy-Item "bin/FileConverter-$Edition-x64.msi" $out.FullName
    return
 }
 & "$sdk/signtool.exe" sign /fd SHA256 @sign bin/FileConverter-$Edition-x64.msi
 Assert-ToolExit 'MSI signing'
 }
 $fileCount=@(Get-ChildItem $root -Recurse -File -Exclude *.pdb).Count
 Set-Content "bin\Count$Edition.cs" "internal static class Payload { internal const int Files=$fileCount; }" -Encoding ASCII
 $setup="bin\FileConverter-$release-$Edition-Setup-x64.exe"
 & $compiler /nologo /target:winexe /platform:x64 /optimize+ /win32icon:..\src\App\App.ico "/resource:bin\FileConverter-$Edition-x64.msi,FileConverter.msi" "/out:$setup" "/define:$Edition" /resource:..\src\App\Logo.svg,Logo.svg /resource:..\src\App\App.ico,App.ico Setup.cs LogoArt.cs "bin\Count$Edition.cs" bin\SetupVersion.cs
 Assert-ToolExit 'Setup EXE'
 if($Stage -eq 'Setup'){
    $out=New-Item -ItemType Directory -Force "bin/Setup/$Edition"
    Copy-Item $setup $out.FullName
    return
 }
 & "$sdk/signtool.exe" sign /fd SHA256 @sign $setup
 Assert-ToolExit 'Setup EXE signing'
}finally{
 if($tempKey -and (Test-Path -LiteralPath $tempKey)){Remove-Item -LiteralPath $tempKey}
 Pop-Location
}
