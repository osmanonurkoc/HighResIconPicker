@echo off
:: Set encoding to UTF-8
chcp 65001 >nul

if not exist "icon.ico" (
    echo ERROR: icon.ico not found in project root!
    pause
    exit /b 1
)

echo Cleaning up artifacts from previous build...
if exist bin rd /s /q bin
if exist obj rd /s /q obj

echo Compiling process starting...
dotnet publish -c Release -r win-x64 ^
    -p:Version=1.0.0.0 ^
    -p:FileVersion=1.0.0.0 ^
    -p:AssemblyVersion=1.0.0.0 ^
    -p:Company="Osman Onur Koç" ^
    -p:Product="HighResIconPicker" ^
    -p:AssemblyTitle="High Resolution Icon Picker for Windows" ^
    -p:Description="High Resolution Icon Picker for Windows" ^
    -p:Copyright="www.osmanonurkoc.com" ^
    -p:ApplicationIcon=icon.ico ^
    --self-contained true ^
    -p:PublishSingleFile=true

if errorlevel 1 (
    echo.
    echo Build failed!
    pause
    exit /b 1
)

echo.
echo Program compiled successfully!
pause
