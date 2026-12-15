import { Component, input } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ComparativoResultado, ItemComparativo } from '../core/models';

@Component({
  selector: 'app-comparativo',
  imports: [CurrencyPipe, DecimalPipe],
  template: `
    @let c = comparativo();
    <div class="cards">
      <div class="card"><span>Cálculo padrão (planilha)</span><strong>{{ c.total.padrao | currency: 'BRL' }}</strong></div>
      <div class="card"><span>Cálculo otimizado (pesquisa)</span><strong>{{ c.total.otimizado | currency: 'BRL' }}</strong></div>
      <div class="card" [class.economia]="c.total.diferenca < 0" [class.acrescimo]="c.total.diferenca > 0">
        <span>Diferença (otimizado − padrão)</span>
        <strong>{{ c.total.diferenca | currency: 'BRL' }}</strong>
        @if (c.total.percentual != null) {
          <small>{{ c.total.percentual | number: '1.1-1' }}%</small>
        }
      </div>
    </div>

    <div class="tabelas">
      @for (grupo of [{ titulo: 'Por categoria', itens: c.porCategoria }, { titulo: 'Por unidade', itens: c.porUnidade }]; track grupo.titulo) {
        <div>
          <h3>{{ grupo.titulo }}</h3>
          <table class="dados">
            <thead>
              <tr><th></th><th class="num">Padrão</th><th class="num">Otimizado</th><th class="num">Diferença</th><th class="num">%</th></tr>
            </thead>
            <tbody>
              @for (i of grupo.itens; track $index) {
                <tr>
                  <td>{{ i.item }}</td>
                  <td class="num">{{ i.padrao | currency: 'BRL' }}</td>
                  <td class="num">{{ i.otimizado | currency: 'BRL' }}</td>
                  <td [class]="cls(i)">{{ i.diferenca | currency: 'BRL' }}</td>
                  <td [class]="cls(i)">{{ i.percentual != null ? (i.percentual | number: '1.1-1') + '%' : '—' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    </div>
  `,
  styles: `
    .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; margin-bottom: 16px; }
    .card { padding: 16px; border-radius: 12px; background: var(--mat-sys-surface-container); display: flex; flex-direction: column; gap: 4px; }
    .card span { font-size: 12px; color: var(--mat-sys-on-surface-variant); }
    .card strong { font-size: 22px; }
    .card.economia { background: #dff5e3; }
    .card.acrescimo { background: #fde7e4; }
    .tabelas { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 380px), 1fr)); gap: 16px; }
    .tabelas > div { overflow-x: auto; }
    h3 { margin: 0 0 8px; font-weight: 500; }
  `,
})
export class Comparativo {
  comparativo = input.required<ComparativoResultado>();
  cls(i: ItemComparativo) {
    return 'num ' + (i.diferenca > 0 ? 'positivo' : i.diferenca < 0 ? 'negativo' : '');
  }
}
