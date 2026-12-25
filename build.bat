@echo off
rem Builds bin\Shush.exe with the C# compiler that comes with Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /optimize+ /warnaserror+ /codepage:65001 /out:bin\Shush.exe /win32icon:assets\shush.ico ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll ^
  /resource:messages\en.txt,messages.en.txt /resource:messages\tr.txt,messages.tr.txt src\*.cs
if errorlevel 1 exit /b 1
echo Done: bin\Shush.exe
