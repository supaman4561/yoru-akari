@echo off
rem Uses the C# compiler built into Windows. No SDK needed.
cd /d "%~dp0"
set CSC="%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
%CSC% /nologo /codepage:65001 /optimize+ /resource:src\app.ico,app.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /target:exe /main:T /out:Tests.exe src\Core.cs src\Hardware.cs src\Ui.cs tests\Tests.cs && Tests.exe
