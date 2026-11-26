@echo off
rem Builds ledctl.exe with the C# compiler that ships with .NET Framework 4.x
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /out:ledctl.exe ledctl.cs
if errorlevel 1 (echo BUILD FAILED) else (echo ledctl.exe built)
