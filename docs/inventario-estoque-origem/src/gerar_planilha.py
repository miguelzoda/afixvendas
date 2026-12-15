from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
from openpyxl.utils import get_column_letter

wb = Workbook()
F = "Arial"
blue = Font(name=F, color="0000FF")
black = Font(name=F)
bold = Font(name=F, bold=True)
title = Font(name=F, bold=True, size=14)
hdr_font = Font(name=F, bold=True, color="FFFFFF")
hdr_fill = PatternFill("solid", fgColor="1F4E78")
sec_fill = PatternFill("solid", fgColor="D9E1F2")
yellow = PatternFill("solid", fgColor="FFFF00")
tot_fill = PatternFill("solid", fgColor="F2F2F2")
thin = Side(style="thin", color="BFBFBF")
box = Border(left=thin, right=thin, top=thin, bottom=thin)
BRL = 'R$ #,##0.00;(R$ #,##0.00);-'
NUM = '#,##0;(#,##0);-'
DEC = '#,##0.0;(#,##0.0);-'
PCT = '0.0%'

# ---------------- Premissas ----------------
p = wb.active
p.title = "Premissas"
p["A1"] = "Inventário de estoque – Premissas de dimensionamento"; p["A1"].font = title
p["A2"] = "Legenda: células com fundo amarelo e texto azul são editáveis. As demais abas recalculam automaticamente."
p["A2"].font = Font(name=F, italic=True, color="595959")

rows = [
 ("sec","Dados do cliente"),
 ("in","Quantidade de SKUs",9213,NUM,"Informado pelo cliente"),
 ("in","Quantidade de peças",58121,NUM,"Informado pelo cliente"),
 ("f","Média de peças por SKU","=B6/B5",DEC,"Calculado"),
 ("blank",),
 ("sec","Produtividade (técnico experiente, coletor, bins endereçados)"),
 ("in","Produtividade 1ª e 2ª contagem (SKUs/h por técnico)",80,NUM,"Estimativa: ~45 s por posição (localizar bin, contar, registrar)"),
 ("in","% de SKUs que vão para a 3ª contagem",0.10,PCT,"Estimativa de divergência entre 1ª e 2ª contagem"),
 ("in","Produtividade 3ª contagem (SKUs/h por técnico)",40,NUM,"Menor, pois inclui investigação da divergência"),
 ("blank",),
 ("sec","Jornada"),
 ("in","Cenário A – horas pagas por turno",8,DEC,"Turno padrão"),
 ("in","Cenário A – horas efetivas de contagem",6.5,DEC,"Desconta briefing, deslocamento, intervalos e fechamento"),
 ("in","Cenário B – horas pagas por turno",12,DEC,"Janela do cliente 17h–05h"),
 ("in","Cenário B – horas efetivas de contagem",10,DEC,"Desconta briefing, deslocamento, intervalos e fechamento"),
 ("blank",),
 ("sec","Equipe de apoio"),
 ("in","Técnicos contadores por líder",9,NUM,"1 líder para cada ~9 contadores"),
 ("in","Coordenadores por dia",1,NUM,"Coordenação geral do inventário"),
 ("in","Analistas de dados por dia",1,NUM,"Carga da lista final, conciliação e controle de divergências"),
 ("blank",),
 ("sec","Custo"),
 ("in","Valor da hora-homem (R$)",160,BRL,"Informado pelo usuário"),
 ("in","Contingência sobre o custo (%)",0,PCT,"Opcional – reserva para imprevistos"),
]
r = 4
for row in rows:
    if row[0]=="sec":
        p.cell(r,1,row[1]).font = bold
        for c in range(1,4): p.cell(r,c).fill = sec_fill
    elif row[0] in ("in","f"):
        _, lab, val, fmt, note = row
        p.cell(r,1,lab).font = black
        c = p.cell(r,2,val); c.number_format = fmt; c.border = box
        if row[0]=="in":
            c.font = blue; c.fill = yellow
        else:
            c.font = black
        p.cell(r,3,note).font = Font(name=F, color="595959")
    r += 1
p.column_dimensions["A"].width = 54
p.column_dimensions["B"].width = 16
p.column_dimensions["C"].width = 62

