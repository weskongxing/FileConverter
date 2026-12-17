function Assert-Draft($Draft,$Id,$Sha,$Version,$Count){
    if(!$Draft -or $Draft.id -ne $Id -or $Draft.draft -ne $true -or $Draft.target_commitish -cne $Sha -or
        $Draft.name -cne "File Converter $Version" -or $null -eq $Draft.assets -or $Draft.assets.Count -ne $Count -or
        ($Draft.tag_name -cne "v$Version" -and $Draft.tag_name -cnotmatch '^untagged-[a-f0-9]+$')){
        throw 'Review draft identity, title, target, tag and assets'
    }
}
