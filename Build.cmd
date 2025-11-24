@echo off
cd src

dotnet build --nowarn:NU1701,CS8602,CS8618,CS8604,CS8625,CS8622 --output ../bin

cd ..

IF %ERRORLEVEL% NEQ 0 (
    echo Build se nepodaril.
    exit /b %ERRORLEVEL%
)


echo Build se podaril. Aplikace je nyni umistena v adresari bin.
exit /b 0