# Premissas cell map (check)
P = dict(SKU="Premissas!$B$5", PECAS="Premissas!$B$6", PROD="Premissas!$B$10",
         DIV="Premissas!$B$11", PROD3="Premissas!$B$12",
         A_PAGO="Premissas!$B$15", A_EF="Premissas!$B$16",
         B_PAGO="Premissas!$B$17", B_EF="Premissas!$B$18",
         LID="Premissas!$B$21", COORD="Premissas!$B$22", ANAL="Premissas!$B$23",
         HH="Premissas!$B$26", CONT="Premissas!$B$27")

# ---------------- Cálculo ----------------
c = wb.create_sheet("Cálculo")
c["A1"] = "Inventário de estoque – Cálculo de equipe e custo"; c["A1"].font = title
c["A2"] = "Uma contagem por dia: 1ª contagem completa, 2ª contagem cega completa, 3ª contagem só das divergências."
c["A2"].font = Font(name=F, italic=True, color="595959")
heads = ["Contagem","Dia","SKUs a contar","Produtividade (SKUs/h)","Horas-homem produtivas",
         "Técnicos contadores","Líderes","Coordenador","Analista de dados","Total de pessoas",
         "Horas pagas por pessoa","Horas-homem pagas","Custo (R$)"]

def block(start, name, pago, ef):
    c.cell(start,1,name).font = bold
    for col in range(1,14): c.cell(start,col).fill = sec_fill
    h = start+1
    for i,t in enumerate(heads,1):
        x = c.cell(h,i,t); x.font = hdr_font; x.fill = hdr_fill
        x.alignment = Alignment(wrap_text=True, horizontal="center", vertical="center"); x.border = box
    c.row_dimensions[h].height = 32
    data = [("1ª contagem (completa)",1,f"={P['SKU']}",f"={P['PROD']}"),
            ("2ª contagem cega (completa)",2,f"={P['SKU']}",f"={P['PROD']}"),
            ("3ª contagem (divergências)",3,f"=ROUND({P['SKU']}*{P['DIV']},0)",f"={P['PROD3']}")]
    first = h+1
    for k,(lab,dia,sku,prod) in enumerate(data):
        rr = first+k
        vals = [lab, dia, sku, prod,
                f"=C{rr}/D{rr}",
                f"=ROUNDUP(E{rr}/{ef},0)",
                f"=ROUNDUP(F{rr}/{P['LID']},0)",
                f"={P['COORD']}", f"={P['ANAL']}",
                f"=SUM(F{rr}:I{rr})",
                f"={pago}",
                f"=J{rr}*K{rr}",
                f"=L{rr}*{P['HH']}"]
        for i,v in enumerate(vals,1):
            x = c.cell(rr,i,v); x.font = black; x.border = box
            x.number_format = {3:NUM,4:NUM,5:DEC,6:NUM,7:NUM,8:NUM,9:NUM,10:NUM,11:DEC,12:DEC,13:BRL}.get(i,"General")
    last = first+2
    t = last+1
    c.cell(t,1,"Total / pico").font = bold
    c.cell(t,3,f"=SUM(C{first}:C{last})").number_format = NUM
    c.cell(t,5,f"=SUM(E{first}:E{last})").number_format = DEC
    c.cell(t,6,f"=MAX(F{first}:F{last})").number_format = NUM
    c.cell(t,10,f"=MAX(J{first}:J{last})").number_format = NUM
    c.cell(t,12,f"=SUM(L{first}:L{last})").number_format = DEC
    c.cell(t,13,f"=SUM(M{first}:M{last})").number_format = BRL
    for col in range(1,14):
        x = c.cell(t,col); x.fill = tot_fill; x.border = box
        if x.font != bold: x.font = bold
    c.cell(t+1,12,"Contingência").font = black
    c.cell(t+1,13,f"=M{t}*{P['CONT']}").number_format = BRL
    c.cell(t+2,12,"Custo total").font = bold
    x = c.cell(t+2,13,f"=M{t}+M{t+1}"); x.number_format = BRL; x.font = bold; x.fill = tot_fill; x.border = box
    c.cell(t+3,12,"Custo por SKU").font = black
    c.cell(t+3,13,f"=IFERROR(M{t+2}/{P['SKU']},0)").number_format = BRL
    c.cell(t+4,12,"Custo por peça").font = black
    c.cell(t+4,13,f"=IFERROR(M{t+2}/{P['PECAS']},0)").number_format = BRL
    for rr in range(t+1,t+5): c.cell(rr,13).font = c.cell(rr,13).font.copy(name=F)
    return dict(total=t, final=t+2, first=first, last=last)

