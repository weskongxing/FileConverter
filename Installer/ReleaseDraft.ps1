param([Parameter(Mandatory)][ValidateSet('Check','Upload','Resume','Publish')][string]$Mode)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/StageFiles.ps1"
. "$PSScriptRoot/DraftPolicy.ps1"
$repo='weskongxing/FileConverter'
$sha=$env:GITHUB_SHA
$id=$env:RELEASE_DRAFT_ID
if($env:GITHUB_REPOSITORY -cne $repo -or $env:GITHUB_REF -cne 'refs/heads/integration' -or
    $id -notmatch '^[1-9][0-9]*$' -or $sha -cnotmatch '^[a-f0-9]{40}$' -or $env:APPROVED -cne $sha){throw 'Review repository, draft and commit'}
$publisher=([xml](Get-Content "$PSScriptRoot/Identity/AppxManifest.xml" -Raw)).Package.Identity.Publisher
$identityOnly=$env:FC_IDENTITY_ONLY -ceq '1'
if($identityOnly){
    if($env:GITHUB_WORKFLOW_REF -cne "$repo/.github/workflows/menu-test.yml@refs/heads/integration" -or
       $publisher -cne 'CN=weskongxing.FileConverter' -or $Mode -eq 'Resume'){throw 'Invalid identity-only workflow'}
}elseif(!$env:SIGNPATH_SUBJECT -or $publisher -cne $env:SIGNPATH_SUBJECT -or $publisher -eq 'CN=weskongxing.FileConverter'){throw 'Review publisher first'}
$v=([xml](Get-Content "$PSScriptRoot/../version.xml" -Raw)).Version.Latest.Display
if($v -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
$headers=@{Authorization="Bearer $env:GH_TOKEN";Accept='application/octet-stream'}
$endpoint="repos/$repo/releases/$id"
function Api {
    $json=gh api @args
    if($LASTEXITCODE){throw 'GitHub API request failed'}
    $json | ConvertFrom-Json
}
function Read-Draft([int]$Count){
    $d=Api $endpoint
    if($Count -eq -1){
        if($d.assets.Count -gt 3){throw 'Too many draft assets'}
        $Count=$d.assets.Count
    }
    Assert-Draft $d $id $sha $v $Count
    if((Api "repos/$repo/git/ref/heads/integration").object.sha -cne $sha){throw 'Branch changed'}
    $tags=Api "repos/$repo/git/matching-refs/tags/v$v"
    if($tags.ref -ccontains "refs/tags/v$v"){throw 'Tag already exists'}
    return $d
}
if($Mode -eq 'Check'){
    $null=Read-Draft 0
    "VERSION=$v" >> $env:GITHUB_ENV
    return
}
$names=@((Get-StageNames Setup Lite),(Get-StageNames Setup Full),'SHA256SUMS.txt')
if($Mode -in 'Upload','Resume'){
    $existing=if($Mode -eq 'Resume'){Read-Draft -1}else{Read-Draft 0}
    if($Mode -eq 'Resume'){
        if($env:RECOVERY_SHA256 -notmatch '^[a-fA-F0-9]{64}$' -or
           (Get-FileHash dist/SHA256SUMS.txt).Hash -ne $env:RECOVERY_SHA256){throw 'Recovery requires original checksum digest'}
        $manifest=@(Get-Content dist/SHA256SUMS.txt)
        if($manifest.Count -ne 2){throw 'Unexpected recovery manifest'}
        foreach($name in $names[0..1]){
            if($manifest -cnotcontains ((Get-FileHash "dist/$name").Hash+'  '+$name)){throw 'Local installer changed'}
            Assert-StageSignature (Get-AuthenticodeSignature "dist/$name") $publisher
            gh attestation verify "dist/$name" -R $repo --source-digest $sha --source-ref refs/heads/integration --signer-workflow "$repo/.github/workflows/windows.yml"
            if($LASTEXITCODE){throw 'Recovery provenance mismatch'}
        }
        foreach($asset in $existing.assets){
            if($asset.name -cnotin $names -or $asset.state -ne 'uploaded' -or
               @($existing.assets.Where({$_.name -ceq $asset.name})).Count -ne 1 -or
               $asset.digest -ne "sha256:$((Get-FileHash -LiteralPath ('dist/'+$asset.name)).Hash)"){throw 'Existing asset mismatch'}
        }
    }
    if(@(Get-ChildItem dist -Force).Count -ne 3){throw 'Unexpected assets'}
    foreach($name in $names){
        if($existing.assets.name -ccontains $name){continue}
        $file=Get-Item -LiteralPath "dist/$name"
        if(!$file.Length -or $file.LinkType){throw 'Invalid asset'}
        $null=Invoke-WebRequest -Method Post -Uri "https://uploads.github.com/$endpoint/assets?name=$name" -Headers @{Authorization=$headers.Authorization;Accept='application/json'} -ContentType 'application/octet-stream' -InFile $file.FullName
    }
}else{
    if($env:ACCEPTED_SHA256 -notmatch '^[a-fA-F0-9]{64}$'){throw 'Provide the tested checksums file hash'}
    $null=New-Item -ItemType Directory dist
}
$d=Read-Draft 3
foreach($name in $names){
    $asset=@($d.assets | Where-Object name -CEQ $name)
    if($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded'){throw 'Unexpected draft assets'}
    if($Mode -eq 'Publish'){
        Invoke-WebRequest -Uri "https://api.github.com/repos/$repo/releases/assets/$($asset[0].id)" -Headers $headers -OutFile "dist/$name"
    }
    $hash=(Get-FileHash "dist/$name").Hash
    if($asset[0].digest -ne "sha256:$hash"){throw 'Remote digest mismatch'}
}
$accepted=(Get-FileHash dist/SHA256SUMS.txt).Hash
if($Mode -in 'Upload','Resume'){
    "Draft ready for isolated tests. SHA256SUMS.txt SHA-256 = $accepted"
    return
}
if($accepted -ne $env:ACCEPTED_SHA256){throw 'Unreviewed checksums'}
$lines=@(Get-Content dist/SHA256SUMS.txt)
if($lines.Count -ne 2){throw 'Invalid checksums'}
foreach($name in $names[0..1]){
    $file="dist/$name"
    if($lines -notcontains ((Get-FileHash $file).Hash+'  '+$name)){throw 'Unreviewed installer'}
    $workflow='windows.yml'
    if($identityOnly){
        $workflow='menu-test.yml'
        if((Get-AuthenticodeSignature $file).SignerCertificate){throw 'Unexpected installer signature'}
    }else{Assert-StageSignature (Get-AuthenticodeSignature $file) $publisher}
    gh attestation verify $file -R $repo --source-digest $sha --source-ref refs/heads/integration --signer-workflow "$repo/.github/workflows/$workflow"
    if($LASTEXITCODE){throw 'Attestation verification failed'}
}
$again=Read-Draft 3
foreach($asset in $d.assets){
    if(!$again.assets.Where({$_.id -eq $asset.id -and $_.digest -eq $asset.digest})){throw 'Assets changed'}
}
$result=Api $endpoint -X PATCH -f "tag_name=v$v" -f "target_commitish=$sha" -F draft=false -F prerelease=false
if($result.draft -or $result.tag_name -cne "v$v" -or (Api "repos/$repo/git/ref/tags/v$v").object.sha -cne $sha){throw 'Check publication manually'}
