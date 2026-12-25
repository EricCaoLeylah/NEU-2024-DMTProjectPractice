@echo off
setlocal

title DanceVision - Pose Backend

cd /d "%~dp0"

echo ==================================================
echo           DanceVision Pose Backend
echo ==================================================
echo.


REM ==========================================
REM Step 1: Check Python environment
REM ==========================================

set "PYTHON_EXE=%~dp0.venv\Scripts\python.exe"

if not exist "%PYTHON_EXE%" (
    echo [ERROR] Virtual environment not found.
    echo Please run setup.bat first.
    goto ERROR
)


REM ==========================================
REM Step 2: Check main program
REM ==========================================

if not exist "src\live\main.py" (
    echo [ERROR] main.py not found.
    goto ERROR
)


REM ==========================================
REM Step 3: Check model file
REM ==========================================

if not exist "models\pose_landmarker_lite.task" (
    echo [ERROR] Pose detection model not found.
    echo Please check the models folder.
    goto ERROR
)


REM ==========================================
REM Step 4: Start pose backend
REM ==========================================

echo [OK] Python environment found.

echo [OK] Main program found.

echo [OK] Pose detection model found.

echo.

echo Starting real-time pose detection...

echo Default UDP host: 127.0.0.1

echo Default UDP port: 5055

echo.

echo Press Q in the preview window to quit.

echo Press Ctrl+C to stop without preview.

echo ==================================================

echo.

"%PYTHON_EXE%" -u "src\live\main.py" %*

if errorlevel 1 (
    echo.
    echo [ERROR] Pose backend exited unexpectedly.
    goto ERROR
)


REM ==========================================
REM Normal exit
REM ==========================================

echo.
echo ==================================================
echo          Pose Backend Stopped Successfully
echo ==================================================

endlocal
exit /b 0


:ERROR

echo.
echo ==================================================
echo               Startup Failed
echo ==================================================
echo.
echo Please check the error messages above.
echo Run setup.bat if dependencies are missing.
echo.

pause

endlocal
exit /b 1