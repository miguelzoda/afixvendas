# Publicação na rede local

| Arquivo | Para quê |
|---|---|
| `iniciar-servidor.cmd` | Liga o sistema na porta 5280 para a rede (deixe a janela aberta/minimizada). |
| `liberar-na-rede-ADMIN.cmd` | **Uma vez, como administrador**: libera a porta 5280 no Firewall (só redes privadas/domínio) e faz o sistema iniciar sozinho ao entrar no Windows. |
| `publicar-atualizacao.cmd` | Recompila e atualiza a pasta `publicado` depois de mudanças no código (os dados ficam em `dados`). |

Endereço na rede: `http://<IP desta máquina>:5280` (o `iniciar-servidor.cmd` mostra o IP).
Dados (banco SQLite, projetos salvos, chave da pesquisa online): pasta `dados` — faça backup dela.
O sistema **não tem login**: qualquer pessoa da rede pode abrir, calcular e alterar parâmetros.