A = block(4, "Cenário A – turno de 8h", P["A_PAGO"], P["A_EF"])
B = block(A["final"]+4, "Cenário B – turno de 12h (17h–05h)", P["B_PAGO"], P["B_EF"])
widths = [30,6,12,14,14,12,9,12,11,10,12,13,16]
for i,w in enumerate(widths,1): c.column_dimensions[get_column_letter(i)].width = w

# ---------------- Resumo ----------------
s = wb.create_sheet("Resumo")
s["A1"] = "Inventário de estoque – Resumo"; s["A1"].font = title
h = ["Cenário","Técnicos contadores (pico)","Total de pessoas (pico)","Horas-homem pagas","Custo total (R$)"]
for i,t in enumerate(h,1):
    x = s.cell(3,i,t); x.font = hdr_font; x.fill = hdr_fill; x.border = box
    x.alignment = Alignment(wrap_text=True, horizontal="center", vertical="center")
s.row_dimensions[3].height = 32
for k,(lab,blk) in enumerate([("A – turno de 8h",A),("B – turno de 12h (17h–05h)",B)]):
    rr = 4+k
    t = blk["total"]
    vals = [lab, f"='Cálculo'!F{t}", f"='Cálculo'!J{t}", f"='Cálculo'!L{t}", f"='Cálculo'!M{blk['final']}"]
    fm = ["General",NUM,NUM,DEC,BRL]
    for i,v in enumerate(vals,1):
        x = s.cell(rr,i,v); x.font = Font(name=F, color="008000") if i>1 else black
        x.number_format = fm[i-1]; x.border = box

s["A8"] = "Sensibilidade à produtividade – Cenário A (turno de 8h)"; s["A8"].font = bold
s["A9"] = "Altere a produtividade na coluna A para simular. A 3ª contagem usa a premissa da aba Premissas."
s["A9"].font = Font(name=F, italic=True, color="595959")
h2 = ["Produtividade 1ª/2ª (SKUs/h)","Técnicos contadores dia 1 e 2","Pessoas dia 1 e 2","Pessoas dia 3","Horas-homem pagas","Custo total (R$)"]
for i,t in enumerate(h2,1):
    x = s.cell(10,i,t); x.font = hdr_font; x.fill = hdr_fill; x.border = box
    x.alignment = Alignment(wrap_text=True, horizontal="center", vertical="center")
s.row_dimensions[10].height = 32
for k,prod in enumerate([60,70,80,90,100]):
    rr = 11+k
    c3 = f"ROUNDUP(ROUND({P['SKU']}*{P['DIV']},0)/{P['PROD3']}/{P['A_EF']},0)"
    vals = [prod,
            f"=ROUNDUP({P['SKU']}/A{rr}/{P['A_EF']},0)",
            f"=B{rr}+ROUNDUP(B{rr}/{P['LID']},0)+{P['COORD']}+{P['ANAL']}",
            f"={c3}+ROUNDUP({c3}/{P['LID']},0)+{P['COORD']}+{P['ANAL']}",
            f"=(2*C{rr}+D{rr})*{P['A_PAGO']}",
            f"=E{rr}*{P['HH']}*(1+{P['CONT']})"]
    fm = [NUM,NUM,NUM,NUM,DEC,BRL]
    for i,v in enumerate(vals,1):
        x = s.cell(rr,i,v); x.number_format = fm[i-1]; x.border = box
        x.font = blue if i==1 else black
        if i==1: x.fill = yellow
s["A17"] = "Não incluído: transporte do estoque entre galpões, contagem no galpão de destino, deslocamento/hospedagem, equipamentos e impostos."
s["A17"].font = Font(name=F, italic=True, color="595959")
for i,w in enumerate([30,18,16,14,16,18],1): s.column_dimensions[get_column_letter(i)].width = w

wb.move_sheet("Resumo", offset=-2)
wb.active = 0
wb.save("planilhas/dimensionamento_inventario.xlsx")
print(A,B)
