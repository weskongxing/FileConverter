# Run in a child pwsh process. No remote calls or real signing credentials.
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$env:GITHUB_REPOSITORY='weskongxing/FileConverter'
$env:GITHUB_REF='refs/heads/integration'
$env:GITHUB_SHA=$env:APPROVED='a'*40
$env:RELEASE_DRAFT_ID='123'
$env:SIGNPATH_SUBJECT='CN=Fixture'
$env:GH_TOKEN='fixture'
$env:GITHUB_ENV="$root/env.txt"
$draft=@{id=123;name='File Converter 1.0.0';draft=$true;tag_name='untagged-abc';target_commitish=$env:GITHUB_SHA;assets=@()}
$uploads=@{}
function gh {
    $global:LASTEXITCODE=0
    if($args[0] -eq 'attestation'){return}
    if($args[0] -ne 'api'){throw 'Unexpected command'}
    switch($args[1]){
        'repos/weskongxing/FileConverter/releases/123' {
            if($args -contains 'PATCH'){
                if($args -notcontains 'tag_name=v1.0.0' -or $args -notcontains 'draft=false'){throw 'Invalid PATCH'}
                $draft.draft=$false
                $draft.tag_name='v1.0.0'
            }
            $draft | ConvertTo-Json -Depth 5
        }
        'repos/weskongxing/FileConverter/git/ref/heads/integration' { @{object=@{sha=$env:GITHUB_SHA}}|ConvertTo-Json }
        'repos/weskongxing/FileConverter/git/ref/tags/v1.0.0' { @{object=@{sha=$env:GITHUB_SHA}}|ConvertTo-Json }
        'repos/weskongxing/FileConverter/git/matching-refs/tags/v1.0.0' {'[]'}
        default {throw 'Unexpected endpoint'}
    }
}
function Invoke-WebRequest($Uri,$Headers,$Method,$ContentType,$InFile,$OutFile){
    if($Method -eq 'Post'){
        if($Headers.Accept -ne 'application/json' -or $ContentType -ne 'application/octet-stream'){throw 'Invalid release upload headers'}
        $id=[string]($uploads.Count+1)
        $uploads[$id]=[IO.File]::ReadAllBytes($InFile)
        $draft.assets+=@{name=($Uri -split '=')[-1];id=$id;digest="sha256:$((Get-FileHash $InFile).Hash)";state='uploaded'}
    }else{
        [IO.File]::WriteAllBytes($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutFile),$uploads[($Uri -split '/')[-1]])
    }
}
function Get-AuthenticodeSignature { @{Status='Valid';TimeStamperCertificate=$true;SignerCertificate=@{Subject='CN=Fixture'}} }
$null=New-Item -Type Directory "$root/Installer/Identity" -Force
Push-Location $root
try{
    Copy-Item "$PSScriptRoot/../Installer/*.ps1" Installer
    Set-Content Installer/Identity/AppxManifest.xml '<Package><Identity Publisher="CN=Fixture"/></Package>'
    Set-Content version.xml '<Version><Latest Display="1.0.0"/></Version>'
    ./Installer/ReleaseDraft.ps1 Check
    $null=New-Item -Type Directory dist
    foreach($edition in 'Lite','Full'){
        $name="FileConverter-1.0.0-$edition-Setup-x64.exe"
        Set-Content "dist/$name" $edition
        (Get-FileHash "dist/$name").Hash+'  '+$name >> dist/SHA256SUMS.txt
    }
    ./Installer/ReleaseDraft.ps1 Upload
    if(!$draft.draft -or $uploads.Count -ne 3){throw 'Premature publication or incomplete draft'}
    $expected=(Get-FileHash dist/SHA256SUMS.txt).Hash
    $env:RECOVERY_SHA256=$expected
    foreach($count in 1,2,3){
        $draft.assets=@($draft.assets | Select-Object -First $count)
        foreach($k in @($uploads.Keys)){if([int]$k -gt $count){$uploads.Remove($k)}}
        $original=$draft.assets[0].digest
        $draft.assets[0].digest='bad'
        try{./Installer/ReleaseDraft.ps1 Resume;throw 'Wrong file accepted'}catch{if($_.Exception.Message -ne 'Existing asset mismatch'){throw}}
        $draft.assets[0].digest=$original
        ./Installer/ReleaseDraft.ps1 Resume
        if(!$draft.draft -or $uploads.Count -ne 3){throw 'Resume failed'}
    }
    Rename-Item dist uploaded
    $env:ACCEPTED_SHA256='0'*64
    try{./Installer/ReleaseDraft.ps1 Publish;throw 'Bad digest accepted'}catch{if($_.Exception.Message -ne 'Unreviewed checksums'){throw}}
    if(!$draft.draft){throw 'Published with bad digest'}
    Rename-Item dist rejected
    $env:ACCEPTED_SHA256=$expected
    ./Installer/ReleaseDraft.ps1 Publish
    if($draft.draft){throw 'Publication failed'}
    'PASS simulated signing gate, draft upload, rejection and publication'
}finally{
    Pop-Location
    if((Split-Path $root -Leaf) -as [guid]){Remove-Item -LiteralPath $root -Recurse -Force}
}
