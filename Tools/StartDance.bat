@echo off
setlocal

cd /d "%~dp0"
set "DANCE_EXE=%~dp0Dance.exe"
set "BACKEND_EXE=%~dp0PoseBackend\DanceVisionPose.exe"
set "MODEL_FILE=%~dp0PoseBackend\models\pose_landmarker_lite.task"

if not exist "%DANCE_EXE%" (
    echo [ERROR] Dance.exe was not found beside StartDance.bat.
    goto ERROR
)

if not exist "%BACKEND_EXE%" (
    echo [ERROR] The offline pose backend is missing: %BACKEND_EXE%
    goto ERROR
)

if not exist "%MODEL_FILE%" (
    echo [ERROR] The pose detection model is missing: %MODEL_FILE%
    goto ERROR
)

echo Starting Dance with the offline pose backend...
"%DANCE_EXE%" -screen-fullscreen 1 -screen-width 1080 -screen-height 1920
set "DANCE_EXIT_CODE=%ERRORLEVEL%"

if not "%DANCE_EXIT_CODE%"=="0" (
    echo [ERROR] Dance exited with code %DANCE_EXIT_CODE%.
    goto ERROR
)

endlocal
exit /b 0

:ERROR
echo.
echo Startup failed. Check the files above and the Unity Player log.
pause
endlocal
exit /b 1
