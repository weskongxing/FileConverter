# Compare the build payload, independently of the signature/trust checks in VerifyStage.
function Get-PePayload([string]$Path){
    $bytes=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Path).Path)
    $pe=[BitConverter]::ToInt32($bytes,60)
    if([BitConverter]::ToUInt32($bytes,$pe) -ne 0x4550){throw 'Invalid PE signature'}
    $optional=$pe+24
    $directory=switch([BitConverter]::ToUInt16($bytes,$optional)){
        0x10b {96}
        0x20b {112}
        default {throw 'Unknown PE architecture'}
    }
    $cert=$optional+$directory+32
    $offset=[BitConverter]::ToUInt32($bytes,$cert)
    $size=[BitConverter]::ToUInt32($bytes,($cert+4))
    if($size){
        if($offset -lt $cert+8 -or $offset+$size -ne $bytes.Length){throw 'Unexpected certificate location'}
        [Array]::Resize([ref]$bytes,[int]$offset)
    }
    [Array]::Clear($bytes,($optional+64),4)
    [Array]::Clear($bytes,$cert,8)
    # Authenticode aligns the certificate table on eight bytes.
    if($bytes.Length%8){[Array]::Resize([ref]$bytes,($bytes.Length+8-$bytes.Length%8))}
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
}

function Get-IdentityPayload([string]$Path){
    $zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
    try{
        foreach($entry in $zip.Entries | Sort-Object FullName){
            if($entry.FullName -in 'AppxSignature.p7x','[Content_Types].xml'){continue}
            $stream=$entry.Open()
            try{$entry.FullName+' '+[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
            finally{$stream.Dispose()}
        }
    }finally{$zip.Dispose()}
}

function Get-MsiPayload([string]$Path){
    $source=(Resolve-Path -LiteralPath $Path).Path
    $work=[IO.Directory]::CreateTempSubdirectory('fc-compare-')
    Push-Location $work.FullName
    try{
        & "$PSScriptRoot/bin/tools/wix.exe" msi decompile $source -o package.wxs -x extract | Out-Null
        if($LASTEXITCODE){throw 'MSI comparison failed'}
        (Get-Content package.wxs -Raw).Replace($work.FullName,'<work>')
        foreach($file in Get-ChildItem extract -Recurse -File | Sort-Object FullName){
            $file.FullName.Substring($work.FullName.Length)+' '+(Get-FileHash -LiteralPath $file.FullName).Hash
        }
    }finally{
        Pop-Location
        if($work.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and $work.Name.StartsWith('fc-compare-')){
            Remove-Item -LiteralPath $work.FullName -Recurse -Force
        }
    }
}

function Assert-StageContent([string]$Original,[string]$Returned){
    $reader=switch([IO.Path]::GetExtension($Original)){
        '.msix' {'Get-IdentityPayload'}
        '.msi' {'Get-MsiPayload'}
        '.exe' {'Get-PePayload'}
        '.dll' {'Get-PePayload'}
        default {throw 'Unknown signed file format'}
    }
    $before=(& $reader $Original) -join "`n"
    $after=(& $reader $Returned) -join "`n"
    if(!$before -or $before -cne $after){throw "Signed payload differs from reviewed build: $Original"}
}
