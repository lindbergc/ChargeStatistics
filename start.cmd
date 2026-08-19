@echo off
setlocal

cd /d "%~dp0"
dotnet run --project src/ChargerStatistics.Desktop/ChargerStatistics.Desktop.csproj

if errorlevel 1 (
	echo.
	echo Kunde inte starta appen.
	echo Kontrollera att .NET SDK ar installerat och forsok igen.
	pause
)
