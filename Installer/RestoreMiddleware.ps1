$ErrorActionPreference='Stop'
$revision='5dce6c0980635e3a6ae8d8acff235bcc9b1441a4'
$files=@{
    'Middleware/Ripper.dll'='228737ea045f98cf6f400e06e932d17f3a9e15e1c738f1d8a083a469daf76bd1'
    'Middleware/ffmpeg/ffmpeg.exe'='5af82a0d4fe2b9eae211b967332ea97edfc51c6b328ca35b827e73eac560dc0d'
    'Middleware/gs/gsdll64.dll'='f96834ba3dc32f81b6a70b11d894f3e495866e386f0e575be6f2acff0f0493b5'
    'Middleware/gs/gswin64c.exe'='0772e280480805c8d8277db2ff2ac56eca17c733835ccf1ab3a31150e75853b7'
    'Middleware/yeti.mmedia.dll'='066d8ec5867f30d7c9e36aee58b3cfac89610ea072bac6e26684915f9d4380b4'
}
foreach($name in $files.Keys){
    $path=Join-Path "$PSScriptRoot/.." $name
    if(!(Test-Path -LiteralPath $path)){
        [void][IO.Directory]::CreateDirectory((Split-Path $path))
        $temp=$path+'.'+[guid]::NewGuid()+'.tmp'
        try{
            Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/Tichau/FileConverter/$revision/$name" -OutFile $temp
            if((Get-FileHash $temp).Hash -ne $files[$name]){throw "Invalid download: $name"}
            [IO.File]::Move($temp,$path)
        }finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}}
    }
    if((Get-FileHash $path).Hash -ne $files[$name]){throw "Unexpected local file: $name"}
    "Verified $name"
}
