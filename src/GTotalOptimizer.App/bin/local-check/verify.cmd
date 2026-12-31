@echo off
call "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
rc.exe /nologo /fo launcher.res launcher.rc
if errorlevel 1 exit /b 1
cl.exe /nologo /O2 /MT /Fo:launcher.obj ..\..\..\GTotalOptimizer.Launcher\launcher.c launcher.res /link /SUBSYSTEM:WINDOWS user32.lib shell32.lib advapi32.lib /OUT:Gs-Cyberpunk2077_Optimizer_v2.31.exe
