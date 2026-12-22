@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Web.Extensions.dll /target:winexe /out:WeeklyResetBadge.exe Badge.cs
if errorlevel 1 exit /b 1
start /wait "" WeeklyResetBadge.exe --test
exit /b %errorlevel%
