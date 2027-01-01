@echo off
setlocal
call "%~1" >nul
if errorlevel 1 exit /b 1
cl.exe /nologo /std:c++17 /c /W4 /WX "%~dp0DecisionTests.cpp"
if errorlevel 1 exit /b 1
set "DEFINES="
if "%~2"=="Bootstrapper" set "DEFINES=/DMANAGED_SETUP /DBOOTSTRAPPER"
if "%~2"=="SetupActions" set "DEFINES=/DMANAGED_SETUP"
cl.exe /nologo /std:c++17 /O2 /EHsc /MT /GS /guard:cf /W4 /utf-8 /I. %DEFINES% "%~dp0Startup.cpp" /link /out:Startup.exe /manifest:no /subsystem:windows /Brepro /CETCOMPAT /DYNAMICBASE /HIGHENTROPYVA /NXCOMPAT /guard:cf user32.lib advapi32.lib bcrypt.lib
exit /b %errorlevel%
