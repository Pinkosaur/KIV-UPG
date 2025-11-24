@echo off 
setlocal enabledelayedexpansion

set scenario=0
set gridSpacing=""

if not "%1"=="" (
    echo %1 | findstr /b /c:"-g" >nul
    if not errorlevel 1 (
        echo Detekovan argument -g: %1
        set gridSpacing=%1
        echo Pouziti vychoziho scenare 0 s pozadovanou rozteci mrizky.
    ) else (
        set /a scenario=%1 2>nul
        if !scenario! lss 0 (
            echo Poskytnut byl neplatny scenar. Pouziti vychoziho scenare 0.
            set scenario=0
        ) else if !scenario! gtr 4 (
            echo Poskytnut byl neplatny scenar. Pouziti vychoziho scenare 0.
            set scenario=0
        ) else (
            echo Pouziti scenare !scenario!.
        )

        if not "%2"=="" (
            echo Detekovan argument pro roztec mrizky: %2
            set gridSpacing=%2
        )
    )
) else (
    echo Nebyl poskytnut zadny argument. Pouziti vychoziho scenare 0.
)

cd bin

SP_UPG.exe !scenario! !gridSpacing!

cd ..

exit /b 0
