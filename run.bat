@echo off
cd /d "%~dp0"
set EXE_PATH=bin\Debug\net8.0-windows\CheatChecker.exe

if exist "%EXE_PATH%" (
    echo Запуск приложения...
    start "" "%EXE_PATH%"
) else (
    echo Сборка проекта...
    dotnet build
    if exist "%EXE_PATH%" (
        echo Запуск приложения...
        start "" "%EXE_PATH%"
    ) else (
        echo Ошибка: файл не найден. Запуск через dotnet run...
        dotnet run
    )
)

