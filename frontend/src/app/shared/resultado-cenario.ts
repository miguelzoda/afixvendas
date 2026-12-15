import { Component, computed, input, signal } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatTooltipModule } from '@angular/material/tooltip';
import { CenarioResultado, nomeTransporte, tecnicosDaUnidade } from '../core/models';

@Component({
  selector: 'app-resultado-cenario',
  imports: [CurrencyPipe, DecimalPipe, MatIconModule, MatButtonModule, MatTooltipModule],
  template: `
    @let c = cenario();
    <div class="tabela-rolagem">
      <table class="dados">
        <thead>
          <tr>
            <th></th>
            <th>Unidade</th><th>Classificação</th><th>Transporte</th>
            <th class="num">Itens</th><th class="num" matTooltip="Locais (agências) na cidade">Locais</th><th class="num">Técn.</th><th class="num" matTooltip="Itens por dia por técnico">Produt.</th>
            <th class="num" matTooltip="Itens / técnicos / produtividade">Dias trab.</th>
            <th class="num" matTooltip="Finais de semana">FDS</th>
            <th class="num" matTooltip="Dias considerados para despesas">Dias desp.</th>
            <th class="num" matTooltip="Quartos duplos">Quartos</th>
            <th class="num">Hospedagem</th><th class="num">Alimentação</th>
            <th class="num">Carros</th><th class="num">Locação</th>
            <th class="num">Locom. (diária)</th><th class="num">Locom. (único)</th>
            <th class="num">Aéreo</th><th class="num">Passagem</th>
            <th class="num" matTooltip="Ônibus (passagens) ou carro alugado saindo da base (km × custo/km)">Desloc. terrestre</th>
            <th class="num">Outros</th>
            <th class="num">Subtotal</th><th class="num">Impostos</th><th class="num">Total</th>
            @if (c.venda) { <th class="num" matTooltip="PV mão de obra + despesas com impostos">Preço de venda</th> }
          </tr>
        </thead>
        <tbody>
          @for (u of pagina(); track u.indice) {
            @let r = u.resultado;
            <tr>
              <td>
                <button mat-icon-button class="nao-imprimir" (click)="alternar(u.indice)" matTooltip="Ver custos unitários e fontes">
                  <mat-icon>{{ aberto().has(u.indice) ? 'expand_less' : 'expand_more' }}</mat-icon>
                </button>
              </td>
              <td><strong>{{ u.entrada.descricao }}</strong><br /><span class="muted">{{ u.entrada.cidade }}/{{ u.entrada.uf }}</span>
                @if (u.polo) { <br /><span class="polo" [class.sat]="u.atendidaPeloPolo">{{ u.atendidaPeloPolo ? 'bate-volta · ' : 'sede · ' }}{{ u.polo }}</span> }</td>
              <td>{{ u.codigoRegional }}</td>
              <td>{{ nomeTransporte(r.transporte) }}@if (r.distanciaKm) {<br /><span class="muted">{{ r.distanciaKm | number }} km</span>}</td>
              <td class="num">{{ u.entrada.qtdeItens | number }}</td>
              <td class="num">{{ r.qtdeLocais ?? 1 }}@if (r.trocasLocais) {<br /><span class="muted">{{ r.horasDeslocamento | number: '1.0-1' }} h desl.</span>}</td>
              <td class="num">{{ tecnicos(u) }}</td>
              <td class="num">{{ u.produtividadeUsada }}</td>
              <td class="num">{{ r.diasTrabalho }}</td>
              <td class="num">{{ r.finaisDeSemana }}</td>
              <td class="num">{{ r.diasDespesa }}</td>
              <td class="num">{{ r.quartos }}</td>
              <td class="num">{{ r.hospedagem | currency: 'BRL' }}</td>
              <td class="num">{{ r.alimentacao | currency: 'BRL' }}</td>
              <td class="num">{{ r.carros }}</td>
              <td class="num">{{ r.locacaoCarro | currency: 'BRL' }}</td>
              <td class="num">{{ r.locomocaoDiaria | currency: 'BRL' }}</td>
              <td class="num">{{ r.locomocaoUnico | currency: 'BRL' }}</td>
              <td class="num">{{ r.usaAereo ? 'S' : 'N' }}</td>
              <td class="num">{{ r.passagemAerea | currency: 'BRL' }}</td>
              <td class="num">{{ r.deslocamentoTerrestre | currency: 'BRL' }}</td>
              <td class="num">{{ r.outros | currency: 'BRL' }}</td>
              <td class="num">{{ r.subtotal | currency: 'BRL' }}</td>
              <td class="num">{{ r.impostos | currency: 'BRL' }}</td>
              <td class="num"><strong>{{ r.total | currency: 'BRL' }}</strong></td>
              @if (u.venda) { <td class="num"><strong>{{ u.venda.precoVenda | currency: 'BRL' }}</strong></td> }
            </tr>
            @if (aberto().has(u.indice)) {
              <tr class="detalhe">
                <td></td>
                <td colspan="25">
                  <div class="unitarios">
                    <span><b>Produtividade:</b> {{ u.produtividadeUsada }} itens/dia</span>
                    <span><b>Técnicos:</b> {{ tecnicos(u) }}</span>
                    <span><b>Itens:</b> {{ u.entrada.qtdeItens | number }}</span>
                    @if (u.venda; as v) {
                      <span><b>Técnico-dias:</b> {{ v.tecnicoDias | number }}</span>
                      <span><b>Custo MO:</b> {{ v.custoMaoDeObra | currency: 'BRL' }}</span>
                      <span><b>PV MO:</b> {{ v.pvMaoDeObra | currency: 'BRL' }}</span>
                      <span><b>Despesas c/ impostos:</b> {{ v.despesasRepassadas | currency: 'BRL' }}</span>
                      <span><b>PV por local:</b> {{ v.porLocal | currency: 'BRL' }}</span>
                    }
                    <span><b>Hospedagem (diária duplo):</b> {{ u.precos.hospedagemDiariaDuplo | currency: 'BRL' }}</span>
                    <span><b>Alimentação (diária/téc.):</b> {{ u.precos.alimentacaoDiariaTecnico | currency: 'BRL' }}</span>
                    <span><b>Locação (diária):</b> {{ u.precos.locacaoCarroDiaria | currency: 'BRL' }}</span>
                    <span><b>Passagem (por téc.):</b> {{ u.precos.passagemAereaPorTecnico | currency: 'BRL' }}</span>
                    <span><b>% Outros:</b> {{ u.precos.percentualOutros * 100 | number: '1.0-1' }}%</span>
                    <span><b>Conta FDS:</b> {{ u.precos.trabalhaFimDeSemana ? 'Sim' : 'Não' }}</span>
                  </div>
                  <div class="fontes">
                    @for (f of u.fontes; track $index) {
                      <span class="fonte"><b>{{ f.item }}:</b>
                        @if (f.url) {
                          <a [href]="f.url" target="_blank" rel="noopener">{{ f.origem }}</a>
                        } @else {
                          {{ f.origem }}
                        }
                      </span>
                    }
                  </div>
                  @for (o of u.observacoes; track $index) {
                    <div class="muted">• {{ o }}</div>
                  }
                  <h4>Memória de cálculo</h4>
                  <table class="memoria">
                    @for (m of u.memoria; track $index) {
                      <tr [class.total]="m.item === 'Total'"><th>{{ m.item }}</th><td>{{ m.calculo }}</td><td class="num">{{ m.resultado }}</td></tr>
                    }
                  </table>
                </td>
              </tr>
            }
          }
        </tbody>
        <tfoot>
          @let t = c.totais;
          <tr>
            <td></td>
            <td>Total ({{ c.unidades.length }} {{ c.unidades.length > 1 ? 'unidades' : 'unidade' }})</td>
            <td></td><td></td>
            <td class="num">{{ totalItens() | number }}</td><td class="num">{{ totalLocais() | number }}</td><td class="num">{{ totalTecnicos() }}</td><td></td>
            <td class="num">{{ t.diasTrabalho }}</td>
            <td class="num">{{ t.finaisDeSemana }}</td>
            <td class="num">{{ t.diasDespesa }}</td>
            <td class="num">{{ t.quartos }}</td>
            <td class="num">{{ t.hospedagem | currency: 'BRL' }}</td>
            <td class="num">{{ t.alimentacao | currency: 'BRL' }}</td>
            <td class="num">{{ t.carros }}</td>
            <td class="num">{{ t.locacaoCarro | currency: 'BRL' }}</td>
            <td class="num">{{ t.locomocaoDiaria | currency: 'BRL' }}</td>
            <td class="num">{{ t.locomocaoUnico | currency: 'BRL' }}</td>
            <td></td>
            <td class="num">{{ t.passagemAerea | currency: 'BRL' }}</td>
            <td class="num">{{ t.deslocamentoTerrestre | currency: 'BRL' }}</td>
            <td class="num">{{ t.outros | currency: 'BRL' }}</td>
            <td class="num">{{ t.subtotal | currency: 'BRL' }}</td>
            <td class="num">{{ t.impostos | currency: 'BRL' }}</td>
            <td class="num">{{ t.total | currency: 'BRL' }}</td>
            @if (c.venda) { <td class="num">{{ c.venda.precoVenda | currency: 'BRL' }}</td> }
          </tr>
        </tfoot>
      </table>
    </div>
    @if (c.unidades.length > tamanho) {
      <div class="paginacao nao-imprimir">
        <button mat-icon-button (click)="irPara(pag() - 1)" [disabled]="pag() === 0"><mat-icon>chevron_left</mat-icon></button>
        <span>Unidades {{ pag() * tamanho + 1 }}–{{ fimPagina() }} de {{ c.unidades.length }}</span>
        <button mat-icon-button (click)="irPara(pag() + 1)" [disabled]="fimPagina() >= c.unidades.length"><mat-icon>chevron_right</mat-icon></button>
      </div>
    }
  `,
  styles: `
    .polo { font-size: 11px; color: var(--mat-sys-primary); } .polo.sat { color: var(--mat-sys-on-surface-variant); font-style: italic; }
    tr.detalhe td { background: var(--mat-sys-surface-container-lowest); white-space: normal; }
    .unitarios, .fontes { display: flex; flex-wrap: wrap; gap: 6px 18px; margin: 4px 0 8px; }
    .fonte { font-size: 12px; }
    h4 { margin: 10px 0 4px; font-weight: 500; }
    table.memoria { border-collapse: collapse; font-size: 12px; max-width: 1000px; }
    table.memoria th { text-align: left; padding: 2px 12px 2px 0; font-weight: 500; white-space: nowrap; background: none; position: static; }
    table.memoria td { padding: 2px 12px 2px 0; border: none; white-space: normal; }
    table.memoria tr.total { font-weight: 600; }
    .paginacao { display: flex; align-items: center; justify-content: flex-end; gap: 8px; font-size: 13px; }
  `,
})
export class ResultadoCenario {
  cenario = input.required<CenarioResultado>();
  nomeTransporte = nomeTransporte;
  tecnicos = tecnicosDaUnidade;
  aberto = signal(new Set<number>());
  readonly tamanho = 50;
  pag = signal(0);
  pagina = computed(() => this.cenario().unidades.slice(this.pag() * this.tamanho, (this.pag() + 1) * this.tamanho));
  fimPagina = computed(() => Math.min(this.cenario().unidades.length, (this.pag() + 1) * this.tamanho));
  irPara(p: number) { this.pag.set(Math.max(0, p)); }
  totalItens = computed(() => this.cenario().unidades.reduce((s, u) => s + u.entrada.qtdeItens, 0));
  totalLocais = computed(() => this.cenario().unidades.reduce((s, u) => s + (u.entrada.qtdeLocais ?? 1), 0));
  totalTecnicos = computed(() => this.cenario().unidades.reduce((s, u) => s + tecnicosDaUnidade(u), 0));

  alternar(i: number) {
    const s = new Set(this.aberto());
    if (s.has(i)) s.delete(i);
    else s.add(i);
    this.aberto.set(s);
  }
}
