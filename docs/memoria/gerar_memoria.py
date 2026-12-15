"""Gera a memória de cálculo do projeto (Inventário de estoque + Despesas de viagem) em Excel, com fórmulas vivas.
Dados: Museu Catavento (relatório do sistema, 20/10/2026) e Projeto Ebanx (estimativa salva no sistema, 08/10/2026).
Uso: python gerar_memoria.py <ebanx_resp.json> <ebanx_req.json> <saida.xlsx>
"""
import json, sys
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
from openpyxl.workbook.defined_name import DefinedName
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.comments import Comment
from openpyxl.formatting.rule import CellIsRule, FormulaRule

resp = json.load(open(sys.argv[1], encoding='utf-8'))
req = json.load(open(sys.argv[2], encoding='utf-8'))
SAIDA = sys.argv[3]

ARIAL = 'Arial'
F = lambda **k: Font(name=ARIAL, size=k.pop('size', 10), **k)
AZUL_ESC = '1F4E79'
INPUT_FONT = F(color='0000FF')
LINK_FONT = F(color='008000')
FORM_FONT = F(color='000000')
SIS_FONT = F(color='7F7F7F', italic=True)
TIT = F(size=16, bold=True, color=AZUL_ESC)
SUB = F(size=12, bold=True, color='FFFFFF')
NEG = F(bold=True)
AMARELO = PatternFill('solid', fgColor='FFFF00')
CAB = PatternFill('solid', fgColor=AZUL_ESC)
CLARO = PatternFill('solid', fgColor='DDEBF7')
CINZA = PatternFill('solid', fgColor='F2F2F2')
VERDE = PatternFill('solid', fgColor='C6EFCE')
VERMELHO = PatternFill('solid', fgColor='FFC7CE')
fino = Side(style='thin', color='BFBFBF')
BORDA = Border(left=fino, right=fino, top=fino, bottom=fino)
WRAP = Alignment(wrap_text=True, vertical='top')
MOEDA = '"R$" #,##0.00;-"R$" #,##0.00;"-"'
MOEDA4 = '"R$" #,##0.0000'
PCT = '0.0%;-0.0%;"-"'
NUM2 = '#,##0.00;-#,##0.00;"-"'
INT = '#,##0;-#,##0;"-"'

wb = Workbook()
nomes = {}

def nomear(nome, ws, cel):
    ref = f"'{ws.title}'!${''.join(c for c in cel if c.isalpha())}${''.join(c for c in cel if c.isdigit())}"
    wb.defined_names[nome] = DefinedName(nome, attr_text=ref)
    nomes[nome] = ref

def titulo(ws, texto, sub=None, larguras=None):
    ws['A1'] = texto
    ws['A1'].font = TIT
    if sub:
        ws['A2'] = sub
        ws['A2'].font = F(italic=True, color='595959')
    for col, w in (larguras or {}).items():
        ws.column_dimensions[col].width = w
    ws.sheet_view.showGridLines = False

def secao(ws, linha, texto, ncols):
    ws.cell(linha, 1, texto).font = SUB
    for c in range(1, ncols + 1):
        ws.cell(linha, c).fill = CAB

def cabecalho(ws, linha, cols):
    for i, t in enumerate(cols, start=1):
        c = ws.cell(linha, i, t)
        c.font = NEG
        c.fill = CLARO
        c.border = BORDA
        c.alignment = Alignment(wrap_text=True, vertical='center')

def fmt_linha(ws, linha, ncols):
    for c in range(1, ncols + 1):
        ws.cell(linha, c).border = BORDA
        if ws.cell(linha, c).alignment.wrap_text is not True:
            ws.cell(linha, c).alignment = Alignment(vertical='top', wrap_text=c in (2, 6, 7))

# =====================================================================================
# Leia-me
# =====================================================================================
lm = wb.active
lm.title = 'Leia-me'
titulo(lm, 'Memória de cálculo — Cálculo de Despesas e Inventário de Estoque (AFIXCODE)',
       'Simulação com os dados do Museu Catavento (inventário) e do Projeto Ebanx (despesas de viagem)',
       {'A': 30, 'B': 110})
