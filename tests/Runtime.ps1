param([Parameter(Mandatory)][string]$Base)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public class RuntimeDialog { [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr hwnd,int id); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l); }'
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ('fc-runtime-'+[guid]::NewGuid()))).FullName
$lite=(Resolve-Path "$($Base)Lite\FileConverter.exe").Path
$full=(Resolve-Path "$($Base)Full\FileConverter.exe").Path
$probe=Join-Path $env:FC_TEST_HOME 'Prompt.exe'
$sample=Join-Path $env:FC_TEST_HOME '多 字节测试.png'
Copy-Item Installer/Identity/Logo.png $sample
$arguments='--conversion-preset "To Jpg" "'+$sample+'"'
# An isolated hostfxr with no shared frameworks. Do not touch installed runtimes.
$env:DOTNET_ROOT_X64=Join-Path $env:FC_TEST_HOME 'dotnet'
$fxr=New-Item -ItemType Directory -Force "$env:DOTNET_ROOT_X64\host\fxr\10.0.0"
Copy-Item "$($Base)Full\hostfxr.dll" $fxr.FullName
function Invoke-PromptTest([string]$file,[string]$options,[string]$button){
    $params=@{}
    if($options){$params.ArgumentList=$options}
    $proc=Start-Process -FilePath $file -WindowStyle Hidden -PassThru @params
    try{
        for($i=0;$i -lt 120;$i++){
            Start-Sleep -Milliseconds 100
            $proc.Refresh()
            if($proc.HasExited){throw "No runtime prompt, code $($proc.ExitCode)"}
            if($proc.MainWindowHandle -ne [IntPtr]::Zero){break}
        }
        $dialog=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
        $all=$dialog.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
        if($dialog.Current.Name -ne 'File Converter Lite' -or !($all|Where-Object {$_.Current.Name -like '*.NET 10*x64*'})){throw "Unexpected dialog $($dialog.Current.Name)"}
        $target=[RuntimeDialog]::GetDlgItem($proc.MainWindowHandle,[int]$button)
        if($target -eq [IntPtr]::Zero -or ![RuntimeDialog]::PostMessage($target,245,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Dialog button missing'}
        if(!$proc.WaitForExit(6000)){throw 'Prompt did not close'}
        "PASS prompt button $button exit $($proc.ExitCode)"
    }finally{
        if(!$proc.HasExited){$null=$proc.CloseMainWindow()}
    }
}
Invoke-PromptTest $lite '' '2'
$env:DOTNET_ROOT_X64=[IO.Directory]::CreateDirectory((Join-Path $env:FC_TEST_HOME 'empty')).FullName
Invoke-PromptTest $lite $arguments '2'
if(Test-Path "$env:FC_TEST_HOME\Settings.user.xml"){throw 'Unexpected application launch'}
# Test the same prompt with a capture callback instead of downloading an installer.
$fixture=Join-Path $env:FC_TEST_HOME 'Probe.cs'
Set-Content -LiteralPath $fixture -Encoding ASCII -Value 'class Probe { [System.STAThread] static void Main(){LiteLauncher.Prompt(url=>System.IO.File.WriteAllText(System.Environment.GetEnvironmentVariable("FC_TEST_HOME")+"\\url.txt",url));} }'
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /main:Probe "/out:$probe" Installer\LiteLauncher.cs $fixture
if($LASTEXITCODE){throw 'Cannot build probe'}
Invoke-PromptTest $probe '' '1'
if((Get-Content "$env:FC_TEST_HOME\url.txt" -Raw) -ne 'https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe'){throw 'Wrong download'}
foreach($exe in $full,$lite){
    if($exe -eq $lite){Remove-Item Env:DOTNET_ROOT_X64}
    $p=Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $app=$p
    if($exe -eq $lite){
        if(!$p.WaitForExit(15000) -or $p.ExitCode){throw "Lite launcher error $($p.ExitCode)"}
        $app=Get-Process -Name FileConverter.App|Where-Object {$_.Path -eq "$($Base)Lite\FileConverter.App.exe" -and $_.StartTime -ge $p.StartTime}|Select-Object -First 1
        if(!$app){throw 'Missing Lite application'}
    }
    try{
        for($i=0;$i -lt 120;$i++){
            Start-Sleep -Milliseconds 100
            $app.Refresh()
            if($app.HasExited){throw "Unexpected exit $($app.ExitCode)"}
            if($app.MainWindowHandle -ne [IntPtr]::Zero -and (Get-ChildItem $env:FC_TEST_HOME -Filter '*.jpg')){break}
        }
        $output=Get-ChildItem $env:FC_TEST_HOME -Filter '*.jpg'|Select-Object -First 1
        if(!$output -or $app.MainWindowHandle -eq [IntPtr]::Zero){throw "Missing output from $exe"}
        $app.Refresh()
        $clr=$app.Modules|Where-Object ModuleName -eq coreclr.dll|Select-Object -First 1
        if(!$clr -or (($exe -eq $full) -ne ($clr.FileName -eq "$($Base)Full\coreclr.dll"))){throw 'Incorrect runtime source'}
        "PASS $($output.Name) runtime $($clr.FileName)"
        Remove-Item -LiteralPath $output.FullName
    }finally{
        if(!$app.HasExited){$null=$app.CloseMainWindow();if(!$app.WaitForExit(6000)){throw "Test window did not close"}}
    }
}
