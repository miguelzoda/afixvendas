@echo off
rem Inicia o Calculo de Despesas para a rede local (porta 5280).
title Calculo de Despesas - servidor
for %%i in ("%~dp0..") do set "RAIZ=%%~fi"
set "DATA_DIR=%RAIZ%\dados"
set "PORT=5280"
set "ASPNETCORE_ENVIRONMENT=Production"
echo.
echo  Calculo de Despesas rodando. Acesse:
echo     nesta maquina:  http://localhost:5280
for /f "tokens=2 delims=:" %%a in ('ipconfig ^| findstr /c:"IPv4"') do for /f "tokens=*" %%b in ("%%a") do echo     na rede:        http://%%b:5280
echo.
echo  Deixe esta janela aberta (pode minimizar). Fechar = desligar o sistema.
echo.
cd /d "%RAIZ%\publicado"
"%RAIZ%\publicado\CalculoDespesas.Api.exe" --contentRoot "%RAIZ%\publicado"
