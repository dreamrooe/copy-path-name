@echo off
setlocal
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found. .NET Framework 4.x is required.
  exit /b 1
)
"%CSC%" -nologo -target:winexe -optimize+ -r:System.Windows.Forms.dll -r:System.Drawing.dll -out:CopyPathName.exe CopyPathName.cs
if errorlevel 1 exit /b 1
echo Built CopyPathName.exe
