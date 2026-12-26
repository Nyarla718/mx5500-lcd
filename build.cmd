@echo off
rem Compiles the core library, the program and the tests with the C# compiler that ships with Windows,
rem then runs the tests. No SDK is needed.
setlocal
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set CSC=%FW%\csc.exe
set WINMD=%WINDIR%\System32\WinMetadata
cd /d "%~dp0"
if not exist bin mkdir bin
"%CSC%" /nologo /codepage:65001 /target:library /out:bin\Mx5500Lcd.Core.dll /recurse:src\Core\*.cs || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /platform:x64 /out:bin\Mx5500Lcd.exe /r:bin\Mx5500Lcd.Core.dll /r:System.Drawing.dll /r:"%FW%\System.Runtime.dll" /r:"%WINMD%\Windows.Media.winmd" /r:"%WINMD%\Windows.Foundation.winmd" /recurse:src\App\*.cs || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /out:bin\Mx5500Lcd.Tests.exe /r:bin\Mx5500Lcd.Core.dll /recurse:tests\*.cs || exit /b 1
bin\Mx5500Lcd.Tests.exe
