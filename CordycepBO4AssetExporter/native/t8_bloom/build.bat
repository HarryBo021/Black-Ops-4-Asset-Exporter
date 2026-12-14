@echo off
rem Builds t8_bloom.dll (x64, static CRT so no VC++ redistributable is needed) next to this file.
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d "%~dp0"
cl /nologo /O2 /MT /W4 /EHa /LD t8_bloom.cpp /Fe:t8_bloom.dll /link /NOLOGO
if errorlevel 1 exit /b 1
del /q t8_bloom.obj t8_bloom.exp t8_bloom.lib 2>nul
echo built %~dp0t8_bloom.dll
