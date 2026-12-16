import { Injectable } from '@angular/core';
import jsPDF from 'jspdf';
import autoTable from 'jspdf-autotable';
import {
  CronogramaViagem,
  construirCronogramaViagem,
  proximaSegundaIso,
  rotuloModalViagem,
} from '../pages/servicos/cronograma-viagem';
import { CalculoViagemV2Request, CalculoViagemV2Response } from './viagem-v2.models';

interface DocComTabela extends jsPDF {
  lastAutoTable?: { finalY: number };
}

interface BarraCategoriaPdf {
  label: string;
  valor: number;
  cor: [number, number, number];
}

@Injectable({ providedIn: 'root' })
export class RelatorioViagemPdfService {
  gerar(
    req: CalculoViagemV2Request,
    resp: CalculoViagemV2Response,
    cronograma?: CronogramaViagem | null,
  ): void {
    const doc = new jsPDF({ orientation: 'landscape', unit: 'mm', format: 'a4' }) as DocComTabela;
    const brl = (v: number): string =>
      v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

    const crono =
      cronograma ??
      construirCronogramaViagem(resp.unidades, proximaSegundaIso(), 'Sequencial');

    const pageW = 297;
    const marginX = 14;
    const contentW = pageW - marginX * 2; // 269 mm

    // 1. Cabeçalho Executivo Dark Navy + faixa Cyan
    doc.setFillColor(0, 36, 73);
    doc.rect(0, 0, pageW, 25, 'F');
    doc.setFillColor(23, 211, 255);
    doc.rect(0, 25, pageW, 1.8, 'F');

    doc.setTextColor(23, 211, 255);
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(8.5);
    doc.text('AFIXCODE  ·  PATRIMÔNIO & TECNOLOGIA', marginX, 9);

    doc.setTextColor(255, 255, 255);
    doc.setFontSize(16);
    doc.text('Relatório de Estimativa de Viagem', marginX, 18);

    // Pill direita + data de emissão
    const hojeStr = new Date().toLocaleDateString('pt-BR');
    doc.setFillColor(11, 58, 102);
    doc.roundedRect(pageW - marginX - 48, 6.2, 48, 6.5, 2, 2, 'F');
    doc.setTextColor(124, 232, 255);
    doc.setFontSize(7.5);
    doc.text('PROPOSTA DE LOGÍSTICA', pageW - marginX - 24, 10.6, { align: 'center' });

    doc.setFont('helvetica', 'normal');
    doc.setTextColor(214, 224, 235);
    doc.setFontSize(8.5);
    doc.text(`Emitido em ${hojeStr}`, pageW - marginX, 18.5, { align: 'right' });

    // 2. Faixa de Metadados do Projeto
    const cliente = req.clienteNome?.trim() || req.titulo?.trim() || 'Cliente';
    const projeto = req.titulo?.trim() && req.titulo.trim() !== cliente ? req.titulo.trim() : '';
    const cnpj = req.clienteCnpj?.trim() ? `CNPJ ${req.clienteCnpj.trim()}` : 'CNPJ não informado';
    const regime =
      req.regimeFiscal === 'Reembolso'
        ? 'Reembolso Direto via Nota de Débito (0% imposto/margem)'
        : `Despesas Inclusas na NF (Gross-up ${(resp.resumo.aliquotaImposto * 100).toFixed(2)}%)`;

    doc.setFillColor(248, 250, 252);
    doc.setDrawColor(214, 220, 229);
    doc.roundedRect(marginX, 31, contentW, 13, 2.5, 2.5, 'FD');

    doc.setFont('helvetica', 'bold');
    doc.setTextColor(19, 27, 46);
    doc.setFontSize(9.5);
    const linhaMeta1 = projeto ? `${cliente}  ·  ${projeto}` : cliente;
    doc.text(linhaMeta1, marginX + 4, 36.2);

    doc.setFont('helvetica', 'normal');
    doc.setTextColor(76, 87, 112);
    doc.setFontSize(8.2);
    doc.text(`${cnpj}   |   Regime: ${regime}`, marginX + 4, 41.2);
    doc.text('Base: São Paulo/SP (Raio 120 km)', pageW - marginX - 4, 38.8, { align: 'right' });

    // 3. Quatro KPI Cards Executivos
    const kpiY = 48;
    const kpiGap = 4;
    const kpiW = (contentW - kpiGap * 3) / 4;
    const kpiH = 18;

    // Card 1: Total Geral (Dark Navy)
    doc.setFillColor(0, 36, 73);
    doc.roundedRect(marginX, kpiY, kpiW, kpiH, 2.5, 2.5, 'F');
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(7);
    doc.setTextColor(190, 212, 232);
    doc.text('TOTAL ESTIMADO DE VIAGEM', marginX + 4, kpiY + 5.8);
    doc.setFontSize(13);
    doc.setTextColor(23, 211, 255);
    doc.text(brl(resp.resumo.totalGeral), marginX + 4, kpiY + 13.5);

    // Card 2: Unidades & Equipe
    const x2 = marginX + kpiW + kpiGap;
    const pico = crono?.picoTecnicos ?? resp.unidades.reduce((m, u) => Math.max(m, u.tecnicos), 0);
    this.desenharKpiBranco(
      doc,
      x2,
      kpiY,
      kpiW,
      kpiH,
      'UNIDADES & EQUIPE',
      `${resp.unidades.length} unidade(s) · Pico ${pico} téc.`,
      `${resp.unidades.reduce((s, u) => s + u.qtdeItens, 0).toLocaleString('pt-BR')} itens previstos`,
    );

    // Card 3: Cronograma Previsto
    const x3 = x2 + kpiW + kpiGap;
    const periodoTexto = crono
      ? `${crono.inicioFormatado.slice(0, 5)} a ${crono.fimFormatado.slice(0, 5)}`
      : '—';
    const subCrono = crono
      ? `${crono.diasUteisPrazo}d úteis (${crono.totalDiasUteis}d-eq.) · ${crono.totalPernoites} diárias (${crono.modo})`
      : 'Sem unidades';
    this.desenharKpiBranco(doc, x3, kpiY, kpiW, kpiH, 'CRONOGRAMA PREVISTO', periodoTexto, subCrono);

    // Card 4: Regime & Impostos
    const x4 = x3 + kpiW + kpiGap;
    const valorImp =
      resp.resumo.impostos > 0 ? brl(resp.resumo.impostos) : 'Isento (Nota de Débito)';
    const subImp =
      resp.resumo.impostos > 0
        ? `Alíquota ${(resp.resumo.aliquotaImposto * 100).toFixed(2)}% inclusa na NF`
        : 'Reembolso direto ao cliente';
    this.desenharKpiBranco(doc, x4, kpiY, kpiW, kpiH, 'REGIME & IMPOSTOS', valorImp, subImp);

    // 4. Linha 1 Lado a Lado: Resumo por Categoria + Distribuição Visual de Custos
    const sec1Y = 72;
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(10);
    doc.setTextColor(0, 36, 73);
    doc.text('Resumo por Categoria', marginX, sec1Y);
    doc.text('Distribuição Visual de Custos', marginX + 136, sec1Y);

    const totalBase = Math.max(resp.resumo.totalGeral, 1);
    const pct = (v: number): string => `${((v / totalBase) * 100).toFixed(1)}%`;

    const linhasCat: string[][] = [
      ['Hospedagem', pct(resp.resumo.hospedagem), brl(resp.resumo.hospedagem)],
      ['Alimentação', pct(resp.resumo.alimentacao), brl(resp.resumo.alimentacao)],
      ['Passagens Aéreas', pct(resp.resumo.aereo), brl(resp.resumo.aereo)],
      ['Veículos e Desloc. Rodoviário', pct(resp.resumo.veiculoEDeslocamento), brl(resp.resumo.veiculoEDeslocamento)],
      ['Locomoção Local', pct(resp.resumo.locomocao), brl(resp.resumo.locomocao)],
      ['Contingência / Outros (10%)', pct(resp.resumo.outros), brl(resp.resumo.outros)],
      ['Subtotal Despesas', pct(resp.resumo.subtotal), brl(resp.resumo.subtotal)],
    ];
    if (resp.resumo.impostos > 0) {
      linhasCat.push([
        `Impostos (${(resp.resumo.aliquotaImposto * 100).toFixed(2)}%)`,
        pct(resp.resumo.impostos),
        brl(resp.resumo.impostos),
      ]);
    }

    autoTable(doc, {
      startY: sec1Y + 2.5,
      head: [['Categoria', '%', 'Valor Estimado']],
      body: linhasCat,
      foot: [['TOTAL ESTIMADO DE VIAGEM', '100%', brl(resp.resumo.totalGeral)]],
      theme: 'striped',
      headStyles: { fillColor: [0, 36, 73], textColor: 255, fontSize: 8, cellPadding: 2.2 },
      bodyStyles: { fontSize: 8, textColor: [19, 27, 46], cellPadding: 2 },
      footStyles: { fillColor: [0, 36, 73], textColor: [23, 211, 255], fontStyle: 'bold', fontSize: 8.2, cellPadding: 2.2 },
      alternateRowStyles: { fillColor: [248, 250, 252] },
      columnStyles: {
        1: { halign: 'right', cellWidth: 16 },
        2: { halign: 'right', cellWidth: 34 },
      },
      tableWidth: 130,
      margin: { left: marginX },
    });

    const catEndY = doc.lastAutoTable?.finalY ?? sec1Y + 56;

    // Painel gráfico de barras horizontais à direita (x = 150, width = 133)
    const chartX = marginX + 136;
    const chartW = contentW - 136;
    const chartH = Math.max(54, catEndY - (sec1Y + 2.5));
    doc.setFillColor(255, 255, 255);
    doc.setDrawColor(214, 220, 229);
    doc.roundedRect(chartX, sec1Y + 2.5, chartW, chartH, 2.5, 2.5, 'FD');

    const barras: BarraCategoriaPdf[] = [
      { label: 'Hospedagem', valor: resp.resumo.hospedagem, cor: [0, 36, 73] },
      { label: 'Alimentação', valor: resp.resumo.alimentacao, cor: [14, 174, 212] },
      { label: 'Passagens Aéreas', valor: resp.resumo.aereo, cor: [37, 99, 235] },
      { label: 'Veículos / Km', valor: resp.resumo.veiculoEDeslocamento, cor: [13, 148, 136] },
      { label: 'Locomoção & Outros', valor: resp.resumo.locomocao + resp.resumo.outros, cor: [100, 116, 139] },
    ];
    if (resp.resumo.impostos > 0) {
      barras.push({ label: 'Impostos', valor: resp.resumo.impostos, cor: [217, 119, 6] });
    }

    const maxBarra = Math.max(...barras.map(b => b.valor), 1);
    const trackX = chartX + 4;
    const trackW = chartW - 8;
    let barY = sec1Y + 8.5;
    const stepY = (chartH - 10) / barras.length;

    for (const b of barras) {
      doc.setFont('helvetica', 'bold');
      doc.setFontSize(7.5);
      doc.setTextColor(19, 27, 46);
      doc.text(b.label, trackX, barY);

      doc.setFont('helvetica', 'normal');
      doc.setTextColor(76, 87, 112);
      doc.text(`${brl(b.valor)} (${pct(b.valor)})`, chartX + chartW - 4, barY, { align: 'right' });

      doc.setFillColor(233, 237, 242);
      doc.roundedRect(trackX, barY + 1.5, trackW, 2.8, 1.2, 1.2, 'F');

      const wFill = b.valor > 0 ? Math.max(3, (b.valor / maxBarra) * trackW) : 0;
      if (wFill > 0) {
        doc.setFillColor(b.cor[0], b.cor[1], b.cor[2]);
        doc.roundedRect(trackX, barY + 1.5, wFill, 2.8, 1.2, 1.2, 'F');
      }
      barY += stepY;
    }

    // 5. Seção 2: Cronograma Estimado de Campo com Linha do Tempo visual
    let cursorY = Math.max(catEndY, sec1Y + 2.5 + chartH) + 8;
    if (crono && crono.itens.length > 0) {
      if (cursorY > 170) {
        doc.addPage();
        cursorY = 18;
      }
      doc.setFont('helvetica', 'bold');
      doc.setFontSize(10);
      doc.setTextColor(0, 36, 73);
      doc.text(
        `Cronograma Estimado de Campo (${crono.modo} · ${crono.inicioFormatado} a ${crono.fimFormatado})`,
        marginX,
        cursorY,
      );

      autoTable(doc, {
        startY: cursorY + 2.5,
        head: [[
          'Unidade / Cidade',
          'Período',
          'Dias Úteis',
          'Pernoites',
          'Equipe',
          'Modal',
          'FDS',
          'Linha do Tempo',
        ]],
        body: crono.itens.map(item => [
          item.ehSatelite ? `↳ ${item.nome} (${item.cidadeUf})` : `${item.nome} (${item.cidadeUf})`,
          `${item.inicioCurto} – ${item.fimCurto}`,
          `${item.diasUteis}d`,
          `${item.noitesHospedagem}`,
          `${item.tecnicos} téc.`,
          item.modalLabel,
          item.fdsResumo ?? '—',
          '',
        ]),
        theme: 'striped',
        headStyles: { fillColor: [0, 36, 73], textColor: 255, fontSize: 7.8, cellPadding: 2 },
        bodyStyles: { fontSize: 7.8, textColor: [19, 27, 46], cellPadding: 2, minCellHeight: 6.8 },
        alternateRowStyles: { fillColor: [248, 250, 252] },
        columnStyles: {
          1: { cellWidth: 25 },
          2: { halign: 'center', cellWidth: 16 },
          3: { halign: 'center', cellWidth: 16 },
          4: { halign: 'center', cellWidth: 16 },
          5: { cellWidth: 26 },
          6: { cellWidth: 28 },
          7: { cellWidth: 52 },
        },
        margin: { left: marginX, right: marginX },
        didDrawCell: data => {
          if (data.section === 'body' && data.column.index === 7) {
            const item = crono.itens[data.row.index];
            if (!item) return;
            const padX = 2.5;
            const trackBarW = data.cell.width - padX * 2;
            const barH = 3.2;
            const bx = data.cell.x + padX;
            const by = data.cell.y + (data.cell.height - barH) / 2;

            doc.setFillColor(233, 237, 242);
            doc.roundedRect(bx, by, trackBarW, barH, 1.3, 1.3, 'F');

            const startX = bx + (item.barStartPct / 100) * trackBarW;
            const fillW = Math.max(2.5, (item.barWidthPct / 100) * trackBarW);
            if (item.ehSatelite) {
              doc.setFillColor(14, 174, 212);
            } else {
              doc.setFillColor(0, 36, 73);
            }
            doc.roundedRect(startX, by, fillW, barH, 1.3, 1.3, 'F');
          }
        },
      });

      cursorY = (doc.lastAutoTable?.finalY ?? cursorY + 30) + 8;
    }

    // 6. Seção 3: Detalhamento Financeiro por Unidade
    if (cursorY > 165) {
      doc.addPage();
      cursorY = 18;
    }
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(10);
    doc.setTextColor(0, 36, 73);
    doc.text('Detalhamento Financeiro por Unidade', marginX, cursorY);

    const somaVeic = resp.unidades.reduce((s, u) => s + u.locacaoCarro + u.deslocamentoTerrestre, 0);
    autoTable(doc, {
      startY: cursorY + 2.5,
      head: [[
        'Unidade', 'Cidade/UF', 'Aerop.', 'Dist.', 'Itens', 'Téc.', 'Dias', 'Modal',
        'Hosp.', 'Alim.', 'Aéreo', 'Veíc./Km', 'Outros', 'Total',
      ]],
      body: resp.unidades.map(u => [
        u.nome,
        `${u.cidade}/${u.uf}`,
        u.aeroportoIata,
        `${u.distanciaBaseKm} km`,
        u.qtdeItens.toLocaleString('pt-BR'),
        String(u.tecnicos),
        String(u.diasDespesa),
        rotuloModalViagem(u.modalEfetivo),
        brl(u.hospedagem),
        brl(u.alimentacao),
        brl(u.passagemAerea),
        brl(u.locacaoCarro + u.deslocamentoTerrestre),
        brl(u.outros),
        brl(u.total),
      ]),
      foot: [[
        'TOTAL GERAL',
        `${resp.unidades.length} loc.`,
        '',
        '',
        resp.unidades.reduce((s, u) => s + u.qtdeItens, 0).toLocaleString('pt-BR'),
        '',
        '',
        '',
        brl(resp.resumo.hospedagem),
        brl(resp.resumo.alimentacao),
        brl(resp.resumo.aereo),
        brl(somaVeic),
        brl(resp.resumo.outros),
        brl(resp.resumo.totalGeral),
      ]],
      theme: 'striped',
      headStyles: { fillColor: [0, 36, 73], textColor: 255, fontSize: 7.5, cellPadding: 1.8 },
      bodyStyles: { fontSize: 7.5, textColor: [19, 27, 46], cellPadding: 1.8 },
      footStyles: { fillColor: [0, 36, 73], textColor: [23, 211, 255], fontStyle: 'bold', fontSize: 7.5, cellPadding: 2 },
      alternateRowStyles: { fillColor: [248, 250, 252] },
      columnStyles: {
        3: { halign: 'right' },
        4: { halign: 'right' },
        5: { halign: 'center' },
        6: { halign: 'center' },
        8: { halign: 'right' },
        9: { halign: 'right' },
        10: { halign: 'right' },
        11: { halign: 'right' },
        12: { halign: 'right' },
        13: { halign: 'right', fontStyle: 'bold' },
      },
      margin: { left: marginX, right: marginX },
    });

    // 7. Rodapé institucional em todas as páginas
    const totalPaginas = doc.getNumberOfPages();
    for (let pag = 1; pag <= totalPaginas; pag++) {
      doc.setPage(pag);
      doc.setDrawColor(214, 220, 229);
      doc.line(marginX, 198, pageW - marginX, 198);
      doc.setFont('helvetica', 'normal');
      doc.setFontSize(7.5);
      doc.setTextColor(103, 114, 138);
      doc.text('AFIXCODE Patrimônio & Tecnologia  ·  Gerado pelo AfixVendas', marginX, 203);
      doc.text(`Página ${pag} de ${totalPaginas}`, pageW - marginX, 203, { align: 'right' });
    }

    const nomeArq = (req.clienteNome || req.titulo || 'estimativa-viagem').replace(/[^\w\-]+/g, '_');
    doc.save(`${nomeArq}-viagem.pdf`);
  }

  private desenharKpiBranco(
    doc: jsPDF,
    x: number,
    y: number,
    w: number,
    h: number,
    titulo: string,
    valor: string,
    subtitulo: string,
  ): void {
    doc.setFillColor(255, 255, 255);
    doc.setDrawColor(214, 220, 229);
    doc.roundedRect(x, y, w, h, 2.5, 2.5, 'FD');

    doc.setFont('helvetica', 'bold');
    doc.setFontSize(6.8);
    doc.setTextColor(103, 114, 138);
    doc.text(titulo, x + 3.5, y + 5.2);

    doc.setFontSize(9.8);
    doc.setTextColor(0, 36, 73);
    doc.text(valor, x + 3.5, y + 10.8);

    doc.setFont('helvetica', 'normal');
    doc.setFontSize(7);
    doc.setTextColor(76, 87, 112);
    doc.text(subtitulo, x + 3.5, y + 15.2);
  }
}
