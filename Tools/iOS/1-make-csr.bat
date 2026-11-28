@echo off
REM Step 1 of iOS signing without a Mac.
REM Makes a private key + Certificate Signing Request (CSR) to upload to Apple.
REM Files go to %USERPROFILE%\KainNa-iOS-Keys (NOT the project folder - never commit these).

setlocal
set "OPENSSL=C:\Program Files\Git\usr\bin\openssl.exe"
if not exist "%OPENSSL%" set "OPENSSL=openssl"
set "KEYS=%USERPROFILE%\KainNa-iOS-Keys"
if not exist "%KEYS%" mkdir "%KEYS%"

set /p EMAIL=Your Apple ID email:
set /p NAME=Your name (as on your Apple Developer account):

if exist "%KEYS%\ios.key" (
  echo ios.key already exists - keeping it. Delete it first if you really want a new one.
) else (
  "%OPENSSL%" genrsa -out "%KEYS%\ios.key" 2048
)
"%OPENSSL%" req -new -key "%KEYS%\ios.key" -out "%KEYS%\ios.certSigningRequest" -subj "/emailAddress=%EMAIL%/CN=%NAME%/C=PH"

echo.
echo Done. Upload this file to Apple (Certificates ^> + ^> Apple Distribution):
echo   %KEYS%\ios.certSigningRequest
echo Then download the .cer Apple gives you into the same folder and run 2-make-p12.bat
explorer "%KEYS%"
pause
