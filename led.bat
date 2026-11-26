@echo off
rem Logitech C920 LED control. Usage: led.bat off / on / auto / status
rem NODE may differ on your system - run "ledctl list" and look for {FFE52D21-...}
cd /d "%~dp0"
set XU={FFE52D21-8030-4E2C-82D9-F587D00540BD}
set SEL=9
set NODE=6
set CAM=C920
if /i "%~1"=="off"    ledctl.exe set %XU% %SEL% %NODE% 0100010003 %CAM% & goto :eof
if /i "%~1"=="on"     ledctl.exe set %XU% %SEL% %NODE% 0101010003 %CAM% & goto :eof
if /i "%~1"=="auto"   ledctl.exe set %XU% %SEL% %NODE% 0103010003 %CAM% & goto :eof
if /i "%~1"=="status" ledctl.exe get %XU% %SEL% %NODE% %CAM% & goto :eof
echo Usage: led.bat off ^| on ^| auto ^| status
