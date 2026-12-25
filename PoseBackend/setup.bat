@echo off
setlocal

title DanceVision - Environment Setup

cd /d "%~dp0"

echo ==================================================
echo          DanceVision Environment Setup
echo ==================================================
echo.

REM ==========================================
REM Step 1: Check project files
REM ==========================================

echo [1/6] Checking project files...

if not exist "requirements.txt" (
    echo [ERROR] requirements.txt not found.
    goto ERROR
)

if not exist "src\live\main.py" (
    echo [ERROR] main.py not found.
    goto ERROR
)

echo [OK] Project files found.
echo.


REM ==========================================
REM Step 2: Create virtual environment
REM ==========================================

echo [2/6] Checking Python environment...

if exist ".venv\Scripts\python.exe" (
    echo [OK] Existing virtual environment found.
    goto CHECK_ENV
)

echo Searching for Python 3.11 or newer...

py -3 -c "import sys; sys.exit(0 if sys.version_info >= (3, 11) else 1)" >nul 2>&1

if not errorlevel 1 (
    echo [OK] Compatible Python found via py launcher.
    py -3 -m venv .venv
    if errorlevel 1 goto ERROR
    goto CHECK_ENV
)

python -c "import sys; sys.exit(0 if sys.version_info >= (3, 11) else 1)" >nul 2>&1

if not errorlevel 1 (
    echo [OK] Compatible Python found via python command.
    python -m venv .venv
    if errorlevel 1 goto ERROR
    goto CHECK_ENV
)

echo [ERROR] Python 3.11 or newer was not found.
echo Please install Python 3.11 or newer first.
goto ERROR


:CHECK_ENV

set "PYTHON_EXE=%~dp0.venv\Scripts\python.exe"

if not exist "%PYTHON_EXE%" (
    echo [ERROR] Virtual environment creation failed.
    goto ERROR
)

"%PYTHON_EXE%" -c "import sys; print('Python version:', sys.version); sys.exit(0 if sys.version_info >= (3, 11) else 1)"

if errorlevel 1 (
    echo [ERROR] The virtual environment must use Python 3.11 or newer.
    goto ERROR
)

echo [OK] Python environment is ready.
echo.


REM ==========================================
REM Step 3: Upgrade pip
REM ==========================================

echo [3/6] Upgrading pip...

"%PYTHON_EXE%" -m pip install --upgrade pip

if errorlevel 1 (
    echo [WARNING] Could not upgrade pip.
    echo Continuing with the existing pip version.
)

echo.


REM ==========================================
REM Step 4: Install dependencies
REM ==========================================

echo [4/6] Installing dependencies...
echo This may take several minutes.
echo.

"%PYTHON_EXE%" -m pip install -r "requirements.txt"

if errorlevel 1 (
    echo [ERROR] Failed to install dependencies.
    goto ERROR
)

echo [OK] Dependencies installed.
echo.


REM ==========================================
REM Step 5: Check Python packages
REM ==========================================

echo [5/6] Checking installed packages...

"%PYTHON_EXE%" -m pip check

if errorlevel 1 (
    echo [ERROR] Dependency conflicts detected.
    goto ERROR
)

"%PYTHON_EXE%" -c "import cv2, mediapipe, numpy, scipy; print('OpenCV:', cv2.__version__); print('MediaPipe:', mediapipe.__version__); print('NumPy:', numpy.__version__); print('SciPy:', scipy.__version__)"

if errorlevel 1 (
    echo [ERROR] Failed to import required packages.
    goto ERROR
)

"%PYTHON_EXE%" -c "import mediapipe as mp; print('PoseLandmarker:', mp.tasks.vision.PoseLandmarker)"

if errorlevel 1 (
    echo [ERROR] MediaPipe Tasks API is unavailable.
    goto ERROR
)

echo [OK] Package verification passed.
echo.


REM ==========================================
REM Step 6: Check pose detection model
REM ==========================================

echo [6/6] Checking pose detection model...

if not exist "models\pose_landmarker_lite.task" (
    echo [ERROR] Pose detection model not found.
    echo.
    echo Required file:
    echo models\pose_landmarker_lite.task
    echo.
    echo Please copy the model into the models folder.
    goto ERROR
)

"%PYTHON_EXE%" -c "from src.live.pose_detector import PoseDetector; detector = PoseDetector(); detector.open(); detector.close(); print('Model loaded successfully.')"

if errorlevel 1 (
    echo [ERROR] Failed to load pose detection model.
    goto ERROR
)

echo [OK] Model verification passed.
echo.

echo ==================================================
echo        Environment Setup Completed Successfully
echo ==================================================
echo.
echo You can now double-click start.bat
echo to start the DanceVision backend.
echo.

pause

endlocal
exit /b 0


:ERROR

echo.
echo ==================================================
echo                Environment Setup Failed
echo ==================================================
echo.
echo Please check the error messages above.
echo.

pause

endlocal
exit /b 1