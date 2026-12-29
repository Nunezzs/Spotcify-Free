@echo off
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

"%CSC%" /nologo /target:winexe /win32icon:cadeado.ico /out:Spotyfree.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll SpotyfreeApp.cs

if errorlevel 1 (
    echo Falha ao criar o exe.
) else (
    echo Spotyfree.exe criado com sucesso!
)
pause
