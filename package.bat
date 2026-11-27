@echo off
setlocal

set "BASE=R:\repos\Blabbermouth\Blabbermouth\bin\Release\net11.0"

rem macOS and Linux archives/bundles must be created on their native CI hosts.
rem Use scripts/package-macos.sh and scripts/linux-appimage.sh there.
7z a -tzip -mx9 -mm=Deflate64 -mfb257 -mmt32 "%BASE%\win-x64\publish\Blabbermouth_win-x64.zip" "%BASE%\win-x64\publish\*"

if errorlevel 1 (
    echo.
    echo One or more archive operations failed.
    exit /b 1
)

echo.
echo All archives created successfully.
endlocal