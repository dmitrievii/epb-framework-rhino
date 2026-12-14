@echo off
setlocal
cd /d "%~dp0\.."
python -c "import jsonschema" >nul 2>nul || (
  echo ERROR: Python package jsonschema is required.
  echo Install with: python -m pip install -r scripts\requirements-validation.txt
  exit /b 2
)
python scripts\static_project_model_audit.py || exit /b %errorlevel%
where dotnet.exe >nul 2>nul || (echo ERROR: dotnet.exe not found.& exit /b 2)
dotnet run --project tests\IVANCALC.Eaw.ProjectModel.Tests\IVANCALC.Eaw.ProjectModel.Tests.csproj -c Release
exit /b %errorlevel%
