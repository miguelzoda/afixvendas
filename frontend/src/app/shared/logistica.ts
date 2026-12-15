import { Component, computed, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { LogisticaResultado } from '../core/models';

/** Polos (locais feitos a partir da mesma hospedagem) e rota de visita sugerida. */
@Component({
  selector: 'app-logistica',
  imports: [DecimalPipe, MatIconModule, MatButtonModule],
  template: `
    @let l = logistica();
    <div class="kpis">
      <div><span>Polos</span><b>{{ l.polos.length }}</b></div>
      <div><span>Locais em bate-volta</span><b>{{ satelites() }}</b></div>
      @if (l.rota; as r) {
        <div><span>Rota</span><b>{{ r.totalKm | number: '1.0-0' }} km</b></div>
        <div><span>Ida e volta a cada local</span><b>{{ r.kmSemRota | number: '1.0-0' }} km</b></div>
      }
      @if (l.pesquisasReaproveitadas) { <div><span>Pesquisas evitadas</span><b>{{ l.pesquisasReaproveitadas }}</b></div> }
    </div>
    <ul class="rec">
      @for (o of l.observacoes; track $index) { <li>{{ o }}</li> }
      @if (l.cidadesSemCoordenada) { <li>{{ l.cidadesSemCoordenada }} cidade(s) ainda sem localização no mapa — calcule de novo para incluí-las.</li> }
    </ul>

    @if (l.polos.length) {
      <h4>Polos (até {{ l.raioKm }} km) — a sede hospeda a equipe; os demais locais são feitos em bate-volta</h4>
      <div class="tabela-rolagem">
        <table class="dados">
          <thead><tr><th>Polo</th><th>Locais em bate-volta</th><th class="num">Itens</th><th class="num">Técnicos</th><th class="num">Dias</th></tr></thead>
          <tbody>
            @for (p of l.polos; track p.nome) {
              <tr>
                <td><b>{{ p.nome }}</b><br><small>sede: {{ p.sede.descricao }}</small></td>
                <td class="quebra">
                  @for (s of p.satelites; track s.indice) {
                    <div>{{ s.descricao }} — {{ s.cidade }}/{{ s.uf }}, {{ s.km | number: '1.0-0' }} km, {{ s.itens | number }} itens</div>
                  }
                </td>
                <td class="num">{{ p.itens | number }}</td><td class="num">{{ p.tecnicos }}</td><td class="num">{{ p.diasTrabalho }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }

    @if (l.rota; as r) {
      <h4>Rota saindo de {{ r.origem }} {{ r.aplicadaNoCusto ? '(usada no custo)' : '(sugestão de ordem)' }}</h4>
      <div class="tabela-rolagem">
        <table class="dados">
          <thead><tr><th class="num">#</th><th>Local</th><th>Cidade/UF</th><th class="num">Km do trecho</th></tr></thead>
          <tbody>
            @for (p of paradas(); track p.ordem) {
              <tr><td class="num">{{ p.ordem }}</td><td>{{ p.descricao }}</td><td>{{ p.cidade }}/{{ p.uf }}</td><td class="num">{{ p.kmTrecho | number: '1.0-0' }}</td></tr>
            }
            @if (fim() >= r.paradas.length) {
              <tr><td></td><td><i>Volta a {{ r.origem }}</i></td><td></td><td class="num">{{ r.kmVolta | number: '1.0-0' }}</td></tr>
            }
          </tbody>
        </table>
      </div>
      @if (r.paradas.length > tamanho) {
        <div class="pag">
          <button mat-icon-button (click)="pag.set(pag() - 1)" [disabled]="pag() === 0"><mat-icon>chevron_left</mat-icon></button>
          <span>{{ pag() * tamanho + 1 }}–{{ fim() }} de {{ r.paradas.length }}</span>
          <button mat-icon-button (click)="pag.set(pag() + 1)" [disabled]="fim() >= r.paradas.length"><mat-icon>chevron_right</mat-icon></button>
        </div>
      }
    }
  `,
  styles: `
    .kpis { display: flex; flex-wrap: wrap; gap: 8px 24px; margin-bottom: 6px; }
    .kpis div { display: flex; flex-direction: column; } .kpis span { font-size: 12px; color: var(--mat-sys-on-surface-variant); } .kpis b { font-size: 17px; }
    .rec { margin: 6px 0; padding-left: 20px; font-size: 13px; }
    h4 { margin: 14px 0 6px; font-size: 14px; }
    small { color: var(--mat-sys-on-surface-variant); }
    .pag { display: flex; align-items: center; justify-content: flex-end; gap: 8px; font-size: 13px; }
  `,
})
export class LogisticaView {
  logistica = input.required<LogisticaResultado>();
  readonly tamanho = 50;
  pag = signal(0);
  satelites = computed(() => this.logistica().polos.reduce((n, p) => n + p.satelites.length, 0));
  paradas = computed(() => (this.logistica().rota?.paradas ?? []).slice(this.pag() * this.tamanho, (this.pag() + 1) * this.tamanho));
  fim = computed(() => Math.min(this.logistica().rota?.paradas.length ?? 0, (this.pag() + 1) * this.tamanho));
}
