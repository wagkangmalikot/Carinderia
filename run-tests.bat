@echo off
rem Runs every automated play test without opening the Unity editor. CLOSE UNITY FIRST.
rem Tests use their own save file, so your real save is not touched.
set "UNITY=C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe"
if not exist "%UNITY%" ( echo Unity not found at "%UNITY%". Edit this file with the right path. & pause & exit /b 1 )
cd /d "%~dp0"
if not exist TestResults mkdir TestResults
del /q TestResults\playmode.txt 2>nul
echo Running all tests, this takes several minutes...
"%UNITY%" -batchmode -projectPath "%cd%" -runTests -testPlatform PlayMode -testResults "%cd%\TestResults\results.xml" -logFile "%cd%\TestResults\unity.log"
set RESULT=%ERRORLEVEL%
if exist TestResults\playmode.txt ( type TestResults\playmode.txt ) else ( echo No report. Is Unity still open? See TestResults\unity.log )
echo.
if "%RESULT%"=="0" ( echo ALL TESTS PASSED ) else ( echo SOMETHING FAILED, code %RESULT% )
pause
exit /b %RESULT%
