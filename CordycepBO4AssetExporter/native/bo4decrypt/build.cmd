@echo off
rem Builds bo4decrypt.dll (x64) with Visual Studio 2022's MSVC into ..\..\bin\Release and ..\..\bin\Debug.
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cd /d "%~dp0"
cl /nologo /LD /O2 /EHsc /MT /std:c++17 /wd4244 /wd4101 /wd6385 decrypt.cpp exports.cpp /Fe:bo4decrypt.dll /link /NOLOGO || exit /b 1
if exist ..\..\bin\Release copy /y bo4decrypt.dll ..\..\bin\Release\ >nul
if exist ..\..\bin\Debug copy /y bo4decrypt.dll ..\..\bin\Debug\ >nul
del /q *.obj *.exp *.lib 2>nul
echo built bo4decrypt.dll