linhas = [
    ('Objetivo', 'Documentar, passo a passo e com fórmulas do Excel, como o sistema calcula (1) o dimensionamento, custo e valor ao '
                 'cliente do inventário de estoque e (2) as despesas de viagem da equipe. Cada linha mostra a regra em texto, o valor '
                 'calculado pela fórmula e o valor que o sistema gerou, com a coluna "Confere".'),
    ('Como usar', 'Células com fundo AMARELO e texto AZUL são premissas: altere-as e toda a planilha recalcula. Texto preto = fórmula. '
                  'Texto verde = valor puxado de outra aba. Texto cinza itálico = valor que o sistema calculou (referência para a conferência).'),
    ('Abas', '1) Inv - Premissas: dados do Catavento e premissas do inventário.  2) Inv - Cálculo: memória passo a passo.  '
             '3) Inv - Cronograma: distribuição das contagens por dia.  4) Desp - Parâmetros: tabela da planilha de vendas e preços '
             'pesquisados (Ebanx).  5) Desp - Cálculo: despesas por unidade, cálculo padrão e otimizado.  6) Validação: resumo de '
             'todas as conferências.'),
    ('Fonte — Catavento', 'Relatório "Museu Catavento - 2026-10-20.xlsx" gerado pela rotina Inventário de estoque do sistema '
                          '(calculado em 20/10/2026 13:01). Contato: Moab.'),
    ('Fonte — Ebanx', 'Estimativa "Projeto Ebanx" salva no histórico do sistema (modo Comparativo, 08/10/2026). Parâmetros da aba '
                      '"Config. Est. despesas" da Tabela de vendas AFIXCODE 1S2026_v4.xlsx; preços do cálculo otimizado vindos da '
                      'pesquisa online (Kayak, Momondo, Expedia, Skyscanner, Rentcars) e do valor padrão de refeição informado (R$ 120).'),
    ('Arredondamentos', 'ARRED.CIMA = arredonda para cima (dias, pessoas, carros, quartos). Valores intermediários de HH e produtividade '
                        'são arredondados em 2 casas, como no sistema. Tolerância da conferência: R$ 0,01 / 0,01 HH.'),
    ('Resultado da validação', None),
]
r = 4
for k, v in linhas:
    lm.cell(r, 1, k).font = NEG
    lm.cell(r, 1).alignment = WRAP
    if v is not None:
        lm.cell(r, 2, v).font = F()
        lm.cell(r, 2).alignment = WRAP
        lm.row_dimensions[r].height = max(15, 15 * (len(v) // 120 + 1))
    else:
        lm.cell(r, 2, "=Validação!B4").font = F(bold=True, size=12)
        lm.cell(r, 2).fill = CLARO
    r += 1
r += 1
lm.cell(r, 1, 'Legenda de cores').font = NEG
r += 1
for txt, font, fill in [('Premissa (editável)', INPUT_FONT, AMARELO), ('Fórmula', FORM_FONT, None),
                        ('Vínculo com outra aba', LINK_FONT, None), ('Valor do sistema (referência)', SIS_FONT, None)]:
    c = lm.cell(r, 1, txt)
    c.font = font
    if fill:
        c.fill = fill
    r += 1

# =====================================================================================
# Inv - Premissas
# =====================================================================================
ip = wb.create_sheet('Inv - Premissas')
titulo(ip, 'Inventário de estoque — premissas (Museu Catavento)', 'Altere as células amarelas para simular outros cenários.',
       {'A': 44, 'B': 18, 'C': 16, 'D': 70})
cabecalho(ip, 4, ['Premissa', 'Valor', 'Unidade', 'Origem / observação'])
premissas = [
    # (nome, rótulo, valor, unidade, formato, origem)
    ('sec', 'Cliente', None, None, None, None),
    ('Cliente', 'Cliente', 'Museu Catavento', '', None, 'Relatório do sistema (20/10/2026)'),
    ('Contato', 'Contato', 'Moab', '', None, 'Relatório do sistema'),
    ('sec', 'Estoque e locais', None, None, None, None),
    ('SKUs', 'Quantidade de SKUs', 638, 'SKUs', INT, 'Informado pelo usuário (relatório Catavento)'),
    ('Itens', 'Quantidade de itens (somatória)', 23800, 'itens', INT, 'Informado pelo usuário'),
    ('Locais', 'Quantidade de locais', 1, 'local', INT, 'Informado pelo usuário'),
    ('Galpoes_por_Local', 'Galpões por local', 1, 'galpão', INT, 'Informado pelo usuário'),
    ('Pct_Pequeno', 'Tipo de item — pequeno', 0.8, '% da base', PCT, 'Informado pelo usuário'),
    ('Pct_Grande', 'Tipo de item — grande', 0.2, '% da base', PCT, 'Informado pelo usuário'),
    ('Pct_Pesagem', 'Tipo de item — necessário pesagem', 0, '% da base', PCT, 'Informado pelo usuário'),
    ('Tipo_Local', 'Tipo de local', 'Complexo', '', None, 'Simples / Complexo (+20%) / Desorganizado (+35%) / Risco (análise do Glauco)'),
    ('sec', 'Produtividade, dias e inventariantes', None, None, None, None),
    ('Produtividade', 'Produtividade por SKU (item pequeno)', 120, 'SKUs/h/técnico', NUM2, 'Informado pelo usuário'),
    ('Fixar', 'Valor fixado pelo usuário', 'Inventariantes', '', None,
     '"Inventariantes" = informa a equipe e o sistema calcula os dias; "Dias" = informa os dias e o sistema calcula a equipe'),
    ('Inventariantes_Informado', 'Inventariantes informados (se fixado)', 5, 'pessoas', INT, 'Informado pelo usuário (Catavento: 5)'),
    ('Dias_Informado', 'Dias informados (se fixado)', 1, 'dias', INT, 'Usado só quando "Valor fixado" = Dias'),
    ('sec', 'Contagens e turno', None, None, None, None),
    ('Contagens', 'Número de contagens', 3, 'contagens', INT, '1ª completa, 2ª cega completa, 3ª só divergências (projeto original)'),
    ('Pct_Divergencia', 'SKUs que vão para a 3ª contagem', 0.3, '% dos SKUs', PCT, 'Catavento: 191 de 638 SKUs (30%); padrão do sistema = 10%'),
    ('Fator_Terceira', 'Produtividade da 3ª contagem', 0.5, 'fração da 1ª', NUM2, 'Projeto original: 40 ÷ 80 SKUs/h'),
    ('Fator_Grande', 'Fator de produtividade — item grande', 0.6, 'fração do pequeno', NUM2, 'Premissa do sistema (a calibrar em campo)'),
    ('Fator_Pesagem', 'Fator de produtividade — item com pesagem', 0.4, 'fração do pequeno', NUM2, 'Premissa do sistema (a calibrar em campo)'),
    ('Horas_Pagas', 'Horas pagas por dia', 8, 'h', NUM2, 'Turno A do projeto original'),
    ('Horas_Efetivas', 'Horas efetivas de contagem por dia', 6.5, 'h', NUM2, 'Turno A do projeto original'),
    ('Contadores_por_Lider', 'Inventariantes por líder', 9, 'pessoas', INT, 'Projeto original'),
    ('sec', 'Custos e preço', None, None, None, None),
    ('Base_Custo', 'Base do custo', 'Hora', '', None, '"Hora" = R$/hora × horas pagas; "Dia" = R$/dia'),
    ('Custo_Inventariante', 'Custo do inventariante', 160, 'R$ (por hora ou dia)', MOEDA, 'Informado pelo usuário'),
    ('Custo_Lider', 'Custo do líder', 250, 'R$ (por hora ou dia)', MOEDA, 'Informado pelo usuário'),
    ('Custo_Coordenador', 'Custo do coordenador', 250, 'R$ (por hora ou dia)', MOEDA, 'Informado pelo usuário'),
    ('Custo_Analista', 'Custo do analista de dados', 250, 'R$ (por hora ou dia)', MOEDA, 'Informado pelo usuário'),
    ('Contingencia', 'Contingência (sobre o custo)', 0, '%', PCT, 'Informado pelo usuário'),
    ('Impostos', 'Impostos (sobre o preço)', 0.18, '%', PCT, 'Alíquota da planilha de vendas (Config. Est. despesas)'),
    ('Margem', 'Margem (sobre o preço)', 0.2, '%', PCT, 'Premissa do sistema (editável)'),
]
r = 5
for nome, rot, val, un, fmt, orig in premissas:
    if nome == 'sec':
        secao(ip, r, rot, 4)
        r += 1
        continue
    ip.cell(r, 1, rot).font = F()
    c = ip.cell(r, 2, val)
    c.font = INPUT_FONT
    c.fill = AMARELO
    if fmt:
        c.number_format = fmt
    ip.cell(r, 3, un).font = F()
    ip.cell(r, 4, orig).font = F(color='595959')
    fmt_linha(ip, r, 4)
    nomear(nome, ip, f'B{r}')
    r += 1

r += 1
secao(ip, r, 'Acréscimo por tipo de local', 4)
r += 1
cabecalho(ip, r, ['Tipo de local', 'Acréscimo', '', 'Regra'])
r += 1
ini_local = r
for tipo, pct, regra in [('Simples', 0, 'Sem acréscimo'), ('Complexo', 0.2, '+20% no custo'),
                         ('Desorganizado', 0.35, '+35% no custo'), ('Risco', 0, 'Valor de referência — pendente de análise do Glauco')]:
    ip.cell(r, 1, tipo).font = F()
    c = ip.cell(r, 2, pct)
    c.font = INPUT_FONT
    c.fill = AMARELO
    c.number_format = PCT
    ip.cell(r, 4, regra).font = F(color='595959')
    fmt_linha(ip, r, 4)
    r += 1
wb.defined_names['Tabela_Locais'] = DefinedName('Tabela_Locais', attr_text=f"'Inv - Premissas'!$A${ini_local}:$B${r - 1}")

dv1 = DataValidation(type='list', formula1='"Simples,Complexo,Desorganizado,Risco"', allow_blank=False)
dv2 = DataValidation(type='list', formula1='"Inventariantes,Dias"', allow_blank=False)
dv3 = DataValidation(type='list', formula1='"Hora,Dia"', allow_blank=False)
for dv, nome in [(dv1, 'Tipo_Local'), (dv2, 'Fixar'), (dv3, 'Base_Custo')]:
    ip.add_data_validation(dv)
    dv.add(nomes[nome].split('!')[1].replace('$', ''))
ip.freeze_panes = 'A5'

# =====================================================================================
# Inv - Cálculo
# =====================================================================================
ic = wb.create_sheet('Inv - Cálculo')
titulo(ic, 'Inventário de estoque — memória de cálculo (Museu Catavento)',
       'Coluna C = fórmula do Excel; coluna E = valor gerado pelo sistema; coluna G = conferência.',
       {'A': 34, 'B': 70, 'C': 16, 'D': 12, 'E': 16, 'F': 12, 'G': 11})
cols_calc = ['Etapa', 'Regra (em texto)', 'Valor calculado', 'Unidade', 'Sistema', 'Diferença', 'Confere']
cabecalho(ic, 4, cols_calc)
# (nome, etapa, regra, fórmula, unidade, formato, valor do sistema ou None)
passos = [
    ('sec', 'Produtividade', None, None, None, None, None),
    ('Soma_Mix', 'Soma do tipo de item', 'pequeno + grande + pesagem (deve ser 100%)', '=Pct_Pequeno+Pct_Grande+Pct_Pesagem', '%', PCT, 1),
    ('Prod_Efetiva', 'Produtividade efetiva (mix)',
     'Média ponderada pelo tempo: 1 ÷ (%pequeno ÷ P + %grande ÷ (P × fator grande) + %pesagem ÷ (P × fator pesagem)), 2 casas',
     '=ROUND(Soma_Mix/(Pct_Pequeno/Produtividade+Pct_Grande/(Produtividade*Fator_Grande)+Pct_Pesagem/(Produtividade*Fator_Pesagem)),2)',
     'SKUs/h', NUM2, 105.88),
    ('sec', 'Contagens (horas-homem produtivas)', None, None, None, None, None),
    ('HH_1', '1ª contagem (completa)', 'SKUs ÷ produtividade efetiva', '=ROUND(SKUs/Prod_Efetiva,2)', 'HH', NUM2, 6.03),
    ('HH_2', '2ª contagem cega (completa)', 'SKUs ÷ produtividade efetiva (só se houver 2+ contagens)',
     '=IF(Contagens>=2,ROUND(SKUs/Prod_Efetiva,2),0)', 'HH', NUM2, 6.03),
    ('SKUs_3', 'SKUs na 3ª contagem', 'SKUs × % de divergência (arredondado)', '=IF(Contagens>=3,ROUND(SKUs*Pct_Divergencia,0),0)', 'SKUs', INT, 191),
    ('Prod_3', 'Produtividade da 3ª contagem', 'Produtividade efetiva × fator da 3ª, 2 casas', '=ROUND(Prod_Efetiva*Fator_Terceira,2)', 'SKUs/h', NUM2, 52.94),
    ('HH_3', '3ª contagem (divergências)', 'SKUs da 3ª ÷ produtividade da 3ª', '=IF(SKUs_3>0,ROUND(SKUs_3/Prod_3,2),0)', 'HH', NUM2, 3.61),
    ('HH_Produtivas', 'Horas-homem produtivas', '1ª + 2ª + 3ª', '=HH_1+HH_2+HH_3', 'HH', NUM2, 15.67),
    ('sec', 'Dias × inventariantes (um define o outro)', None, None, None, None, None),
    ('Inventariantes', 'Inventariantes', 'Se fixado: valor informado; senão ARRED.CIMA(HH ÷ (dias × horas efetivas))',
     '=IF(Fixar="Inventariantes",Inventariantes_Informado,MAX(1,ROUNDUP(HH_Produtivas/(Dias_Informado*Horas_Efetivas),0)))', 'pessoas', INT, 5),
    ('Dias', 'Dias de inventário', 'Se inventariantes fixados: ARRED.CIMA(HH ÷ (inventariantes × horas efetivas)); senão valor informado',
     '=IF(Fixar="Inventariantes",MAX(1,ROUNDUP(HH_Produtivas/(Inventariantes*Horas_Efetivas),0)),Dias_Informado)', 'dias', INT, 1),
    ('sec', 'Equipe de apoio', None, None, None, None, None),
    ('Galpoes', 'Galpões no total', 'locais × galpões por local', '=Locais*Galpoes_por_Local', 'galpões', INT, None),
    ('Lideres', 'Líderes', 'maior entre ARRED.CIMA(inventariantes ÷ inventariantes por líder) e 1 por galpão (limitado à equipe)',
     '=MAX(ROUNDUP(Inventariantes/Contadores_por_Lider,0),MIN(Galpoes,Inventariantes))', 'pessoas', INT, 1),
    ('Coordenadores', 'Coordenadores', '1 por local', '=Locais', 'pessoas', INT, 1),
    ('Analistas', 'Analista de dados', '1 por projeto', '=1', 'pessoa', INT, 1),
    ('Pessoas', 'Total de pessoas', 'inventariantes + líderes + coordenadores + analista', '=Inventariantes+Lideres+Coordenadores+Analistas', 'pessoas', INT, 8),
    ('HH_Pagas', 'Horas-homem pagas', 'pessoas × dias × horas pagas', '=Pessoas*Dias*Horas_Pagas', 'HH', NUM2, 64),
    ('Capacidade', 'Capacidade da equipe de contagem', 'inventariantes × dias × horas efetivas', '=Inventariantes*Dias*Horas_Efetivas', 'HH', NUM2, 32.5),
    ('Ocupacao', 'Ocupação da equipe', 'HH produtivas ÷ capacidade', '=ROUND(HH_Produtivas/Capacidade,4)', '%', '0.00%', 0.4822),
    ('sec', 'Custo da equipe', None, None, None, None, None),
    ('Diaria_Inv', 'Diária do inventariante', 'Base "Hora": custo × horas pagas; base "Dia": custo', '=IF(Base_Custo="Hora",Custo_Inventariante*Horas_Pagas,Custo_Inventariante)', 'R$/dia', MOEDA, 1280),
    ('Diaria_Lider', 'Diária do líder', 'idem', '=IF(Base_Custo="Hora",Custo_Lider*Horas_Pagas,Custo_Lider)', 'R$/dia', MOEDA, 2000),
    ('Diaria_Coord', 'Diária do coordenador', 'idem', '=IF(Base_Custo="Hora",Custo_Coordenador*Horas_Pagas,Custo_Coordenador)', 'R$/dia', MOEDA, 2000),
    ('Diaria_Analista', 'Diária do analista', 'idem', '=IF(Base_Custo="Hora",Custo_Analista*Horas_Pagas,Custo_Analista)', 'R$/dia', MOEDA, 2000),
    ('Custo_Inv_Total', 'Custo — inventariantes', 'inventariantes × dias × diária', '=Inventariantes*Dias*Diaria_Inv', 'R$', MOEDA, 6400),
    ('Custo_Lider_Total', 'Custo — líderes', 'líderes × dias × diária', '=Lideres*Dias*Diaria_Lider', 'R$', MOEDA, 2000),
    ('Custo_Coord_Total', 'Custo — coordenadores', 'coordenadores × dias × diária', '=Coordenadores*Dias*Diaria_Coord', 'R$', MOEDA, 2000),
    ('Custo_Analista_Total', 'Custo — analista', 'analista × dias × diária', '=Analistas*Dias*Diaria_Analista', 'R$', MOEDA, 2000),
    ('Mao_de_Obra', 'Custo de mão de obra', 'soma das funções', '=Custo_Inv_Total+Custo_Lider_Total+Custo_Coord_Total+Custo_Analista_Total', 'R$', MOEDA, 12400),
    ('sec', 'Valor a repassar ao cliente', None, None, None, None, None),
    ('Pct_Local', '% de acréscimo do local', 'tabela "Acréscimo por tipo de local" (Inv - Premissas)', '=INDEX(Tabela_Locais,MATCH(Tipo_Local,INDEX(Tabela_Locais,0,1),0),2)', '%', PCT, 0.2),
    ('Acrescimo_Local', 'Acréscimo do local', 'mão de obra × % do local', '=ROUND(Mao_de_Obra*Pct_Local,2)', 'R$', MOEDA, 2480),
    ('Contingencia_Valor', 'Contingência', '(mão de obra + acréscimo) × % contingência', '=ROUND((Mao_de_Obra+Acrescimo_Local)*Contingencia,2)', 'R$', MOEDA, 0),
    ('Custo_Total', 'Custo total', 'mão de obra + acréscimo + contingência', '=Mao_de_Obra+Acrescimo_Local+Contingencia_Valor', 'R$', MOEDA, 14880),
    ('Preco', 'VALOR A REPASSAR AO CLIENTE', 'custo total ÷ (1 − impostos − margem)', '=ROUND(Custo_Total/(1-Impostos-Margem),2)', 'R$', MOEDA, 24000),
    ('Impostos_Valor', 'Impostos (no preço)', 'preço × % impostos', '=ROUND(Preco*Impostos,2)', 'R$', MOEDA, 4320),
    ('Margem_Valor', 'Margem (no preço)', 'preço − custo − impostos', '=Preco-Custo_Total-Impostos_Valor', 'R$', MOEDA, 4800),
    ('Preco_SKU', 'Valor por SKU', 'preço ÷ SKUs', '=ROUND(Preco/SKUs,4)', 'R$/SKU', MOEDA4, 37.6176),
    ('Preco_Item', 'Valor por item', 'preço ÷ itens', '=IF(Itens>0,ROUND(Preco/Itens,4),0)', 'R$/item', MOEDA4, 1.0084),
    ('Preco_Dia', 'Valor por dia', 'preço ÷ dias', '=ROUND(Preco/Dias,2)', 'R$/dia', MOEDA, 24000),
    ('Pendente', 'Pendente de análise do Glauco?', 'SIM quando o tipo de local é "Risco"', '=IF(Tipo_Local="Risco","SIM","NÃO")', '', None, 'NÃO'),
]
checks = []  # (aba, item, célula calculada, célula sistema, célula status)
r = 5
for nome, etapa, regra, form, un, fmt, sis in passos:
    if nome == 'sec':
        secao(ic, r, etapa, 7)
        r += 1
        continue
    ic.cell(r, 1, etapa).font = NEG if nome in ('Preco', 'Custo_Total') else F()
    ic.cell(r, 2, regra).font = F(color='404040')
    c = ic.cell(r, 3, form)
    c.font = F(bold=nome in ('Preco', 'Custo_Total'))
    if fmt:
        c.number_format = fmt
    ic.cell(r, 4, un).font = F()
    nomear(nome, ic, f'C{r}')
    if sis is not None:
        s = ic.cell(r, 5, sis)
        s.font = SIS_FONT
        if fmt:
            s.number_format = fmt
        if isinstance(sis, str):
            ic.cell(r, 6, '')
            ic.cell(r, 7, f'=IF(C{r}=E{r},"OK","DIVERGE")')
        else:
            ic.cell(r, 6, f'=C{r}-E{r}').number_format = '0.0000;-0.0000;"-"'
            tol = 0.0001 if fmt in ('0.00%', PCT) else 0.01
            ic.cell(r, 7, f'=IF(ABS(F{r})<={tol},"OK","DIVERGE")')
        ic.cell(r, 7).font = NEG
        ic.cell(r, 7).alignment = Alignment(horizontal='center')
        checks.append(('Inventário', etapa, f"'Inv - Cálculo'!C{r}", f"'Inv - Cálculo'!E{r}", f"'Inv - Cálculo'!G{r}", fmt))
    if nome in ('Preco', 'Custo_Total'):
        for col in range(1, 8):
            ic.cell(r, col).fill = CLARO
    fmt_linha(ic, r, 7)
    r += 1
ic.conditional_formatting.add(f'G5:G{r}', CellIsRule(operator='equal', formula=['"OK"'], fill=VERDE))
ic.conditional_formatting.add(f'G5:G{r}', CellIsRule(operator='equal', formula=['"DIVERGE"'], fill=VERMELHO))
ic.freeze_panes = 'A5'
ic.cell(r + 1, 1, 'Avisos do sistema para o Catavento').font = NEG
ic.cell(r + 2, 1, '=IF(Dias<Contagens,Contagens&" contagens em "&Dias&" dia(s): mais de uma contagem no mesmo dia — a 2ª contagem cega deve ser feita por outra equipe ou em outro setor.","")').font = F()
ic.cell(r + 3, 1, '=IF(Ocupacao<0.6,"Equipe ocupada só "&TEXT(Ocupacao,"0,00%")&" do tempo disponível — dá para reduzir inventariantes ou dias.","")').font = F()

# =====================================================================================
# Inv - Cronograma
# =====================================================================================
cr = wb.create_sheet('Inv - Cronograma')
titulo(cr, 'Inventário de estoque — cronograma', 'As contagens ocupam a capacidade diária na ordem 1ª → 2ª → 3ª (até 15 dias).',
       {'A': 8, 'B': 20, 'C': 20, 'D': 20, 'E': 16, 'F': 16, 'G': 12})
cr['A4'] = 'Capacidade por dia (HH)'
cr['A4'].font = NEG
cr['D4'] = '=Inventariantes*Horas_Efetivas'
cr['D4'].number_format = NUM2
cr['A5'] = 'Fim acumulado de cada contagem (HH)'
cr['A5'].font = NEG
cr['B5'] = '=HH_1'
cr['C5'] = '=HH_1+HH_2'
cr['D5'] = '=HH_1+HH_2+HH_3'
for c in ('B5', 'C5', 'D5'):
    cr[c].number_format = NUM2
cabecalho(cr, 7, ['Dia', '1ª contagem (HH)', '2ª contagem cega (HH)', '3ª contagem (HH)', 'HH no dia', 'Capacidade', 'Ocupação'])
for i in range(15):
    lr = 8 + i
    d = i + 1
    cr.cell(lr, 1, f'=IF({d}<=Dias,{d},"")')
    ini, fim = f'$D$4*({d}-1)', f'$D$4*{d}'
    cr.cell(lr, 2, f'=IF($A{lr}="","",MAX(0,MIN($B$5,{fim})-MAX(0,{ini})))')
    cr.cell(lr, 3, f'=IF($A{lr}="","",MAX(0,MIN($C$5,{fim})-MAX($B$5,{ini})))')
    cr.cell(lr, 4, f'=IF($A{lr}="","",MAX(0,MIN($D$5,{fim})-MAX($C$5,{ini})))')
    cr.cell(lr, 5, f'=IF($A{lr}="","",B{lr}+C{lr}+D{lr})')
    cr.cell(lr, 6, f'=IF($A{lr}="","",$D$4)')
    cr.cell(lr, 7, f'=IF($A{lr}="","",IF(F{lr}=0,0,E{lr}/F{lr}))')
    for col in range(2, 7):
        cr.cell(lr, col).number_format = NUM2
    cr.cell(lr, 7).number_format = '0.0%'
    fmt_linha(cr, lr, 7)
lt = 23
cr.cell(lt, 1, 'Total').font = NEG
for col, letra in zip(range(2, 6), 'BCDE'):
    cr.cell(lt, col, f'=SUM({letra}8:{letra}22)').number_format = NUM2
    cr.cell(lt, col).font = NEG
cr.cell(lt + 1, 1, 'Confere com HH produtivas?').font = NEG
cr.cell(lt + 1, 5, f'=IF(ABS(E{lt}-HH_Produtivas)<=0.01,"OK","DIVERGE")').font = NEG
checks.append(('Inventário', 'Cronograma distribui todas as HH', f"'Inv - Cronograma'!E{lt}", 'HH_Produtivas', f"'Inv - Cronograma'!E{lt + 1}", NUM2))
cr.cell(lt + 3, 1, 'Sistema (relatório Catavento): dia 1 — 1ª contagem 6,03 HH · 2ª cega 6,03 HH · 3ª 3,61 HH · capacidade 32,5 HH · ocupação 48%').font = SIS_FONT

# =====================================================================================
# Desp - Parâmetros
# =====================================================================================
dp = wb.create_sheet('Desp - Parâmetros')
titulo(dp, 'Despesas de viagem — parâmetros (Projeto Ebanx)',
       'Tabela "Config. Est. despesas" da Tabela de vendas AFIXCODE 1S2026_v4.xlsx + preços do cálculo otimizado.',
       {'A': 40, 'B': 18, 'C': 18, 'D': 80})
cabecalho(dp, 4, ['Parâmetro geral', 'Valor', '', 'Origem'])
gerais = [
    ('Prod_Despesas', 'Produtividade padrão (itens/dia/técnico)', 190, INT, 'Planilha de vendas — Config. Est. despesas, C63'),
    ('Passageiros_Carro', 'Passageiros por carro', 5, INT, 'Planilha de vendas — C64'),
    ('Soma_Impostos', 'Soma impostos (S/N)', 'N', None, 'Planilha de vendas — C65'),
    ('Aliquota', 'Alíquota de impostos', 0.18, PCT, 'Planilha de vendas — C66'),
    ('FDS_Planilha', 'Reproduzir planilha nos finais de semana (S/N)', 'S', None,
     'Parâmetro do sistema: "S" = sempre soma FDS, como a planilha original (coluna F usa PROCV col. 12)'),
    ('Refeicao_Padrao', 'Vr. refeição padrão (cabeçalho do Ebanx)', 120, MOEDA, 'Informado pelo usuário — usado só no otimizado (diária = 2 × refeição)'),
]
r = 5
for nome, rot, val, fmt, orig in gerais:
    dp.cell(r, 1, rot).font = F()
    c = dp.cell(r, 2, val)
    c.font = INPUT_FONT
    c.fill = AMARELO
    if fmt:
        c.number_format = fmt
    dp.cell(r, 4, orig).font = F(color='595959')
    fmt_linha(dp, r, 4)
    nomear(nome, dp, f'B{r}')
    r += 1

u_p = resp['padrao']['unidades']
u_o = resp['otimizado']['unidades']
regs = [('PR - Capital', u_p[0]['precos']), ('SP - Capital', u_p[1]['precos'])]
r += 1
secao(dp, r, 'Custos por classificação (planilha) — usados no cálculo PADRÃO', 4)
r += 1
cabecalho(dp, r, ['Item', 'PR - Capital', 'SP - Capital', 'Observação'])
r += 1
itens_reg = [
    ('Hospedagem diária (quarto duplo)', 'hospedagemDiariaDuplo', MOEDA, 'Coluna F'),
    ('Alimentação diária por técnico', 'alimentacaoDiariaTecnico', MOEDA, 'Coluna G'),
    ('Locação de carro (diária)', 'locacaoCarroDiaria', MOEDA, 'Coluna H'),
    ('Locomoção (diária)', 'locomocaoDiaria', MOEDA, 'Coluna I'),
    ('Locomoção (único)', 'locomocaoUnico', MOEDA, 'Coluna J'),
    ('Usa aéreo (S/N)', 'usaAereo', None, 'Coluna K'),
    ('Passagem aérea ida+volta por técnico', 'passagemAereaPorTecnico', MOEDA, 'Coluna L'),
    ('% outros', 'percentualOutros', PCT, 'Coluna M'),
    ('Trabalha fim de semana — ST_FDS (S/N)', 'trabalhaFimDeSemana', None, 'Coluna N'),
]
ref_pad = {}
for rot, campo, fmt, obs in itens_reg:
    dp.cell(r, 1, rot).font = F()
    for j, (cod, pr) in enumerate(regs):
        v = pr[campo]
        if isinstance(v, bool):
            v = 'S' if v else 'N'
        c = dp.cell(r, 2 + j, v)
        c.font = INPUT_FONT
        c.fill = AMARELO
        if fmt:
            c.number_format = fmt
        ref_pad[(campo, j)] = f"'Desp - Parâmetros'!${'BC'[j]}${r}"
    dp.cell(r, 4, obs).font = F(color='595959')
    fmt_linha(dp, r, 4)
    r += 1

r += 1
secao(dp, r, 'Preços do cálculo OTIMIZADO (pesquisa online / valores padrão)', 4)
r += 1
cabecalho(dp, r, ['Item', 'Curitiba (PR)', 'São Paulo (SP)', 'Fonte'])
r += 1

def fontes(u, item):
    nomes_f = [f['origem'] for f in u['fontes'] if f['item'] == item]
    return '; '.join(nomes_f[:3]) if nomes_f else 'Planilha'

ref_oti = {}
itens_oti = [
    ('Hospedagem diária (quarto duplo)', 'hospedagemDiariaDuplo', MOEDA, 'Hospedagem'),
    ('Alimentação diária por técnico', 'alimentacaoDiariaTecnico', MOEDA, 'Alimentação'),
    ('Locação de carro (diária)', 'locacaoCarroDiaria', MOEDA, 'Locação de carro'),
    ('Passagem aérea ida+volta por técnico', 'passagemAereaPorTecnico', MOEDA, 'Passagem aérea'),
]
for rot, campo, fmt, item in itens_oti:
    dp.cell(r, 1, rot).font = F()
    for j in range(2):
        if campo == 'alimentacaoDiariaTecnico':
            c = dp.cell(r, 2 + j, '=2*Refeicao_Padrao')
            c.font = FORM_FONT
        else:
            c = dp.cell(r, 2 + j, u_o[j]['precos'][campo])
            c.font = INPUT_FONT
            c.fill = AMARELO
        c.number_format = fmt
        ref_oti[(campo, j)] = f"'Desp - Parâmetros'!${'BC'[j]}${r}"
    txt = 'Valor padrão: 2 × refeição (almoço + jantar)' if campo == 'alimentacaoDiariaTecnico' else \
        f"CWB: {fontes(u_o[0], item)} | SP: {fontes(u_o[1], item)}"
    dp.cell(r, 4, txt).font = F(color='595959')
    fmt_linha(dp, r, 4)
    dp.cell(r, 4).alignment = WRAP
    r += 1
dp.cell(r, 1, 'Locomoção, % outros, aéreo e FDS do otimizado = mesmos da planilha.').font = F(italic=True, color='595959')

# =====================================================================================
# Desp - Cálculo
# =====================================================================================
dc = wb.create_sheet('Desp - Cálculo')
titulo(dc, 'Despesas de viagem — memória de cálculo (Projeto Ebanx)',
       'Mesmas colunas da aba "Estimativa de despesas" da planilha de vendas (E a U). Execução sequencial; início 05/11/2026.',
       {'A': 34, 'B': 62, 'C': 15, 'D': 15, 'E': 15, 'F': 15, 'G': 10, 'H': 10})
ents = req['unidades']
blocos = [('PADRÃO (planilha)', 'padrao', u_p, ref_pad), ('OTIMIZADO (pesquisa online)', 'otimizado', u_o, ref_oti)]
r = 4
tot_cells = {}
for nome_bloco, chave, us, refs in blocos:
    secao(dc, r, f'Cálculo {nome_bloco}', 8)
    r += 1
    cabecalho(dc, r, ['Item', 'Regra (em texto)', 'Curitiba (PR - Capital)', 'São Paulo (SP - Capital)', 'Sistema CWB', 'Sistema SP', 'Confere CWB', 'Confere SP'])
    r += 1
    linha = {}

    def ref(campo, j):
        if chave == 'otimizado' and (campo, j) in ref_oti:
            return ref_oti[(campo, j)]
        return ref_pad[(campo, j)]

    def add(chave_l, item, regra, f_cwb, f_sp, fmt, sis_campo=None, destaque=False):
        global r
        dc.cell(r, 1, item).font = NEG if destaque else F()
        dc.cell(r, 2, regra).font = F(color='404040')
        for j, fx in enumerate((f_cwb, f_sp)):
            c = dc.cell(r, 3 + j, fx)
            c.font = F(bold=destaque, color='008000' if isinstance(fx, str) and fx.startswith("='Desp - Par") else '000000')
            if fmt:
                c.number_format = fmt
        if sis_campo:
            for j in range(2):
                v = us[j]['resultado'][sis_campo]
                if isinstance(v, bool):
                    v = 'S' if v else 'N'
                s = dc.cell(r, 5 + j, v)
                s.font = SIS_FONT
                if fmt:
                    s.number_format = fmt
                col_calc = 'CD'[j]
                col_sis = 'EF'[j]
                if isinstance(v, str):
                    dc.cell(r, 7 + j, f'=IF({col_calc}{r}={col_sis}{r},"OK","DIVERGE")')
                else:
                    dc.cell(r, 7 + j, f'=IF(ABS({col_calc}{r}-{col_sis}{r})<=0.01,"OK","DIVERGE")')
                dc.cell(r, 7 + j).font = NEG
                dc.cell(r, 7 + j).alignment = Alignment(horizontal='center')
                checks.append((f'Despesas {chave}', f'{item} — {"Curitiba" if j == 0 else "São Paulo"}',
                               f"'Desp - Cálculo'!{col_calc}{r}", f"'Desp - Cálculo'!{col_sis}{r}", f"'Desp - Cálculo'!{'GH'[j]}{r}", fmt))
        if destaque:
            for col in range(1, 9):
                dc.cell(r, col).fill = CLARO
        fmt_linha(dc, r, 8)
        linha[chave_l] = r
        r += 1

    L = lambda k, col: f'{col}{linha[k]}'
    add('itens', 'Qtde de itens', 'Informado na unidade', ents[0]['qtdeItens'], ents[1]['qtdeItens'], INT)
    add('tec', 'Qtde de técnicos', 'Informado na unidade', ents[0]['qtdeTecnicos'], ents[1]['qtdeTecnicos'], INT)
    add('prod', 'Produtividade (itens/dia/técnico)', 'Informado na unidade (padrão 190)', ents[0]['produtividade'], ents[1]['produtividade'], INT)
    for k in ('itens', 'tec', 'prod'):
        for col in 'CD':
            dc[L(k, col)].font = INPUT_FONT
            dc[L(k, col)].fill = AMARELO
    add('h_d', 'Hospedagem diária (duplo)', 'Parâmetros', f"={ref('hospedagemDiariaDuplo', 0)}", f"={ref('hospedagemDiariaDuplo', 1)}", MOEDA)
    add('a_d', 'Alimentação diária/técnico', 'Parâmetros', f"={ref('alimentacaoDiariaTecnico', 0)}", f"={ref('alimentacaoDiariaTecnico', 1)}", MOEDA)
    add('l_d', 'Locação de carro diária', 'Parâmetros', f"={ref('locacaoCarroDiaria', 0)}", f"={ref('locacaoCarroDiaria', 1)}", MOEDA)
    add('ld_d', 'Locomoção diária', 'Parâmetros', f"={ref('locomocaoDiaria', 0)}", f"={ref('locomocaoDiaria', 1)}", MOEDA)
    add('lu_d', 'Locomoção único', 'Parâmetros', f"={ref('locomocaoUnico', 0)}", f"={ref('locomocaoUnico', 1)}", MOEDA)
    add('aer', 'Usa aéreo', 'Parâmetros (transporte automático = regra da planilha)', f"={ref('usaAereo', 0)}", f"={ref('usaAereo', 1)}", None)
    add('p_d', 'Passagem aérea por técnico', 'Parâmetros', f"={ref('passagemAereaPorTecnico', 0)}", f"={ref('passagemAereaPorTecnico', 1)}", MOEDA)
    add('pct', '% outros', 'Parâmetros', f"={ref('percentualOutros', 0)}", f"={ref('percentualOutros', 1)}", PCT)
    add('fds_p', 'ST_FDS da classificação', 'Parâmetros', f"={ref('trabalhaFimDeSemana', 0)}", f"={ref('trabalhaFimDeSemana', 1)}", None)
    f2 = lambda tmpl: tuple(tmpl.replace('#', col) for col in 'CD')
    add('E', 'E — Dias de trabalho', 'ARRED.CIMA(itens ÷ técnicos ÷ produtividade)', *f2(f"=ROUNDUP({L('itens', '#')}/{L('tec', '#')}/{L('prod', '#')},0)"), INT, 'diasTrabalho')
    add('G', 'G — Finais de semana', 'Se FDS da planilha = S ou ST_FDS = S: ARRED.BAIXO(dias ÷ 5); senão 0',
        *f2(f"=IF(OR(FDS_Planilha=\"S\",{L('fds_p', '#')}=\"S\"),INT({L('E', '#')}/5),0)"), INT, 'finaisDeSemana')
    add('H', 'H — Dias para despesas', 'dias + FDS × 2', *f2(f"={L('E', '#')}+{L('G', '#')}*2"), INT, 'diasDespesa')
    add('I', 'I — Quartos (duplos)', 'ARRED.CIMA(técnicos ÷ 2)', *f2(f"=ROUNDUP({L('tec', '#')}/2,0)"), INT, 'quartos')
    add('J', 'J — Hospedagem', 'diária × dias p/ despesas × quartos', *f2(f"={L('h_d', '#')}*{L('H', '#')}*{L('I', '#')}"), MOEDA, 'hospedagem')
    add('K', 'K — Alimentação', 'diária × dias p/ despesas × técnicos', *f2(f"={L('a_d', '#')}*{L('H', '#')}*{L('tec', '#')}"), MOEDA, 'alimentacao')
    add('L', 'L — Carros', 'ARRED.CIMA(técnicos ÷ passageiros por carro)', *f2(f"=ROUNDUP({L('tec', '#')}/Passageiros_Carro,0)"), INT, 'carros')
    add('M', 'M — Locação de carro', 'diária × dias p/ despesas × carros', *f2(f"={L('l_d', '#')}*{L('H', '#')}*{L('L', '#')}"), MOEDA, 'locacaoCarro')
    add('N', 'N — Locomoção diária', 'diária × dias p/ despesas', *f2(f"={L('ld_d', '#')}*{L('H', '#')}"), MOEDA, 'locomocaoDiaria')
    add('O', 'O — Locomoção único', 'valor fixo', *f2(f"={L('lu_d', '#')}"), MOEDA, 'locomocaoUnico')
    add('Q', 'Q — Passagem aérea', 'Se usa aéreo: passagem × técnicos; senão 0', *f2(f"=IF({L('aer', '#')}=\"S\",{L('p_d', '#')}*{L('tec', '#')},0)"), MOEDA, 'passagemAerea')
    add('DT', 'Deslocamento terrestre', 'Só para transporte "Carro alugado" ou "Ônibus" (Ebanx = automático → 0)', 0, 0, MOEDA, 'deslocamentoTerrestre')
    add('R', 'R — Outros', '% outros × (J + K + M + N + O + Q + desloc.)',
        *f2(f"=ROUND(({L('J', '#')}+{L('K', '#')}+{L('M', '#')}+{L('N', '#')}+{L('O', '#')}+{L('Q', '#')}+{L('DT', '#')})*{L('pct', '#')},2)"), MOEDA, 'outros')
    add('S', 'S — Subtotal', 'J + K + M + N + O + Q + desloc. + R',
        *f2(f"={L('J', '#')}+{L('K', '#')}+{L('M', '#')}+{L('N', '#')}+{L('O', '#')}+{L('Q', '#')}+{L('DT', '#')}+{L('R', '#')}"), MOEDA, 'subtotal')
    add('T', 'T — Impostos', 'Se soma impostos = S: subtotal ÷ (1 − alíquota) − subtotal; senão 0',
        *f2(f"=IF(Soma_Impostos=\"S\",ROUND({L('S', '#')}/(1-Aliquota)-{L('S', '#')},2),0)"), MOEDA, 'impostos')
    add('U', 'U — TOTAL', 'subtotal + impostos', *f2(f"={L('S', '#')}+{L('T', '#')}"), MOEDA, 'total', destaque=True)
    # total do cenário
    dc.cell(r, 1, f'Total do cálculo {nome_bloco.split()[0].lower()}').font = NEG
    dc.cell(r, 2, 'Curitiba + São Paulo').font = F(color='404040')
    dc.cell(r, 3, f"={L('U', 'C')}+{L('U', 'D')}").number_format = MOEDA
    dc.cell(r, 3).font = NEG
    s = dc.cell(r, 5, resp[chave]['totais']['total'])
    s.font = SIS_FONT
    s.number_format = MOEDA
    dc.cell(r, 7, f'=IF(ABS(C{r}-E{r})<=0.01,"OK","DIVERGE")').font = NEG
    checks.append((f'Despesas {chave}', 'Total do cenário', f"'Desp - Cálculo'!C{r}", f"'Desp - Cálculo'!E{r}", f"'Desp - Cálculo'!G{r}", MOEDA))
    for col in range(1, 9):
        dc.cell(r, col).fill = CLARO
    fmt_linha(dc, r, 8)
    tot_cells[chave] = f'C{r}'
    dias_cells = (L('E', 'C'), L('E', 'D'))
    r += 2

secao(dc, r, 'Comparativo e prazo', 8)
r += 1
comp = resp['comparativo']['total']
for rot, form, sis, fmt in [
    ('Diferença (otimizado − padrão)', f"={tot_cells['otimizado']}-{tot_cells['padrao']}", comp['otimizado'] - comp['padrao'], MOEDA),
    ('Variação %', f"=IF({tot_cells['padrao']}=0,0,ROUND(({tot_cells['otimizado']}-{tot_cells['padrao']})/{tot_cells['padrao']},3))", round((comp['otimizado'] - comp['padrao']) / comp['padrao'], 3), PCT),
    ('Dias úteis necessários (execução sequencial)', f"={dias_cells[0]}+{dias_cells[1]}", resp['prazo']['diasNecessarios'], INT),
]:
    dc.cell(r, 1, rot).font = NEG
    dc.cell(r, 3, form).number_format = fmt
    s = dc.cell(r, 5, sis)
    s.font = SIS_FONT
    s.number_format = fmt
    tol = 0.001 if fmt == PCT else 0.01
    dc.cell(r, 7, f'=IF(ABS(C{r}-E{r})<={tol},"OK","DIVERGE")').font = NEG
    checks.append(('Despesas comparativo', rot, f"'Desp - Cálculo'!C{r}", f"'Desp - Cálculo'!E{r}", f"'Desp - Cálculo'!G{r}", fmt))
    fmt_linha(dc, r, 8)
    r += 1
dc.conditional_formatting.add(f'G4:H{r}', CellIsRule(operator='equal', formula=['"OK"'], fill=VERDE))
dc.conditional_formatting.add(f'G4:H{r}', CellIsRule(operator='equal', formula=['"DIVERGE"'], fill=VERMELHO))
dc.freeze_panes = 'C4'

# =====================================================================================
# Validação
# =====================================================================================
va = wb.create_sheet('Validação')
titulo(va, 'Validação — fórmulas da planilha × valores do sistema', None, {'A': 24, 'B': 52, 'C': 16, 'D': 16, 'E': 14, 'F': 12})
va['A4'] = 'Resultado geral'
va['A4'].font = NEG
n = len(checks)
ini, fim = 9, 9 + n + 3
va['B4'] = f'=IF(COUNTIF(F{ini}:F{fim},"DIVERGE")=0,"TUDO CONFERE — "&COUNTIF(F{ini}:F{fim},"OK")&" verificações OK","ATENÇÃO: "&COUNTIF(F{ini}:F{fim},"DIVERGE")&" divergência(s)")'
va['B4'].font = F(bold=True, size=12)
va.conditional_formatting.add('B4', FormulaRule(formula=[f'COUNTIF(F{ini}:F{fim},"DIVERGE")=0'], fill=VERDE))
va.conditional_formatting.add('B4', FormulaRule(formula=[f'COUNTIF(F{ini}:F{fim},"DIVERGE")>0'], fill=VERMELHO))
va['A5'] = 'Verificações'
va['A5'].font = NEG
va['B5'] = f'=COUNTA(B{ini}:B{fim})'
va['A6'] = 'Tolerância'
va['A6'].font = NEG
va['B6'] = 'R$ 0,01 / 0,01 HH / 0,01% (arredondamentos)'
cabecalho(va, 8, ['Área', 'Item', 'Planilha', 'Sistema', 'Diferença', 'Status'])
r = ini
for area, item, calc, sis, st, fmt in checks:
    va.cell(r, 1, area).font = F()
    va.cell(r, 2, item).font = F()
    va.cell(r, 3, f'={calc}')
    va.cell(r, 4, f'={sis}')
    va.cell(r, 5, f'=IF(ISNUMBER(C{r}),C{r}-D{r},"")').number_format = '0.0000;-0.0000;"-"'
    va.cell(r, 6, f'={st}').font = NEG
    if fmt:
        va.cell(r, 3).number_format = fmt
        va.cell(r, 4).number_format = fmt
    fmt_linha(va, r, 6)
    r += 1
# regras de consistência das premissas
for item, form in [
    ('Tipo de item soma 100%', '=IF(ABS(Soma_Mix-1)<=0.005,"OK","DIVERGE")'),
    ('Horas efetivas ≤ horas pagas', '=IF(Horas_Efetivas<=Horas_Pagas,"OK","DIVERGE")'),
    ('Impostos + margem < 100%', '=IF(Impostos+Margem<1,"OK","DIVERGE")'),
]:
    va.cell(r, 1, 'Consistência').font = F()
    va.cell(r, 2, item).font = F()
    va.cell(r, 6, form).font = NEG
    fmt_linha(va, r, 6)
    r += 1
va.conditional_formatting.add(f'F{ini}:F{r}', CellIsRule(operator='equal', formula=['"OK"'], fill=VERDE))
va.conditional_formatting.add(f'F{ini}:F{r}', CellIsRule(operator='equal', formula=['"DIVERGE"'], fill=VERMELHO))
va.freeze_panes = 'A9'

for ws in wb.worksheets:
    ws.page_setup.orientation = 'landscape'
    ws.page_setup.paperSize = ws.PAPERSIZE_A4
    ws.page_setup.fitToWidth = 1
    ws.page_setup.fitToHeight = 0
    ws.sheet_properties.pageSetUpPr.fitToPage = True
    for row in ws.iter_rows():
        for c in row:
            if c.value is not None and c.font.name != ARIAL:
                c.font = Font(name=ARIAL, size=c.font.size or 10, bold=c.font.bold, italic=c.font.italic, color=c.font.color)

wb.save(SAIDA)
print('ok', SAIDA, 'verificações:', len(checks) + 3)
