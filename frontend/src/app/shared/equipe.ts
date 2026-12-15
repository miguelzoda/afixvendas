import { Component, computed, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { DistribuicaoTecnicos } from '../core/models';

/** Distribuição da equipe salva com a estimativa: modos de execução, técnicos por local e remanejamentos. */
@Component({
  selector: 'app-equipe',
  imports: [DecimalPipe, MatIconModule, MatButtonModule],
  template: `
    @let d = distribuicao();
    <div class="kpis">
      <div><span>Execução</span><b>{{ nomes[d.execucao] }}</b></div>
      <div><span>Técnicos</span><b>{{ d.tecnicosUsados }}</b></div>
      <div><span>Duração prevista</span><b>{{ d.diasPrevistos }} dias úteis</b></div>
      @if (d.prazoDiasUteis) { <div><span>Prazo</span><b>{{ d.prazoDiasUteis }} dias úteis</b></div> }
      @if (d.tecnicosNecessariosParaPrazo) { <div><span>Mínimo p/ o prazo</span><b>{{ d.tecnicosNecessariosParaPrazo }} técnicos</b></div> }
      <div><span>Trabalho total</span><b>{{ d.tecnicoDiasTotal | number: '1.0-0' }} técnico-dias</b></div>
    </div>
    <ul class="rec">
      @for (r of d.recomendacoes; track $index) { <li>{{ r }}</li> }
      @if (d.alternativa) { <li>{{ d.alternativa }}</li> }
    </ul>
    @if (d.comparacao.length) {
      <div class="modos">
        @for (c of d.comparacao; track c.execucao) {
          <div class="modo" [class.atual]="c.execucao === d.execucao" [class.ok]="c.cumpre" [class.nao]="!c.cumpre">
            <b>{{ c.nome }}</b><span class="dias">{{ c.dias != null ? c.dias + ' dias úteis' : '—' }}</span><small>{{ c.observacao }}</small>
          </div>
        }
      </div>
    }
    <div class="tabela-rolagem">
      <table class="dados">
        <thead><tr><th>#</th><th>Local</th><th class="num">Itens</th><th class="num">Técnico-dias</th><th class="num">Técnicos</th>
          <th class="num">Dias no local</th>
          @if (mista()) { <th class="num">Do dia</th><th class="num">Ao dia</th><th class="num">Equipe máx.</th> }</tr></thead>
        <tbody>
          @for (x of linhas(); track x.indice) {
            <tr><td class="num">{{ x.indice + 1 }}</td><td>{{ x.descricao }}</td><td class="num">{{ x.itens | number }}</td>
              <td class="num">{{ x.tecnicoDias | number: '1.0-1' }}</td><td class="num"><b>{{ x.tecnicosSugeridos }}</b></td><td class="num">{{ x.diasPrevistos }}</td>
              @if (mista()) { <td class="num">{{ x.diaInicio ?? '—' }}</td><td class="num">{{ x.diaFim ?? '—' }}</td><td class="num">{{ x.equipeMaxima ?? '—' }}</td> }</tr>
          }
        </tbody>
      </table>
    </div>
    @if (d.linhas.length > tamanho) {
      <div class="pag">
        <button mat-icon-button (click)="pag.set(pag() - 1)" [disabled]="pag() === 0"><mat-icon>chevron_left</mat-icon></button>
        <span>{{ pag() * tamanho + 1 }}–{{ fim() }} de {{ d.linhas.length }}</span>
        <button mat-icon-button (click)="pag.set(pag() + 1)" [disabled]="fim() >= d.linhas.length"><mat-icon>chevron_right</mat-icon></button>
      </div>
    }
    @if (d.movimentos.length) {
      <details class="mov"><summary>Remanejamentos de técnicos ({{ d.movimentos.length }})</summary>
        @for (m of d.movimentos; track $index) { <div>{{ m }}</div> }
      </details>
    }
    <p class="muted nota">"Técnicos" é a equipe média no local — a usada no cálculo de custos. Itens incluem o tempo de deslocamento entre locais.</p>
  `,
  styles: `
    .kpis { display: flex; flex-wrap: wrap; gap: 8px 24px; margin-bottom: 6px; }
    .kpis div { display: flex; flex-direction: column; } .kpis span { font-size: 12px; color: var(--mat-sys-on-surface-variant); } .kpis b { font-size: 17px; }
    .rec { margin: 6px 0; padding-left: 20px; font-size: 13px; }
    .modos { display: flex; gap: 8px; flex-wrap: wrap; margin: 6px 0 10px; }
    .modo { display: flex; flex-direction: column; padding: 8px 12px; min-width: 170px; max-width: 260px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 10px; }
    .modo.atual { border: 2px solid var(--mat-sys-primary); } .modo.ok .dias { color: #2e7d32; } .modo.nao .dias { color: #c62828; }
    .modo .dias { font-weight: 600; } .modo small { font-size: 12px; color: var(--mat-sys-on-surface-variant); }
    .pag { display: flex; align-items: center; justify-content: flex-end; gap: 8px; font-size: 13px; }
    .mov { margin: 6px 0; font-size: 13px; max-height: 260px; overflow: auto; }
    .nota { font-size: 12px; }
  `,
})
export class Equipe {
  distribuicao = input.required<DistribuicaoTecnicos>();
  readonly nomes: Record<string, string> = { Paralela: 'Paralela', Sequencial: 'Sequencial', Mista: 'Mista' };
  readonly tamanho = 50;
  pag = signal(0);
  mista = computed(() => this.distribuicao().execucao === 'Mista');
  linhas = computed(() => this.distribuicao().linhas.slice(this.pag() * this.tamanho, (this.pag() + 1) * this.tamanho));
  fim = computed(() => Math.min(this.distribuicao().linhas.length, (this.pag() + 1) * this.tamanho));
}
