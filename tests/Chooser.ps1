# The standalone chooser was retired in 0.1.3. Exercise both native menu trees.
& "$PSScriptRoot/Shell.cmd"
if($LASTEXITCODE){throw 'Menu tests failed'}
