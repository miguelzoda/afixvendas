import sys
from openpyxl import load_workbook

p = sys.argv[1]
wf = load_workbook(p)                  # fórmulas
wv = load_workbook(p, data_only=True)  # valores calculados pelo Excel
ERROS = ('#DIV/0!', '#N/A', '#NAME?', '#NULL!', '#NUM!', '#REF!', '#VALUE!', '#SPILL!', '#CALC!')
total_f, erros, vazias = 0, [], []
for ws in wf.worksheets:
    wsv = wv[ws.title]
    for row in ws.iter_rows():
        for c in row:
            if isinstance(c.value, str) and c.value.startswith('='):
                total_f += 1
                v = wsv[c.coordinate].value
                if isinstance(v, str) and v.strip() in ERROS:
                    erros.append((ws.title, c.coordinate, v, c.value[:80]))
                if v is None and 'IF(' not in c.value:
                    vazias.append((ws.title, c.coordinate, c.value[:80]))
print('formulas:', total_f, '| erros:', len(erros), '| sem valor:', len(vazias))
for e in erros[:30]: print('ERRO', e)
for e in vazias[:30]: print('VAZIA', e)

va = wv['Validação']
print('Resultado geral:', va['B4'].value, '| verificações:', va['B5'].value)
diverg = [(r[0].value, r[1].value, r[2].value, r[3].value, r[5].value) for r in va.iter_rows(min_row=9) if r[5].value not in (None, 'OK')]
print('divergências:', len(diverg))
for d in diverg: print('  ', d)

ic = wv['Inv - Cálculo']
for r in ic.iter_rows(min_row=5):
    if r[0].value and r[2].value is not None and r[0].value in ('Produtividade efetiva (mix)', 'Horas-homem produtivas', 'Inventariantes',
            'Dias de inventário', 'Total de pessoas', 'Custo total', 'VALOR A REPASSAR AO CLIENTE'):
        print(f'  CATAVENTO {r[0].value}: planilha={r[2].value} sistema={r[4].value} {r[6].value}')
dc = wv['Desp - Cálculo']
for r in dc.iter_rows(min_row=4):
    if r[0].value and str(r[0].value).startswith(('U — TOTAL', 'Total do cálculo', 'Diferença', 'Dias úteis')):
        print(f'  EBANX {r[0].value}: CWB={r[2].value} SP={r[3].value} | sistema {r[4].value} {r[5].value} | {r[6].value} {r[7].value}')
cr = wv['Inv - Cronograma']
print('  cronograma dia 1:', [cr.cell(8, c).value for c in range(1, 8)], '| total', cr['E23'].value, cr['E24'].value)
print('  avisos:', ic.cell(ic.max_row - 1, 1).value, '|', ic.cell(ic.max_row, 1).value)
