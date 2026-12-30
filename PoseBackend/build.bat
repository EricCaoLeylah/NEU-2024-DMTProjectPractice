@echo off
setlocal

cd /d "%~dp0"
set "PYTHON_EXE=%~dp0.venv\Scripts\python.exe"

if not exist "%PYTHON_EXE%" (
    echo [ERROR] Virtual environment not found. Run setup.bat first.
    goto ERROR
)

"%PYTHON_EXE%" -m PyInstaller --version >nul 2>&1
if errorlevel 1 (
    echo [ERROR] PyInstaller not found.
    echo Run: "%PYTHON_EXE%" -m pip install -r requirements-build.txt
    goto ERROR
)

echo Building offline DanceVisionPose backend...
"%PYTHON_EXE%" -m PyInstaller --noconfirm --clean --onedir --name DanceVisionPose --paths . --collect-all mediapipe --distpath "%~dp0dist" --workpath "%~dp0build\pyinstaller" --specpath "%~dp0build" "%~dp0src\live\main.py"

if errorlevel 1 goto ERROR
if not exist "dist\DanceVisionPose\DanceVisionPose.exe" goto ERROR
if not exist "models\pose_landmarker_lite.task" goto ERROR

if not exist "dist\DanceVisionPose\models" mkdir "dist\DanceVisionPose\models"
copy /y "models\pose_landmarker_lite.task" "dist\DanceVisionPose\models\pose_landmarker_lite.task" >nul
if errorlevel 1 goto ERROR

echo.
echo Offline backend built successfully:
echo %~dp0dist\DanceVisionPose\DanceVisionPose.exe
endlocal
exit /b 0

:ERROR
echo.
echo [ERROR] Offline backend build failed.
endlocal
exit /b 1
