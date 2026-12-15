import { Component, computed, input, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { CenarioResultado } from '../core/models';

export interface Cotacao { regiao: string; item: string; origem: string; valor?: number | null; url?: string | null; unidades: number; }

/** Junta as cotações pesquisadas (uma linha por região/item/portal), em vez de repeti-las em cada unidade. */
export function cotacoesDoCenario(c: CenarioResultado): Cotacao[] {
  const mapa = new Map<string, Cotacao>();
  for (const u of c.unidades)
    for (const f of u.fontes) {
      if (f.origem.startsWith('Planilha') || f.origem === 'Valor padrão informado' || f.origem === 'Informado na unidade') continue;
      const k = `${u.codigoRegional}|${f.item}|${f.origem}|${f.url ?? ''}|${f.valor ?? ''}`;
      const x = mapa.get(k);
      if (x) x.unidades++;
      else mapa.set(k, { regiao: u.codigoRegional, item: f.item, origem: f.origem, valor: f.valor, url: f.url, unidades: 1 });
    }
  return [...mapa.values()].sort((a, b) => a.regiao.localeCompare(b.regiao) || a.item.localeCompare(b.item));
}

@Component({
  selector: 'app-cotacoes',
  imports: [CurrencyPipe, MatIconModule, MatButtonModule],
  template: `
    <p class="muted">{{ todas().length }} cotação(ões) em portais confiáveis. A média de cada item por região é a usada no cálculo.</p>
    <div class="tabela-rolagem">
      <table class="dados">
        <thead><tr><th>Região</th><th>Item</th><th>Portal / detalhe</th><th class="num">Valor</th><th class="num">Unidades</th><th>Link</th></tr></thead>
        <tbody>
          @for (x of pagina(); track $index) {
            <tr><td>{{ x.regiao }}</td><td>{{ x.item }}</td><td class="quebra">{{ x.origem }}</td>
              <td class="num">{{ x.valor != null ? (x.valor | currency: 'BRL') : '—' }}</td><td class="num">{{ x.unidades }}</td>
              <td>@if (x.url) { <a [href]="x.url" target="_blank" rel="noopener">abrir</a> }</td></tr>
          }
        </tbody>
      </table>
    </div>
    @if (todas().length > tamanho) {
      <div class="pag">
        <button mat-icon-button (click)="pag.set(pag() - 1)" [disabled]="pag() === 0"><mat-icon>chevron_left</mat-icon></button>
        <span>{{ pag() * tamanho + 1 }}–{{ fim() }} de {{ todas().length }}</span>
        <button mat-icon-button (click)="pag.set(pag() + 1)" [disabled]="fim() >= todas().length"><mat-icon>chevron_right</mat-icon></button>
      </div>
    }
  `,
  styles: `.pag { display: flex; align-items: center; justify-content: flex-end; gap: 8px; font-size: 13px; }`,
})
export class Cotacoes {
  cenario = input.required<CenarioResultado>();
  readonly tamanho = 50;
  pag = signal(0);
  todas = computed(() => cotacoesDoCenario(this.cenario()));
  pagina = computed(() => this.todas().slice(this.pag() * this.tamanho, (this.pag() + 1) * this.tamanho));
  fim = computed(() => Math.min(this.todas().length, (this.pag() + 1) * this.tamanho));
}
