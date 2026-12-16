import { Injectable } from '@angular/core';
import jsPDF from 'jspdf';
import autoTable from 'jspdf-autotable';
import { CalculoViagemV2Request, CalculoViagemV2Response } from './viagem-v2.models';

@Injectable({ providedIn: 'root' })
export class RelatorioViagemPdfService {
  gerar(req: CalculoViagemV2Request, resp: CalculoViagemV2Response): void {
    const doc = new jsPDF({ orientation: 'landscape', unit: 'mm', format: 'a4' });
    const brl = (v: number): string =>
      v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

    // Cabeçalho Navy Afixcode
    doc.setFillColor(0, 36, 73);
    doc.rect(0, 0, 297, 24, 'F');
    doc.setTextColor(255, 255, 255);
    doc.setFontSize(15);
    doc.text('AFIXCODE · Estimativa de Despesas de Viagem', 14, 11);
    doc.setFontSize(9.5);
    const cliente = req.clienteNome || req.titulo || 'Cliente';
    const cnpj = req.clienteCnpj ? ` · CNPJ: ${req.clienteCnpj}` : '';
    const regime = req.regimeFiscal === 'Reembolso'
      ? 'Regime: Reembolso Direto via Nota de Débito (sem incidência de impostos ou margem)'
      : `Regime: Despesas Inclusas na NF (Gross-up imposto ${(resp.resumo.aliquotaImposto * 100).toFixed(2)}%)`;
    doc.text(`Cliente: ${cliente}${cnpj}   |   ${regime}`, 14, 18.5);

    doc.setTextColor(19, 27, 46);
    doc.setFontSize(11);
    doc.text('Resumo por Categoria', 14, 33);

    const linhasCat: string[][] = [
      ['Hospedagem', brl(resp.resumo.hospedagem)],
      ['Alimentação', brl(resp.resumo.alimentacao)],
      ['Passagens Aéreas', brl(resp.resumo.aereo)],
      ['Veículos e Deslocamento Rodoviário', brl(resp.resumo.veiculoEDeslocamento)],
      ['Locomoção Local', brl(resp.resumo.locomocao)],
      ['Contingência / Outros (10%)', brl(resp.resumo.outros)],
      ['Subtotal Despesas', brl(resp.resumo.subtotal)],
    ];
    if (resp.resumo.impostos > 0) {
      linhasCat.push([`Impostos (${(resp.resumo.aliquotaImposto * 100).toFixed(2)}%)`, brl(resp.resumo.impostos)]);
    }
    linhasCat.push(['TOTAL ESTIMADO DE VIAGEM', brl(resp.resumo.totalGeral)]);

    autoTable(doc, {
      startY: 36,
      head: [['Categoria', 'Valor Estimado']],
      body: linhasCat,
      theme: 'grid',
      headStyles: { fillColor: [0, 36, 73], textColor: 255 },
      columnStyles: { 1: { halign: 'right' } },
      tableWidth: 130,
      margin: { left: 14 },
    });

    const yUn = (doc as unknown as { lastAutoTable?: { finalY: number } }).lastAutoTable?.finalY ?? 100;
    doc.setFontSize(11);
    doc.text('Detalhamento por Unidade', 14, yUn + 10);

    autoTable(doc, {
      startY: yUn + 13,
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
        u.modalEfetivo,
        brl(u.hospedagem),
        brl(u.alimentacao),
        brl(u.passagemAerea),
        brl(u.locacaoCarro + u.deslocamentoTerrestre),
        brl(u.outros),
        brl(u.total),
      ]),
      theme: 'striped',
      headStyles: { fillColor: [0, 36, 73], textColor: 255, fontSize: 8 },
      bodyStyles: { fontSize: 8 },
      margin: { left: 14, right: 14 },
    });

    const nomeArq = (req.clienteNome || req.titulo || 'estimativa-viagem').replace(/[^\w\-]+/g, '_');
    doc.save(`${nomeArq}-viagem.pdf`);
  }
}
