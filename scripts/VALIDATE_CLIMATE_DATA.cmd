@echo off
setlocal
cd /d "%~dp0\.."
python -c "import jsonschema" >nul 2>nul || (
  echo ERROR: Python package jsonschema is required.
  echo Install with: python -m pip install -r scripts\requirements-validation.txt
  exit /b 2
)
python scripts\static_climate_dataset_audit.py || exit /b %errorlevel%
where dotnet.exe >nul 2>nul || (echo ERROR: dotnet.exe not found.& exit /b 2)
dotnet run --project tools\IVANCALC.Eaw.NormDataCompiler\IVANCALC.Eaw.NormDataCompiler.csproj -c Release -- verify normative-data\AT-OIB6-2025 || exit /b %errorlevel%
dotnet run --project tests\IVANCALC.Eaw.ClimateData.Tests\IVANCALC.Eaw.ClimateData.Tests.csproj -c Release
exit /b %errorlevel%
