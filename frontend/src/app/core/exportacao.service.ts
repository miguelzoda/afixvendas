import { cotacoesDoCenario } from '../shared/cotacoes';
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CenarioResultado, EstimativaResponse, ItemComparativo, MODOS, nomeTransporte, tecnicosDaUnidade } from './models';

const num = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const int = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 0 });
const moeda = (v: number) => 'R$ ' + num.format(v);
const data = (iso?: string | null) => (iso ? new Date(iso.length === 10 ? iso + 'T00:00' : iso).toLocaleDateString('pt-BR') : '-');

const AZUL: [number, number, number] = [31, 78, 121];
const CINZA: [number, number, number] = [221, 235, 247];

@Injectable({ providedIn: 'root' })
export class ExportacaoService {
  private http = inject(HttpClient);

  nomeArquivo(e: EstimativaResponse, ext: string) {
    const titulo = (e.cabecalho.titulo || 'estimativa-despesas').replace(/[\\/:*?"<>|]/g, '').trim();
    const d = new Date(e.calculadoEm);
    const dia = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    return `${titulo} - ${dia}.${ext}`;
  }

  /** Excel gerado no servidor (mesmo arquivo que o app Flutter recebe). */
  async excel(e: EstimativaResponse) {
    const blob = e.id
      ? await firstValueFrom(this.http.get(`/api/v1/estimativas/${e.id}/excel`, { responseType: 'blob' }))
      : await firstValueFrom(this.http.post('/api/v1/estimativas/exportar/excel', e, { responseType: 'blob' }));
    this.baixar(blob, this.nomeArquivo(e, 'xlsx'));
  }

  /** PDF A4 paisagem gerado no navegador. */
  async pdf(e: EstimativaResponse) {
    const [{ jsPDF }, { default: autoTable }] = await Promise.all([import('jspdf'), import('jspdf-autotable')]);
    const doc = new jsPDF({ orientation: 'landscape', unit: 'mm', format: 'a4' });
    const largura = doc.internal.pageSize.getWidth();
    const margem = 10;
    let y = 14;

    // ---- Título ----
    doc.setFont('helvetica', 'bold').setFontSize(16).setTextColor(...AZUL);
    doc.text(e.cabecalho.titulo || 'Estimativa de despesas', margem, y);
    doc.setFont('helvetica', 'normal').setFontSize(9).setTextColor(90);
    y += 6;
    doc.text(`${MODOS[e.modo].titulo}  |  calculado em ${new Date(e.calculadoEm).toLocaleString('pt-BR')}`, margem, y);
    y += 4;

    // ---- Prazo e equipe ----
    const p = e.prazo;
    const linhasPrazo: string[][] = [
      ['Produtividade padrão', `${e.cabecalho.produtividadePadrao ?? '-'} itens/dia/técnico`,
        'Execução', p.execucao === 'Paralela' ? 'Unidades em paralelo' : p.execucao === 'Mista' ? 'Mista (técnicos remanejados ao terminar)' : 'Sequencial (mesma equipe)'],
      ['Início', data(p.dataInicio), 'Prazo do cliente', p.prazoDiasUteis != null ? `${p.prazoDiasUteis} dias úteis` : 'não informado'],
      ['Dias úteis necessários', String(p.diasNecessarios), 'Término previsto', data(p.dataTerminoPrevista)],
    ];
    if (e.cabecalho.valorRefeicaoPadrao != null)
      linhasPrazo.push(['Vr. refeição padrão', moeda(e.cabecalho.valorRefeicaoPadrao), '', '']);
    autoTable(doc, {
      startY: y,
      body: linhasPrazo,
      theme: 'plain',
      styles: { fontSize: 8.5, cellPadding: 1.2 },
      columnStyles: { 0: { fontStyle: 'bold', cellWidth: 45 }, 1: { cellWidth: 70 }, 2: { fontStyle: 'bold', cellWidth: 40 } },
      margin: { left: margem, right: margem },
    });
    y = this.fimTabela(doc) + 2;

    const alertas = [
      ...p.alertas.map(a => ({ texto: a.mensagem, cor: a.tipo === 'Atraso' ? [253, 231, 228] : [255, 244, 214] })),
      ...e.avisos.map(a => ({ texto: a, cor: [255, 244, 214] })),
    ];
    if (alertas.length) {
      autoTable(doc, {
        startY: y,
        body: alertas.map(a => [a.texto]),
        theme: 'plain',
        styles: { fontSize: 8, cellPadding: 1.5 },
        didParseCell: d => { d.cell.styles.fillColor = alertas[d.row.index].cor as [number, number, number]; },
        margin: { left: margem, right: margem },
      });
      y = this.fimTabela(doc) + 3;
    }

    // ---- Comparativo ----
    if (e.comparativo) {
      const c = e.comparativo;
      y = this.subtitulo(doc, 'Comparativo', y, margem);
      doc.setFontSize(9).setTextColor(40);
      doc.text(
        `Padrão: ${moeda(c.total.padrao)}     Otimizado: ${moeda(c.total.otimizado)}     ` +
          `Diferença: ${moeda(c.total.diferenca)}${c.total.percentual != null ? ` (${num.format(c.total.percentual)}%)` : ''}`,
        margem, y);
      y += 2;
      const meia = (largura - margem * 2 - 6) / 2;
      const tabelaComp = (titulo: string, itens: ItemComparativo[], esquerda: number) =>
        autoTable(doc, {
          startY: y,
          head: [[titulo, 'Padrão', 'Otimizado', 'Diferença', '%']],
          body: itens.map(i => [i.item, num.format(i.padrao), num.format(i.otimizado), num.format(i.diferenca),
            i.percentual != null ? num.format(i.percentual) + '%' : '-']),
          styles: { fontSize: 7.5, cellPadding: 1.2 },
          headStyles: { fillColor: AZUL },
          columnStyles: { 1: { halign: 'right' }, 2: { halign: 'right' }, 3: { halign: 'right' }, 4: { halign: 'right' } },
          didParseCell: d => {
            if (d.section === 'body' && (d.column.index === 3 || d.column.index === 4)) {
              const dif = itens[d.row.index].diferenca;
              d.cell.styles.textColor = dif > 0 ? [179, 38, 30] : dif < 0 ? [20, 108, 46] : 40;
            }
          },
          tableWidth: meia,
          margin: { left: esquerda, right: margem },
        });
      tabelaComp('Categoria', c.porCategoria, margem);
      const fimEsq = this.fimTabela(doc);
      tabelaComp('Unidade', c.porUnidade, margem + meia + 6);
      y = Math.max(fimEsq, this.fimTabela(doc)) + 5;
    }

    // ---- Cenários ----
    for (const cen of [e.padrao, e.otimizado].filter((x): x is CenarioResultado => !!x)) {
      if (y > 150) { doc.addPage(); y = 14; }
      y = this.subtitulo(doc, `${MODOS[cen.modo].titulo} — despesas ${moeda(cen.totais.total)}` +
        (cen.venda ? `  ·  preço de venda ${moeda(cen.venda.precoVenda)}` : ''), y, margem);
      if (cen.venda) {
        const v = cen.venda;
        const pct = (x: number) => (x * 100).toLocaleString('pt-BR', { maximumFractionDigits: 1 }) + '%';
        autoTable(doc, {
          startY: y,
          head: [['Mão de obra e preço de venda', 'Conta', 'Valor']],
          body: [
            ['Técnico-dias', 'dias de trabalho × técnicos', int.format(v.tecnicoDias)],
            ['Custo da mão de obra', `técnico-dias × ${moeda(v.custoMoDia)}/dia`, moeda(v.custoMaoDeObra)],
            ['PV da mão de obra', `custo × markup ${v.markup.toLocaleString('pt-BR', { maximumFractionDigits: 4 })} (impostos ${pct(v.impostosPct)}, ADM/COM ${pct(v.admComPct)}, lucro ${pct(v.lucroPct)})`, moeda(v.pvMaoDeObra)],
            ['Despesas repassadas', `${moeda(v.despesas)} ÷ (1 − ${pct(v.impostosPct)})`, moeda(v.despesasRepassadas)],
            ['PREÇO DE VENDA', 'PV mão de obra + despesas repassadas', moeda(v.precoVenda)],
            ['Por local / por item', `${int.format(v.locais)} locais · ${int.format(v.itens)} itens`,
              `${moeda(v.porLocal)} / ${v.porItem.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL', minimumFractionDigits: 4 })}`],
          ],
          styles: { fontSize: 8, cellPadding: 1.2 },
          headStyles: { fillColor: [55, 86, 35] },
          columnStyles: { 0: { cellWidth: 50, fontStyle: 'bold' }, 2: { halign: 'right', cellWidth: 50 } },
          didParseCell: (d: any) => { if (d.section === 'body' && d.row.index === 4) { d.cell.styles.fillColor = [232, 243, 227]; d.cell.styles.fontStyle = 'bold'; } },
          tableWidth: 200,
          margin: { left: margem, right: margem },
        });
        y = this.fimTabela(doc) + 4;
      }
      this.tabelaCenario(doc, autoTable, cen, y, margem);
      y = this.fimTabela(doc) + 6;
    }

    // ---- Equipe e distribuição ----
    if (e.distribuicao) {
      const d = e.distribuicao;
      doc.addPage(); y = 14;
      y = this.subtitulo(doc, `Equipe e distribuição — execução ${d.execucao.toLowerCase()}, ${d.tecnicosUsados} técnico(s), ${d.diasPrevistos} dias úteis` +
        (d.prazoDiasUteis ? ` (prazo ${d.prazoDiasUteis})` : ''), y, margem);
      const textos = [...d.recomendacoes, ...(d.alternativa ? [d.alternativa] : []),
        ...d.comparacao.map(c => `${c.nome}: ${c.dias != null ? c.dias + ' dias úteis' : '—'} — ${c.observacao}${c.cumpre ? '' : ' (não cumpre)'}`)];
      doc.setFontSize(8).setTextColor(40);
      for (const t of textos) { doc.text('• ' + t, margem, y + 3, { maxWidth: largura - margem * 2 }); y += 4.2; }
      const mista = d.execucao === 'Mista';
      autoTable(doc, {
        startY: y + 2,
        head: [['#', 'Local', 'Itens', 'Técnico-dias', 'Técnicos', 'Dias no local', ...(mista ? ['Do dia', 'Ao dia', 'Equipe máx.'] : [])]],
        body: d.linhas.map(x => [x.indice + 1, x.descricao, int.format(x.itens), num.format(x.tecnicoDias), x.tecnicosSugeridos, x.diasPrevistos,
          ...(mista ? [x.diaInicio ?? '—', x.diaFim ?? '—', x.equipeMaxima ?? '—'] : [])]),
        styles: { fontSize: 6.8, cellPadding: 0.9 },
        headStyles: { fillColor: AZUL, halign: 'center' },
        columnStyles: { 0: { halign: 'right', cellWidth: 10 }, 1: { cellWidth: 80 }, 2: { halign: 'right' }, 3: { halign: 'right' }, 4: { halign: 'center' },
          5: { halign: 'center' }, 6: { halign: 'center' }, 7: { halign: 'center' }, 8: { halign: 'center' } },
        margin: { left: margem, right: margem, bottom: 12 },
      });
      y = this.fimTabela(doc) + 6;
    }

    // ---- Logística: polos e rota ----
    const lg = e.logistica;
    if (lg && (lg.polos.length || lg.rota)) {
      doc.addPage(); y = 14;
      y = this.subtitulo(doc, `Logística — polos a até ${lg.raioKm} km e rota de visita`, y, margem);
      const textos = [...lg.observacoes,
        ...(lg.pesquisasReaproveitadas ? [`${lg.pesquisasReaproveitadas} pesquisa(s) de preço evitada(s) (cidade vizinha ou satélite de polo).`] : [])];
      doc.setFontSize(8).setTextColor(40);
      for (const t of textos) { doc.text('• ' + t, margem, y + 3, { maxWidth: largura - margem * 2 }); y += 4.2; }
      if (lg.polos.length) {
        autoTable(doc, {
          startY: y + 2,
          head: [['Polo', 'Papel', 'Local', 'Cidade/UF', 'Itens', 'Km até a sede', 'Técnicos', 'Dias']],
          body: lg.polos.flatMap(p => [
            [p.nome, 'Sede', p.sede.descricao, `${p.sede.cidade}/${p.sede.uf}`, int.format(p.sede.itens), '', p.tecnicos, p.diasTrabalho],
            ...p.satelites.map(m => ['', 'Bate-volta', m.descricao, `${m.cidade}/${m.uf}`, int.format(m.itens), int.format(m.km), '', '']),
          ]),
          styles: { fontSize: 6.8, cellPadding: 0.9 },
          headStyles: { fillColor: AZUL, halign: 'center' },
          columnStyles: { 0: { cellWidth: 40 }, 2: { cellWidth: 90 }, 4: { halign: 'right' }, 5: { halign: 'right' }, 6: { halign: 'center' }, 7: { halign: 'center' } },
          margin: { left: margem, right: margem, bottom: 12 },
        });
        y = this.fimTabela(doc) + 6;
      }
      if (lg.rota) {
        const r = lg.rota;
        y = this.subtitulo(doc, `Rota saindo de ${r.origem}: ${int.format(r.totalKm)} km (ida e volta a cada local: ${int.format(r.kmSemRota)} km)` +
          (r.aplicadaNoCusto ? ' — usada no custo' : ' — sugestão de ordem'), y, margem);
        autoTable(doc, {
          startY: y,
          head: [['#', 'Local', 'Cidade/UF', 'Km do trecho']],
          body: [...r.paradas.map(p => [p.ordem, p.descricao, `${p.cidade}/${p.uf}`, int.format(p.kmTrecho)]),
            ['', `Volta a ${r.origem}`, '', int.format(r.kmVolta)], ['', 'Total', '', int.format(r.totalKm)]],
          styles: { fontSize: 6.8, cellPadding: 0.9 },
          headStyles: { fillColor: AZUL, halign: 'center' },
          columnStyles: { 0: { halign: 'right', cellWidth: 10 }, 1: { cellWidth: 120 }, 3: { halign: 'right' } },
          margin: { left: margem, right: margem, bottom: 12 },
        });
        y = this.fimTabela(doc) + 6;
      }
    }

    // ---- Cotações pesquisadas (uma linha por região/item/portal) ----
    if (e.otimizado) {
      const cot = cotacoesDoCenario(e.otimizado);
      const obs = [...new Set(e.otimizado.unidades.flatMap(u => u.observacoes.filter(o => !o.startsWith('Transporte:') && !o.startsWith('Sem hospedagem: a '))))];
      if (cot.length || obs.length) {
        doc.addPage(); y = 14;
        y = this.subtitulo(doc, `Cotações pesquisadas em portais confiáveis (${cot.length})`, y, margem);
        autoTable(doc, {
          startY: y,
          head: [['Região', 'Item', 'Portal / detalhe', 'Valor', 'Unid.', 'Link']],
          body: cot.map(c => [c.regiao, c.item, c.origem, c.valor != null ? moeda(c.valor) : '—', c.unidades, c.url ?? '']),
          styles: { fontSize: 7, cellPadding: 1, overflow: 'linebreak' },
          headStyles: { fillColor: AZUL },
          columnStyles: { 0: { cellWidth: 26 }, 1: { cellWidth: 26 }, 2: { cellWidth: 95 }, 3: { halign: 'right', cellWidth: 22 }, 4: { halign: 'center', cellWidth: 12 },
            5: { textColor: [31, 78, 121], fontSize: 6 } },
          margin: { left: margem, right: margem, bottom: 12 },
          didDrawCell: (dd: any) => {
            const url = cot[dd.row.index]?.url;
            if (dd.section === 'body' && dd.column.index === 5 && url) doc.link(dd.cell.x, dd.cell.y, dd.cell.width, dd.cell.height, { url });
          },
        });
        y = this.fimTabela(doc) + 6;
        if (obs.length) {
          if (y > 170) { doc.addPage(); y = 14; }
          y = this.subtitulo(doc, 'Observações do cálculo otimizado', y, margem);
          autoTable(doc, {
            startY: y, body: obs.map(o => [o]), styles: { fontSize: 7.5, cellPadding: 1 },
            margin: { left: margem, right: margem, bottom: 12 },
          });
          y = this.fimTabela(doc) + 6;
        }
      }
    }

    // ---- Memória de cálculo ----
    this.memoria(doc, autoTable, e, margem);

    // ---- Rodapé ----
    const paginas = doc.getNumberOfPages();
    for (let i = 1; i <= paginas; i++) {
      doc.setPage(i);
      doc.setFontSize(7.5).setTextColor(120);
      const alt = doc.internal.pageSize.getHeight() - 5;
      doc.text('Cálculo de Despesas · AFIXCODE  |  valores em R$', margem, alt);
      doc.text(`Página ${i} de ${paginas}`, largura - margem, alt, { align: 'right' });
    }

    doc.save(this.nomeArquivo(e, 'pdf'));
  }

  private tabelaCenario(doc: any, autoTable: any, c: CenarioResultado, y: number, margem: number) {
    const venda = !!c.venda;
    const head = [['Unidade', 'Transporte', 'Itens', 'Locais', 'Técn.', 'Prod.', 'Dias trab.', 'FDS', 'Dias desp.', 'Quartos',
      'Hospedagem', 'Alimentação', 'Carros', 'Locação', 'Locom. diária', 'Locom. único', 'Passagem aérea',
      'Desloc. terrestre', 'Desloc. locais', 'Outros', 'Subtotal', 'Impostos', 'Total', ...(venda ? ['Preço de venda'] : [])]];
    const body = c.unidades.map(u => {
      const r = u.resultado;
      const polo = u.polo ? `\n${u.atendidaPeloPolo ? 'bate-volta' : 'sede'} · ${u.polo}` : '';
      return [`${u.entrada.descricao}\n${u.entrada.cidade ? u.entrada.cidade + '/' : ''}${u.entrada.uf} · ${u.codigoRegional}${polo}`,
        nomeTransporte(r.transporte) + (r.distanciaKm ? `\n${int.format(r.distanciaKm)} km` : ''),
        int.format(u.entrada.qtdeItens), r.qtdeLocais ?? 1, tecnicosDaUnidade(u), u.produtividadeUsada, r.diasTrabalho, r.finaisDeSemana,
        r.diasDespesa, r.quartos, num.format(r.hospedagem), num.format(r.alimentacao), r.carros, num.format(r.locacaoCarro),
        num.format(r.locomocaoDiaria), num.format(r.locomocaoUnico), num.format(r.passagemAerea),
        num.format(r.deslocamentoTerrestre), num.format((r.deslocamentoLocais ?? 0) + (r.deslocamentoPolo ?? 0)), num.format(r.outros), num.format(r.subtotal),
        num.format(r.impostos), num.format(r.total), ...(venda ? [num.format(u.venda?.precoVenda ?? 0)] : [])];
    });
    const t = c.totais;
    const soma = (f: (u: CenarioResultado['unidades'][number]) => number) => c.unidades.reduce((s, u) => s + f(u), 0);
    const foot = [[`Total (${c.unidades.length})`, '', int.format(soma(u => u.entrada.qtdeItens)), int.format(soma(u => u.resultado.qtdeLocais ?? 1)),
      soma(u => tecnicosDaUnidade(u)), '',
      t.diasTrabalho, t.finaisDeSemana, t.diasDespesa, t.quartos, num.format(t.hospedagem), num.format(t.alimentacao), t.carros,
      num.format(t.locacaoCarro), num.format(t.locomocaoDiaria), num.format(t.locomocaoUnico), num.format(t.passagemAerea),
      num.format(t.deslocamentoTerrestre), num.format(soma(u => (u.resultado.deslocamentoLocais ?? 0) + (u.resultado.deslocamentoPolo ?? 0))), num.format(t.outros),
      num.format(t.subtotal), num.format(t.impostos), num.format(t.total), ...(venda ? [num.format(c.venda!.precoVenda)] : [])]];

    const estilos: Record<number, any> = {};
    const centro = [3, 4, 5, 6, 7, 8, 9, 12];
    const ultima = venda ? 23 : 22;
    for (let i = 2; i <= ultima; i++) estilos[i] = { halign: centro.includes(i) ? 'center' : 'right' };
    estilos[0] = { cellWidth: 30 };
    estilos[1] = { cellWidth: 17 };
    estilos[22] = { halign: 'right', fontStyle: 'bold' };
    if (venda) estilos[23] = { halign: 'right', fontStyle: 'bold', textColor: [30, 70, 32] };

    autoTable(doc, {
      startY: y,
      head, body, foot,
      showFoot: 'lastPage',
      styles: { fontSize: 5.8, cellPadding: { top: 1.1, bottom: 1.1, left: 0.6, right: 0.6 }, overflow: 'linebreak', valign: 'middle' },
      headStyles: { fillColor: AZUL, halign: 'center', valign: 'middle' },
      footStyles: { fillColor: CINZA, textColor: 20, fontStyle: 'bold', halign: 'right' },
      alternateRowStyles: { fillColor: [247, 249, 252] },
      columnStyles: estilos,
      margin: { left: margem, right: margem, bottom: 12 },
      rowPageBreak: 'avoid',
    });
  }

  /** Memória de cálculo: passo a passo de cada unidade, com os números usados. */
  private memoria(doc: any, autoTable: any, e: EstimativaResponse, margem: number) {
    doc.addPage();
    let y = this.subtitulo(doc, 'Memória de cálculo', 10, margem);
    doc.setFontSize(8).setTextColor(90);
    doc.text('ARRED.CIMA = arredonda para cima · ARRED.BAIXO = arredonda para baixo · valores unitários: planilha de parâmetros, ' +
      'cabeçalho ou pesquisa online (ver fontes).', margem, y);
    y += 3;
    const largura = doc.internal.pageSize.getWidth();
    const meia = (largura - margem * 2 - 6) / 2;
    const blocos = [e.padrao, e.otimizado]
      .filter((x): x is CenarioResultado => !!x)
      .flatMap(c => c.unidades.map(u => ({ c, u })));
    let topoLinha = y;
    let fimLinha = y;

    // Duas unidades lado a lado; cada bloco tem ~19 linhas (~85 mm), então nova página quando não cabe.
    blocos.forEach(({ c, u }, idx) => {
        const coluna = idx % 2;
        if (coluna === 0 && idx > 0) {
          topoLinha = fimLinha + 4;
          if (topoLinha > 105) { doc.addPage(); topoLinha = 14; }
          fimLinha = topoLinha;
        }
        const esquerda = margem + coluna * (meia + 6);
        autoTable(doc, {
          startY: topoLinha,
          head: [[{ content: `${MODOS[c.modo].titulo} — ${u.entrada.descricao} (${u.entrada.cidade ? u.entrada.cidade + '/' : ''}${u.entrada.uf}, ${u.codigoRegional})`, colSpan: 3 }]],
          body: [
            ['Transporte', { content: u.transporteDescricao, colSpan: 2 }],
            ...u.memoria.map(m => [m.item, m.calculo, m.resultado]),
          ],
          styles: { fontSize: 6.8, cellPadding: 0.9, overflow: 'linebreak' },
          headStyles: { fillColor: AZUL, fontSize: 7.2 },
          columnStyles: { 0: { fontStyle: 'bold', cellWidth: 27 }, 2: { halign: 'right', cellWidth: 22 } },
          didParseCell: (d: any) => {
            if (d.section === 'body' && d.row.raw?.[0] === 'Total') { d.cell.styles.fontStyle = 'bold'; d.cell.styles.fillColor = CINZA; }
          },
          tableWidth: meia,
          margin: { left: esquerda, right: margem, bottom: 12 },
          rowPageBreak: 'avoid',
        });
        fimLinha = Math.max(fimLinha, this.fimTabela(doc));
    });
  }

  private subtitulo(doc: any, texto: string, y: number, margem: number) {
    doc.setFont('helvetica', 'bold').setFontSize(11).setTextColor(...AZUL);
    doc.text(texto, margem, y + 4);
    doc.setFont('helvetica', 'normal');
    return y + 8;
  }

  private fimTabela(doc: any): number {
    return doc.lastAutoTable?.finalY ?? 20;
  }

  private baixar(blob: Blob, nome: string) {
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = nome;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
