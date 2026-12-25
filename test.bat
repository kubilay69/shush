@echo off
setlocal
cd /d "%~dp0"
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist bin mkdir bin
"%CSC%" /nologo /warnaserror+ /codepage:65001 /main:Shush.Tests /out:bin\Tests.exe ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll ^
  /resource:messages\en.txt,messages.en.txt /resource:messages\tr.txt,messages.tr.txt src\*.cs tests\Tests.cs
if errorlevel 1 exit /b 1
bin\Tests.exe .
