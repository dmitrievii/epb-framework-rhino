@echo off
setlocal
if "%~2"=="" (
  echo Usage: VALIDATE_SOURCE_WORKBOOK_REPRODUCIBILITY.cmd NAT.xls NAT-T13.xls
  exit /b 2
)
cd /d "%~dp0\.."
where dotnet.exe >nul 2>nul || (echo ERROR: dotnet.exe not found.& exit /b 2)
set OUTPUT=%CD%\artifacts\location-climate-index.recompiled.json
dotnet run --project tools\IVANCALC.Eaw.NormDataCompiler\IVANCALC.Eaw.NormDataCompiler.csproj -c Release -- compile-location-index "%~1" "%~2" "%OUTPUT%" || exit /b %errorlevel%
fc /b "%OUTPUT%" "%CD%\normative-data\AT-OIB6-2025\location-climate-index.json" >nul
if errorlevel 1 (
  echo ERROR: Recompiled location index differs from the canonical runtime dataset.
  exit /b 1
)
del "%OUTPUT%" >nul 2>nul
echo SOURCE WORKBOOK REPRODUCIBILITY PASS
exit /b 0
