$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'MSVC_NOT_FOUND'}
$dev=Join-Path $vs 'Common7/Tools/VsDevCmd.bat'
$script=Join-Path $env:RUNNER_TEMP 'cp25-luajit-build.cmd'
$src=(Resolve-Path '.cp25-luajit/src').Path
@"
@echo off
call "$dev" -arch=x64 -host_arch=x64
if errorlevel 1 exit /b 1
set "CL=/DLUAJIT_ENABLE_LUA52COMPAT /DLUAJIT_ENABLE_GC64"
cd /d "$src"
call msvcbuild.bat static
if errorlevel 1 exit /b 1
if not exist luajit.exe exit /b 1
"@ | Set-Content -LiteralPath $script -Encoding ascii
& cmd.exe /d /c $script
if($LASTEXITCODE -ne 0 -or !(Test-Path '.cp25-luajit/src/luajit.exe')){throw 'CET_LUA_PARSER_BUILD_FAILED'}
