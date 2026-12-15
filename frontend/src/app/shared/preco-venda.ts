import { Component, input } from '@angular/core';
import { CurrencyPipe, DecimalPipe, PercentPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { VendaCenario } from '../core/models';

/** Mão de obra e preço de venda (modelo da planilha do Glauco). */
@Component({
  selector: 'app-preco-venda',
  imports: [CurrencyPipe, DecimalPipe, PercentPipe, MatIconModule],
  template: `
    @let v = venda();
    <div class="pv">
      <div class="destaque">
        <span>Preço de venda (PV)</span>
        <b>{{ v.precoVenda | currency: 'BRL' }}</b>
        <small>{{ v.porLocal | currency: 'BRL' }} por local · {{ v.porItem | currency: 'BRL' : 'symbol' : '1.2-4' }} por item</small>
      </div>
      <div class="bloco">
        <h4><mat-icon>engineering</mat-icon> Mão de obra</h4>
        <div class="l"><span>Técnico-dias</span><b>{{ v.tecnicoDias | number: '1.0-0' }}</b></div>
        <div class="l"><span>Custo/dia do técnico</span><b>{{ v.custoMoDia | currency: 'BRL' }}</b></div>
        <div class="l"><span>Custo da mão de obra</span><b>{{ v.custoMaoDeObra | currency: 'BRL' }}</b></div>
        <div class="l sub"><span>+ impostos ({{ v.impostosPct | percent: '1.1-1' }})</span><span>{{ v.impostosMaoDeObra | currency: 'BRL' }}</span></div>
        <div class="l sub"><span>+ ADM/COM ({{ v.admComPct | percent: '1.1-1' }})</span><span>{{ v.admComMaoDeObra | currency: 'BRL' }}</span></div>
        <div class="l sub"><span>+ lucro ({{ v.lucroPct | percent: '1.1-1' }})</span><span>{{ v.lucroMaoDeObra | currency: 'BRL' }}</span></div>
        <div class="l t"><span>PV mão de obra (markup {{ v.markup | number: '1.4-4' }})</span><b>{{ v.pvMaoDeObra | currency: 'BRL' }}</b></div>
      </div>
      <div class="bloco">
        <h4><mat-icon>luggage</mat-icon> Despesas de viagem</h4>
        <div class="l"><span>Despesas</span><b>{{ v.despesas | currency: 'BRL' }}</b></div>
        <div class="l sub"><span>+ impostos ({{ v.impostosPct | percent: '1.1-1' }})</span><span>{{ v.impostosDespesas | currency: 'BRL' }}</span></div>
        <div class="l t"><span>Despesas repassadas</span><b>{{ v.despesasRepassadas | currency: 'BRL' }}</b></div>
        <div class="l"><span>Locais</span><b>{{ v.locais | number }}</b></div>
        <div class="l"><span>Itens</span><b>{{ v.itens | number }}</b></div>
      </div>
    </div>
  `,
  styles: `
    .pv { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 12px; }
    .destaque { display: flex; flex-direction: column; justify-content: center; gap: 4px; padding: 16px; border-radius: 12px;
      background: #e8f3e3; color: #1e4620; }
    .destaque span { font-size: 13px; } .destaque b { font-size: 26px; } .destaque small { font-size: 12px; }
    .bloco { padding: 8px 12px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; }
    h4 { display: flex; align-items: center; gap: 6px; margin: 4px 0 8px; font-weight: 500; }
    .l { display: flex; justify-content: space-between; gap: 12px; padding: 2px 0; font-size: 13px; }
    .l.sub { color: var(--mat-sys-on-surface-variant); font-size: 12px; padding-left: 10px; }
    .l.t { border-top: 1px solid var(--mat-sys-outline-variant); margin-top: 4px; padding-top: 4px; }
    @media (prefers-color-scheme: dark) { .destaque { background: #1f3a1d; color: #cfe8c8; } }
  `,
})
export class PrecoVenda {
  venda = input.required<VendaCenario>();
}
