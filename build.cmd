@echo off
setlocal

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
if not exist "%CSC%" (
    echo [Error] .NET Framework 4.x csc.exe compiler was not found.
    exit /b 1
)

if not exist "dist" mkdir "dist"

echo [PortRadar] Compiling native Windows desktop app with C# compiler...
"%CSC%" /nologo /utf8output /codepage:65001 /optimize+ /target:winexe /platform:anycpu /out:dist\PortRadar.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\AssemblyInfo.cs src\NativeNet.cs src\PortScanner.cs src\MainForm.cs src\Program.cs

if errorlevel 1 (
    echo [Error] Build failed!
    exit /b 1
)

echo [OK] Build succeeded: dist\PortRadar.exe
endlocal
