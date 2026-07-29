# Обход политики выполнения для текущей сессии
Set-ExecutionPolicy -ExecutionPolicy Bypass -Scope Process -Force

# Проверка прав администратора
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Write-Host "Запрос прав администратора..." -ForegroundColor Yellow
    $exePath = Join-Path $PSScriptRoot "bin\Debug\net8.0-windows\CheatChecker.exe"
    if (Test-Path $exePath) {
        Start-Process $exePath -Verb RunAs
    } else {
        Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    }
    exit
}

Write-Host "Запуск приложения..." -ForegroundColor Green
Set-Location $PSScriptRoot
$exePath = Join-Path $PSScriptRoot "bin\Debug\net8.0-windows\CheatChecker.exe"
if (Test-Path $exePath) {
    & $exePath
} else {
    dotnet run
}

