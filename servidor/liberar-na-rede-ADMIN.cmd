@echo off
rem Execute com o botao direito > "Executar como administrador".
rem 1) Libera a porta 5280 no Firewall do Windows somente para redes privadas/dominio (nao em Wi-Fi publico).
rem 2) Faz o sistema iniciar sozinho quando voce entrar no Windows.
net session >nul 2>&1 || (echo Execute como administrador: botao direito ^> Executar como administrador. & pause & exit /b 1)
netsh advfirewall firewall delete rule name="Calculo de Despesas" >nul 2>&1
netsh advfirewall firewall add rule name="Calculo de Despesas" dir=in action=allow protocol=TCP localport=5280 profile=private,domain
schtasks /create /f /tn "Calculo de Despesas" /sc onlogon /rl limited /tr "\"%~dp0iniciar-servidor.cmd\""
echo.
echo Pronto: porta 5280 liberada na rede privada e inicio automatico configurado.
pause
