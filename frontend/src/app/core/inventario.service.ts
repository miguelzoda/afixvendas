import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom, map } from 'rxjs';
import {
  EmpresaCnpj, InventarioEstoqueRequest, InventarioEstoqueResponse, InventarioResumo, TIPOS_LOCAL,
} from './inventario.models';

const API = '/api/v1/inventario';
const num = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const int = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 0 });
const moeda = (v: number) => 'R$ ' + num.format(v);
const pct = (v: number) => (v * 100).toLocaleString('pt-BR', { maximumFractionDigits: 1 }) + '%';
const AZUL: [number, number, number] = [31, 78, 121];
const CLARO: [number, number, number] = [221, 235, 247];

@Injectable({ providedIn: 'root' })
export class InventarioService {
  private http = inject(HttpClient);

  calcular(req: InventarioEstoqueRequest) {
    return this.http.post<InventarioEstoqueResponse>(`${API}/estoque/calcular`, req);
  }
  salvar(req: InventarioEstoqueRequest, id?: string | null) {
    return this.http
      .post<InventarioEstoqueResponse>(`${API}/estoque`, req, { observe: 'response', params: id ? { id } : {} })
      .pipe(map(r => ({ resultado: r.body!, id: r.headers.get('X-Inventario-Id') })));
  }
  listar() {
    return this.http.get<InventarioResumo[]>(`${API}/estoque`);
  }
  abrir(id: string) {
    return this.http.get<InventarioEstoqueRequest>(`${API}/estoque/${id}`);
  }
  excluir(id: string) {
    return this.http.delete<void>(`${API}/estoque/${id}`);
  }
  cnpj(numero: string) {
    return this.http.get<EmpresaCnpj>(`${API}/cnpj/${numero.replace(/\D/g, '')}`);
  }

