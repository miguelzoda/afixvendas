# Integração com o app de inventário (Flutter)

A API foi desenhada para ser consumida tanto pelo Angular quanto por um app Flutter:

- REST + JSON em `/api/v1/...` (versionada — mudanças incompatíveis irão para `/api/v2`)
- Enums trafegam como **texto** (`"Padrao"`, `"Capital"`, `"Atraso"`…), datas como `yyyy-MM-dd` (`DateOnly`) ou ISO-8601 UTC
- Contrato completo em **Swagger/OpenAPI**: `GET /swagger/v1/swagger.json` — dá para gerar o cliente Dart com
  `openapi-generator-cli generate -g dart-dio -i <url>/swagger/v1/swagger.json`
- CORS liberado; erros sempre no formato `{ "erro": "...", "detalhes": ["..."] }` (HTTP 400/500)
- Estimativas salvas têm `id` (GUID) estável — o app pode baixar a estimativa de uma unidade, usar a quantidade
  de itens/técnicos/produtividade como meta do inventário e, no futuro, enviar a produtividade real apurada.

## Endpoints

| Método | Rota | Uso no app |
|---|---|---|
| `POST` | `/api/v1/estimativas/calcular` | Calcula (padrão / otimizado / comparativo) sem salvar |
| `POST` | `/api/v1/estimativas` | Calcula e salva no histórico |
| `GET` | `/api/v1/estimativas?busca=` | Lista resumida |
| `GET` | `/api/v1/estimativas/{id}` | Resultado completo salvo |
| `GET` | `/api/v1/estimativas/{id}/entrada` | Dados de entrada (para reabrir/recalcular) |
| `DELETE` | `/api/v1/estimativas/{id}` | Exclui |
| `GET` | `/api/v1/localidades/ufs` | UFs com capital e aeroporto |
| `GET` | `/api/v1/localidades/ufs/{uf}/municipios` | Municípios (IBGE) para autocomplete |
| `GET` | `/api/v1/localidades/cep/{cep}` | Endereço + classificação Capital/Interior |
| `GET` | `/api/v1/parametros/gerais` | Produtividade padrão etc. |
| `GET` | `/api/v1/parametros/regionais` | Tabela UF × Capital/Interior |
| `GET` | `/api/v1/parametros/status` | `{ pesquisaOnline: bool }` |

## Exemplo de requisição

```json
POST /api/v1/estimativas/calcular
{
  "modo": "Comparativo",
  "cabecalho": {
    "titulo": "Cliente X",
    "produtividadePadrao": 190,
    "valorRefeicaoPadrao": null,
    "prazoDias": 10,
    "prazoData": null,
    "dataInicio": "2026-11-03",
    "execucao": "Paralela"
  },
  "unidades": [
    { "descricao": "Matriz", "uf": "SP", "cidade": "São Paulo", "cep": "01310-100",
      "qtdeItens": 10000, "qtdeTecnicos": 4, "produtividade": null, "classificacao": null }
  ]
}
```

Resposta (resumo): `prazo` (status + alertas), `padrao` e/ou `otimizado` (unidades com custos unitários, fontes e
resultado coluna a coluna da planilha, mais `totais`) e `comparativo` (por categoria e por unidade).

## Esboço do cliente Dart

```dart
import 'dart:convert';
import 'package:http/http.dart' as http;

class CalculoDespesasApi {
  CalculoDespesasApi(this.baseUrl);
  final String baseUrl;

  Future<Map<String, dynamic>> calcular(Map<String, dynamic> req) async {
    final r = await http.post(
      Uri.parse('$baseUrl/api/v1/estimativas/calcular'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode(req),
    );
    final corpo = jsonDecode(utf8.decode(r.bodyBytes)) as Map<String, dynamic>;
    if (r.statusCode != 200) throw Exception(corpo['erro'] ?? 'Erro ${r.statusCode}');
    return corpo;
  }
}
```

## Próximos passos sugeridos para o app de inventário

- Autenticação (JWT) antes de expor a API publicamente — hoje não há login.
- Endpoint de apontamento de produtividade real por unidade/dia, para recalibrar a produtividade padrão.
