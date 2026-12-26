@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Install the .NET 8 SDK first: https://dotnet.microsoft.com/download/dotnet/8.0 & pause & exit /b 1)
dotnet publish App\App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist || (pause & exit /b 1)
echo.
echo Done: dist\Pranata.exe
pause