  nomeArquivo(r: InventarioEstoqueResponse, ext: string) {
    const e = r.entrada;
    const base = (e.titulo || (e.cliente.nome ? `Inventário ${e.cliente.nome}` : 'Inventário de estoque')).replace(/[\\/:*?"<>|]/g, '').trim();
    const d = new Date(r.calculadoEm);
    return `${base} - ${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}.${ext}`;
  }

  async excel(r: InventarioEstoqueResponse) {
    const blob = await firstValueFrom(this.http.post(`${API}/estoque/exportar/excel`, r, { responseType: 'blob' }));
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = this.nomeArquivo(r, 'xlsx');
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  /** Relatório A4 paisagem: cliente, premissas, equipe, cronograma, valor ao cliente e memória de cálculo. */
  async pdf(r: InventarioEstoqueResponse) {
    const [{ jsPDF }, { default: autoTable }] = await Promise.all([import('jspdf'), import('jspdf-autotable')]);
    const doc: any = new jsPDF({ orientation: 'landscape', unit: 'mm', format: 'a4' });
    const W = doc.internal.pageSize.getWidth();
    const mg = 10;
    const meia = (W - mg * 2 - 6) / 2;
    const e = r.entrada;
    const p = e.premissas;
    const fim = () => doc.lastAutoTable?.finalY ?? 20;
    const titulo = (t: string, y: number) => {
      doc.setFont('helvetica', 'bold').setFontSize(11).setTextColor(...AZUL);
      doc.text(t, mg, y + 4);
      doc.setFont('helvetica', 'normal');
      return y + 7;
    };
    const tabelaChave = (linhas: (string | number)[][], y: number, esquerda: number, largura: number, cab?: string) =>
      autoTable(doc, {
        startY: y,
        head: cab ? [[{ content: cab, colSpan: 2 }]] : undefined,
        body: linhas,
        theme: 'grid',
        styles: { fontSize: 8, cellPadding: 1.3, lineColor: [225, 230, 236] },
        headStyles: { fillColor: AZUL },
        columnStyles: { 0: { fontStyle: 'bold', cellWidth: largura * 0.42 } },
        tableWidth: largura,
        margin: { left: esquerda, right: mg, bottom: 12 },
      });

    // ---- Cabeçalho ----
    doc.setFont('helvetica', 'bold').setFontSize(16).setTextColor(...AZUL);
    doc.text(e.titulo || 'Inventário de estoque — dimensionamento e proposta', mg, 14);
    doc.setFont('helvetica', 'normal').setFontSize(9).setTextColor(90);
    doc.text(`Calculado em ${new Date(r.calculadoEm).toLocaleString('pt-BR')}`, mg, 20);
    let y = 24;
    if (r.pendenteAnaliseGlauco) {
      autoTable(doc, {
        startY: y, body: [['ATENÇÃO: local de risco — valor pendente de análise do Glauco. Não enviar ao cliente antes da aprovação.']],
        theme: 'plain', styles: { fontSize: 9, fontStyle: 'bold', textColor: [140, 20, 20], fillColor: [253, 231, 228], cellPadding: 2 },
        margin: { left: mg, right: mg },
      });
      y = fim() + 3;
    }

    // ---- Cliente | Estoque ----
    const c = e.cliente;
    tabelaChave([
      ['Cliente', c.nome || '-'], ['CNPJ', c.cnpj || '-'], ['Contato', c.contatoNome || '-'],
      ['E-mail', c.contatoEmail || '-'], ['Telefone', c.contatoTelefone || '-'],
    ], y, mg, meia, 'Cliente');
    const fimEsq = fim();
    tabelaChave([
      ['SKUs / itens', `${int.format(e.skus)} SKUs · ${int.format(e.itens)} itens (${num.format(r.pecasPorSku)} por SKU)`],
      ['Locais × galpões', `${e.locais} local(is) × ${e.galpoesPorLocal} galpão(ões)`],
      ['Tipo de item', `Pequeno ${e.pctPequeno}% · Grande ${e.pctGrande}% · Pesagem ${e.pctPesagem}%`],
      ['Tipo de local', TIPOS_LOCAL.find(t => t.valor === e.tipoLocal)?.nome ?? e.tipoLocal],
      ['Produtividade', `${num.format(e.produtividadeSku)} SKUs/h informada · ${num.format(r.produtividadeEfetiva)} efetiva (mix)`],
    ], y, mg + meia + 6, meia, 'Estoque e premissas');
    y = Math.max(fimEsq, fim()) + 5;

    // ---- Indicadores ----
    autoTable(doc, {
      startY: y,
      head: [['Dias', 'Inventariantes', 'Pessoas (total)', 'HH produtivas', 'HH pagas', 'Ocupação', 'Custo total', 'Valor ao cliente']],
      body: [[r.dias, r.inventariantes, r.totalPessoas, num.format(r.horasHomemProdutivas), num.format(r.horasHomemPagas),
        pct(r.ocupacaoEquipe), moeda(r.custoTotal), moeda(r.precoCliente)]],
      styles: { fontSize: 10, halign: 'center', cellPadding: 2.5 },
      headStyles: { fillColor: AZUL, fontSize: 8 },
      bodyStyles: { fontStyle: 'bold' },
      columnStyles: { 7: { textColor: AZUL, fontSize: 12 } },
      margin: { left: mg, right: mg },
    });
    y = fim() + 5;

    // ---- Equipe | Valor ao cliente ----
    autoTable(doc, {
      startY: y,
      head: [['Função', 'Qtde', 'Custo unitário', 'Custo total']],
      body: [
        ...r.equipe.map(f => [f.funcao, f.quantidade, `${moeda(f.custoUnitario)}${f.baseUnitario}`, moeda(f.custoTotal)]),
        [{ content: `Total: ${r.totalPessoas} pessoas × ${r.dias} dia(s)`, colSpan: 3, styles: { fontStyle: 'bold' } }, { content: moeda(r.custoMaoDeObra), styles: { fontStyle: 'bold' } }],
      ],
      styles: { fontSize: 8, cellPadding: 1.3 },
      headStyles: { fillColor: AZUL },
      columnStyles: { 1: { halign: 'center' }, 2: { halign: 'right' }, 3: { halign: 'right' } },
      tableWidth: meia,
      margin: { left: mg, right: mg, bottom: 12 },
    });
    const fimEquipe = fim();
    autoTable(doc, {
      startY: y,
      head: [['Composição do valor', '']],
      body: [
        ['Custo de mão de obra', moeda(r.custoMaoDeObra)],
        [`Acréscimo do local (${pct(r.pctAcrescimoLocal)})`, moeda(r.acrescimoLocal)],
        [`Contingência (${pct(p.contingencia)})`, moeda(r.contingenciaValor)],
        ['Custo total', moeda(r.custoTotal)],
        [`Impostos (${pct(p.impostos)} do preço)`, moeda(r.impostosValor)],
        [`Margem (${pct(p.margem)} do preço)`, moeda(r.margemValor)],
        ['VALOR A REPASSAR AO CLIENTE', moeda(r.precoCliente)],
        ['Por SKU / por item / por dia', `${moeda(r.precoPorSku)} / ${r.precoPorItem ? moeda(r.precoPorItem) : '-'} / ${moeda(r.precoPorDia)}`],
      ],
      styles: { fontSize: 8, cellPadding: 1.3 },
      headStyles: { fillColor: AZUL },
      columnStyles: { 1: { halign: 'right' } },
      didParseCell: (d: any) => {
        if (d.section === 'body' && (d.row.index === 3 || d.row.index === 6)) {
          d.cell.styles.fontStyle = 'bold';
          d.cell.styles.fillColor = CLARO;
          if (d.row.index === 6) d.cell.styles.fontSize = 9.5;
        }
      },
      tableWidth: meia,
      margin: { left: mg + meia + 6, right: mg, bottom: 12 },
    });
    y = Math.max(fimEquipe, fim()) + 5;

    // ---- Avisos ----
    if (r.avisos.length) {
      autoTable(doc, {
        startY: y, body: r.avisos.map(a => [a]), theme: 'plain',
        styles: { fontSize: 8, cellPadding: 1.5, fillColor: [255, 244, 214] }, margin: { left: mg, right: mg },
      });
      y = fim() + 5;
    }

    // ---- Cronograma ----
    if (y > 160) { doc.addPage(); y = 12; }
    y = titulo('Cronograma', y);
    autoTable(doc, {
      startY: y,
      head: [['Dia', 'Atividades', 'HH produtivas', 'Capacidade (HH)', 'Ocupação']],
      body: r.cronograma.map(d => [d.dia, d.etapas.join('\n') || 'Folga / conferência final', num.format(d.horasHomem),
        num.format(d.capacidade), d.capacidade ? pct(d.horasHomem / d.capacidade) : '-']),
      styles: { fontSize: 8, cellPadding: 1.3 },
      headStyles: { fillColor: AZUL },
      columnStyles: { 0: { halign: 'center', cellWidth: 12 }, 2: { halign: 'right', cellWidth: 28 }, 3: { halign: 'right', cellWidth: 30 }, 4: { halign: 'right', cellWidth: 22 } },
      margin: { left: mg, right: mg, bottom: 12 },
      rowPageBreak: 'avoid',
    });

    // ---- Memória de cálculo ----
    doc.addPage();
    y = titulo('Memória de cálculo', 10);
    doc.setFontSize(8).setTextColor(90);
    doc.text(`ARRED.CIMA = arredonda para cima · turno de ${num.format(p.horasPagas)} h pagas / ${num.format(p.horasEfetivas)} h efetivas · ` +
      `${p.contagens} contagem(ns), ${pct(p.pctDivergencia)} de divergência na 3ª`, mg, y);
    autoTable(doc, {
      startY: y + 3,
      head: [['Item', 'Cálculo', 'Resultado']],
      body: r.memoria.map(m => [m.item, m.calculo, m.resultado]),
      styles: { fontSize: 7.5, cellPadding: 1.1, overflow: 'linebreak' },
      headStyles: { fillColor: AZUL },
      columnStyles: { 0: { fontStyle: 'bold', cellWidth: 48 }, 2: { halign: 'right', cellWidth: 34 } },
      didParseCell: (d: any) => {
        if (d.section === 'body' && ['Custo total', 'Valor ao cliente'].includes(d.row.raw?.[0])) {
          d.cell.styles.fontStyle = 'bold';
          d.cell.styles.fillColor = CLARO;
        }
      },
      margin: { left: mg, right: mg, bottom: 12 },
      rowPageBreak: 'avoid',
    });

    // ---- Rodapé ----
    const n = doc.getNumberOfPages();
    for (let i = 1; i <= n; i++) {
      doc.setPage(i);
      doc.setFontSize(7.5).setTextColor(120);
      const h = doc.internal.pageSize.getHeight() - 5;
      doc.text('Inventário de estoque · AFIXCODE', mg, h);
      doc.text(`Página ${i} de ${n}`, W - mg, h, { align: 'right' });
    }
    doc.save(this.nomeArquivo(r, 'pdf'));
  }
}
