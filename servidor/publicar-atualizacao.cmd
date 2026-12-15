@echo off
rem Recompila o sistema e atualiza a pasta "publicado" (feche o servidor antes). Os dados em "dados" sao mantidos.
set "RAIZ=%~dp0.."
taskkill /f /im CalculoDespesas.Api.exe >nul 2>&1
cd /d "%RAIZ%\frontend" && call npx ng build --configuration production || exit /b 1
cd /d "%RAIZ%" && dotnet publish backend\src\CalculoDespesas.Api\CalculoDespesas.Api.csproj -c Release -o publicado || exit /b 1
rmdir /s /q publicado\wwwroot 2>nul
xcopy /e /i /q frontend\dist\frontend\browser publicado\wwwroot >nul
echo Atualizado. Inicie de novo com iniciar-servidor.cmd
pause
