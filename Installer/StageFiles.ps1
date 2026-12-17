function Get-StageNames($Stage,$Edition) {
    switch($Stage){
        'Components' {
            'FileConverter.exe','FileConverterShell.dll','Identity.msix','FileConverter.dll','Core.dll',"Worker-$Edition.exe"
            if($Edition -eq 'Lite'){'FileConverter.App.exe'}
        }
        'Msi' {"FileConverter-$Edition-x64.msi"}
        'Setup' {
            $version=([xml](Get-Content "$PSScriptRoot/../version.xml" -Raw)).Version.Latest.Display
            if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
            "FileConverter-$version-$Edition-Setup-x64.exe"
        }
        default {throw 'Unknown stage'}
    }
}

function Assert-StageFiles($Stage,$Directory) {
    $editions=@(Get-ChildItem -LiteralPath $Directory -Force -ErrorAction Stop)
    if($editions.Count -ne 2){throw "Expected two editions in $Directory"}
    foreach($edition in $editions){
        if(!$edition.PSIsContainer -or $edition.Name -cnotin 'Full','Lite' -or $edition.LinkType){throw 'Invalid edition'}
        $expected=@(Get-StageNames $Stage $edition.Name)
        $items=@(Get-ChildItem -LiteralPath $edition.FullName -Force -ErrorAction Stop)
        if($items.Count -ne $expected.Count){throw "Wrong file count in $($edition.FullName)"}
        foreach($item in $items){
            if($item.PSIsContainer -or $item.LinkType -or !$item.Length -or $item.Name -cnotin $expected){throw "Invalid stage file: $item"}
        }
    }
}

function Assert-StageSignature($Signature,$Publisher) {
    if(!$Publisher -or $Signature.Status -ne 'Valid' -or !$Signature.TimeStamperCertificate -or
       $Signature.SignerCertificate.Subject -cne $Publisher){throw 'Missing timestamp or invalid signature or publisher'}
}
