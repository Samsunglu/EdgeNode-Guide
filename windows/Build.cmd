@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%USERPROFILE%\.edgenode"
if not exist "%CSC%" goto compiler
if not exist "%OUT%\windows.yaml" goto missing
pushd "%OUT%" || goto failed
set "SRC=%~dp0src"
set "OPTS=/nologo /target:winexe /langversion:5 /platform:x64 /optimize+ /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll /r:System.Core.dll"
set "WORK=Build-%RANDOM%-%RANDOM%"
mkdir "%WORK%" || goto failed
pushd "%WORK%" || goto failed
copy /y "..\windows.yaml" windows.yaml >nul || goto failed
"%CSC%" /nologo /platform:x64 /out:CheckProfile.exe "%~dp0BuildProfile.cs" || goto failed
".\CheckProfile.exe" || goto failed
"%CSC%" %OPTS% /win32icon:"%SRC%\edge.ico" /win32manifest:"%SRC%\requireAdministrator.manifest" /out:EdgeNode.exe "%SRC%\*.cs" Profile.cs || goto failed
"%CSC%" %OPTS% /win32icon:"%SRC%\edge.ico" /win32manifest:"%SRC%\asInvoker.manifest" /define:INSTALLER /resource:EdgeNode.exe,EdgeNode.Launcher /resource:windows.yaml,EdgeNode.Profile /out:Install.exe "%SRC%\*.cs" Profile.cs || goto failed
copy /y "%~dp0README.txt" README.txt >nul || goto failed
del /q Profile.cs CheckProfile.exe EdgeNode.exe windows.yaml
echo Private installer is ready. Keep the entire folder private.
echo Open Install.exe to continue.
"%SystemRoot%\explorer.exe" "%CD%"
popd
popd
exit /b 0
:compiler
echo The x64 .NET Framework 4.8 compiler is required.
goto stop
:missing
echo Missing %USERPROFILE%\.edgenode\windows.yaml
goto stop
:failed
echo Build failed. Do not run any partial installer. See the Windows guide.
:stop
pause
exit /b 1
