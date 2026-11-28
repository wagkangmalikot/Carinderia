@echo off
REM Step 2 of iOS signing without a Mac.
REM Turns Apple's .cer + your private key into the .p12 that Unity Build Automation needs.

setlocal
set "OPENSSL=C:\Program Files\Git\usr\bin\openssl.exe"
if not exist "%OPENSSL%" set "OPENSSL=openssl"
set "KEYS=%USERPROFILE%\KainNa-iOS-Keys"

set "CER="
for %%F in ("%KEYS%\*.cer") do set "CER=%%F"
if "%CER%"=="" (
  echo No .cer file found in %KEYS% - download it from Apple first.
  pause & exit /b 1
)
echo Using certificate: %CER%

"%OPENSSL%" x509 -inform DER -in "%CER%" -out "%KEYS%\ios_cert.pem"
echo.
echo OpenSSL will now ask you to choose a password for the .p12.
echo Remember it - Unity Build Automation asks for it when you upload the file.
"%OPENSSL%" pkcs12 -export -inkey "%KEYS%\ios.key" -in "%KEYS%\ios_cert.pem" -out "%KEYS%\KainNa.p12" -certpbe PBE-SHA1-3DES -keypbe PBE-SHA1-3DES -macalg sha1

echo.
echo Done: %KEYS%\KainNa.p12
explorer "%KEYS%"
pause
