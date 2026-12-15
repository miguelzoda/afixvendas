import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatSnackBar } from '@angular/material/snack-bar';
import { mensagemErro } from '../../core/api.service';
import { StatusChave } from '../../core/models';

interface ModeloIa { id: string; nome: string; descricao: string; usdEntradaMTok: number; usdSaidaMTok: number; }
interface ResumoUso { chamadas: number; sucessos: number; falhas: number; tokensEntrada: number; tokensSaida: number; buscasWeb: number; custoUsd: number; }
interface UsoIa { id: number; data: string; tipo: string; descricao: string; modelo: string; tokensEntrada: number; tokensSaida: number; buscasWeb: number; custoUsd: number; sucesso: boolean; erro?: string | null; }
interface PainelIa { chave: StatusChave & { modelo: string }; modelos: ModeloIa[]; total: ResumoUso; mes: ResumoUso; ultimas: UsoIa[]; ultimoErro?: string | null; ultimoErroEm?: string | null; }
interface ResultadoTeste { ok: boolean; semCreditos: boolean; mensagem: string; latenciaMs: number; custoUsd: number; }

const API = '/api/v1/ia';

@Component({
  selector: 'app-ia',
  imports: [FormsModule, CurrencyPipe, DatePipe, DecimalPipe, MatCardModule, MatButtonModule, MatIconModule, MatFormFieldModule,
    MatInputModule, MatButtonToggleModule, MatProgressBarModule, MatTooltipModule],
  template: `
    <h1>Pesquisa com IA</h1>
    <p class="muted">Chave da Anthropic usada no cálculo otimizado para pesquisar passagens, hospedagem, refeição, locação e ônibus — e o consumo de créditos.</p>

    @if (p(); as p) {
      <!-- Situação -->
      <div class="status" [class.ok]="p.chave.configurada && teste()?.ok !== false" [class.ruim]="!p.chave.configurada || teste()?.ok === false">
        <mat-icon>{{ !p.chave.configurada ? 'key_off' : teste()?.ok === false ? 'error' : 'check_circle' }}</mat-icon>
        <div>
          @if (!p.chave.configurada) {
            <strong>Pesquisa online desativada</strong>
            <span>Cadastre a chave abaixo. Sem ela, o cálculo otimizado usa os valores padrão do cabeçalho ou da planilha.</span>
          } @else if (teste(); as t) {
            <strong>{{ t.ok ? 'Pronta para usar' : (t.semCreditos ? 'Sem créditos' : 'Com problema') }}</strong>
            <span>{{ t.mensagem }} <span class="muted">({{ t.latenciaMs }} ms)</span></span>
          } @else {
            <strong>Chave cadastrada — terminada em …{{ p.chave.final }}</strong>
            <span>{{ p.chave.origem === 'tela' ? 'Cadastrada nesta tela' + (p.chave.atualizadaEm ? ' em ' + (p.chave.atualizadaEm | date: 'dd/MM/yyyy HH:mm') : '') : 'Configurada no servidor' }}.
              Clique em “Testar créditos” para confirmar o saldo.</span>
          }
        </div>
        <button mat-flat-button (click)="testar()" [disabled]="!p.chave.configurada || testando()"><mat-icon>bolt</mat-icon> {{ testando() ? 'Testando…' : 'Testar créditos' }}</button>
      </div>
      @if (testando()) { <mat-progress-bar mode="indeterminate" /> }

      <div class="grade">
        <!-- Chave -->
        <mat-card appearance="outlined">
          <mat-card-header><mat-card-title>Chave da API (token)</mat-card-title></mat-card-header>
          <mat-card-content>
            <p class="muted">Crie em <a href="https://console.anthropic.com/settings/keys" target="_blank" rel="noopener">console.anthropic.com → API Keys</a>.
              Os créditos são comprados em <a href="https://console.anthropic.com/settings/billing" target="_blank" rel="noopener">Plans &amp; Billing</a>.
              A chave é validada antes de salvar, fica só no servidor e nunca é exibida de novo.</p>
            <mat-form-field class="cheio">
              <mat-label>{{ p.chave.configurada ? 'Trocar a chave' : 'Chave (sk-ant-...)' }}</mat-label>
              <input matInput [type]="mostrar() ? 'text' : 'password'" autocomplete="off" [(ngModel)]="novaChave" (keyup.enter)="salvar()" />
              <button matSuffix mat-icon-button (click)="mostrar.set(!mostrar())" [matTooltip]="mostrar() ? 'Ocultar' : 'Mostrar'"><mat-icon>{{ mostrar() ? 'visibility_off' : 'visibility' }}</mat-icon></button>
            </mat-form-field>
            <div class="botoes">
              <button mat-flat-button (click)="salvar()" [disabled]="salvando() || !novaChave.trim()"><mat-icon>key</mat-icon> Validar e salvar</button>
              @if (p.chave.origem === 'tela') { <button mat-button (click)="remover()"><mat-icon>delete</mat-icon> Remover chave</button> }
            </div>
            @if (erro()) { <div class="alerta erro"><mat-icon>error</mat-icon><span>{{ erro() }}</span></div> }
          </mat-card-content>
        </mat-card>

        <!-- Modelo -->
        <mat-card appearance="outlined">
          <mat-card-header><mat-card-title>Modelo de IA</mat-card-title></mat-card-header>
          <mat-card-content>
            <mat-button-toggle-group [value]="p.chave.modelo" (change)="trocarModelo($event.value)" class="modelos" aria-label="Modelo de IA">
              @for (m of p.modelos; track m.id) { <mat-button-toggle [value]="m.id">{{ m.nome }}</mat-button-toggle> }
            </mat-button-toggle-group>
            @for (m of p.modelos; track m.id) {
              @if (m.id === p.chave.modelo) {
                <p class="muted">{{ m.descricao }} · US$ {{ m.usdEntradaMTok }} / US$ {{ m.usdSaidaMTok }} por milhão de tokens (entrada / saída) + US$ 0,01 por busca na web.</p>
              }
            }
            <p class="muted">Uma pesquisa de preços de uma cidade costuma usar de 5 a 8 buscas na web. O resultado fica guardado por 20 dias no banco de pesquisas: repetir a cidade, ou calcular uma cidade vizinha a até 40 km, não gasta créditos. O que passa de 20 dias é apagado sozinho.</p>
          </mat-card-content>
        </mat-card>
      </div>

      <!-- Uso -->
      <mat-card appearance="outlined">
        <mat-card-header><mat-card-title>Uso de créditos de IA</mat-card-title><mat-card-subtitle>Custo estimado pela tabela de preços da Anthropic (o valor oficial aparece no console da Anthropic)</mat-card-subtitle></mat-card-header>
        <mat-card-content>
          <div class="kpis">
            <div><span>Este mês</span><strong>{{ p.mes.custoUsd | currency: 'USD': 'symbol': '1.2-2' }}</strong><small>{{ p.mes.chamadas }} chamada(s)</small></div>
            <div><span>Total</span><strong>{{ p.total.custoUsd | currency: 'USD': 'symbol': '1.2-2' }}</strong><small>{{ p.total.sucessos }} ok · {{ p.total.falhas }} com falha</small></div>
            <div><span>Buscas na web</span><strong>{{ p.total.buscasWeb | number }}</strong><small>US$ 0,01 cada</small></div>
            <div><span>Tokens</span><strong>{{ (p.total.tokensEntrada + p.total.tokensSaida) | number }}</strong><small>{{ p.total.tokensEntrada | number }} entrada · {{ p.total.tokensSaida | number }} saída</small></div>
          </div>
          @if (p.ultimoErro) {
            <div class="alerta aviso"><mat-icon>warning</mat-icon><span>Último erro ({{ p.ultimoErroEm | date: 'dd/MM HH:mm' }}): {{ p.ultimoErro }}</span></div>
          }
          @if (p.ultimas.length) {
            <div class="tabela-rolagem">
              <table class="dados">
                <thead><tr><th>Data</th><th>Tipo</th><th>Descrição</th><th>Modelo</th><th class="num">Buscas</th><th class="num">Tokens</th><th class="num">Custo</th><th>Situação</th></tr></thead>
                <tbody>
                  @for (u of p.ultimas; track u.id) {
                    <tr>
                      <td>{{ u.data | date: 'dd/MM/yyyy HH:mm' }}</td><td>{{ u.tipo }}</td><td>{{ u.descricao }}</td><td>{{ nomeModelo(p, u.modelo) }}</td>
                      <td class="num">{{ u.buscasWeb }}</td><td class="num">{{ (u.tokensEntrada + u.tokensSaida) | number }}</td>
                      <td class="num">{{ u.custoUsd | currency: 'USD': 'symbol': '1.4-4' }}</td>
                      <td class="quebra">@if (u.sucesso) { <span class="ok-txt">OK</span> } @else { <span class="erro-txt" [matTooltip]="u.erro || ''">Falha</span> }</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <p class="muted">Nenhuma chamada registrada ainda.</p>
          }
        </mat-card-content>
      </mat-card>
    } @else {
      <mat-progress-bar mode="indeterminate" />
    }
  `,
  styles: `
    .status { display: flex; align-items: center; gap: 16px; padding: 20px 24px; border-radius: 14px; margin: 8px 0 16px; flex-wrap: wrap;
      > mat-icon { font-size: 36px; width: 36px; height: 36px; }
      > div { flex: 1; display: flex; flex-direction: column; gap: 4px; min-width: 260px; }
      strong { font-size: 18px; }
      &.ok { background: #dff5e3; color: #0f5223; } &.ruim { background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); } }
    .grade { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 440px), 1fr)); gap: 16px; }
    .cheio { width: 100%; }
    .botoes { display: flex; gap: 8px; flex-wrap: wrap; }
    .modelos { margin-bottom: 8px; flex-wrap: wrap; }
    .kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 10px; margin-bottom: 12px;
      div { display: flex; flex-direction: column; gap: 2px; padding: 12px 14px; border-radius: 12px; background: var(--mat-sys-surface-container); }
      span, small { font-size: 12px; color: var(--mat-sys-on-surface-variant); } strong { font-size: 22px; } }
    .ok-txt { color: #146c2e; font-weight: 600; } .erro-txt { color: var(--mat-sys-error); font-weight: 600; cursor: help; }
    td.quebra { white-space: normal; }
  `,
})
export class Ia implements OnInit {
  private http = inject(HttpClient);
  private snack = inject(MatSnackBar);
  p = signal<PainelIa | null>(null);
  teste = signal<ResultadoTeste | null>(null);
  testando = signal(false);
  salvando = signal(false);
  mostrar = signal(false);
  erro = signal<string | null>(null);
  novaChave = '';

  ngOnInit() { this.carregar(); }

  carregar() {
    this.http.get<PainelIa>(API).subscribe({ next: p => this.p.set(p), error: e => this.erro.set(mensagemErro(e)) });
  }

  salvar() {
    if (!this.novaChave.trim()) return;
    this.erro.set(null);
    this.salvando.set(true);
    this.http.put<StatusChave>(`${API}/chave`, { chave: this.novaChave }).subscribe({
      next: () => {
        this.salvando.set(false);
        this.novaChave = '';
        this.mostrar.set(false);
        this.snack.open('Chave validada e salva. Testando créditos…', 'OK', { duration: 3000 });
        this.carregar();
        this.testar();
      },
      error: e => { this.salvando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  remover() {
    if (!confirm('Remover a chave da pesquisa online? O cálculo otimizado passará a usar os valores padrão ou da planilha.')) return;
    this.http.delete(`${API}/chave`).subscribe(() => { this.teste.set(null); this.carregar(); });
  }

  trocarModelo(modelo: string) {
    this.http.put(`${API}/modelo`, { modelo }).subscribe({
      next: () => { this.snack.open('Modelo atualizado.', 'OK', { duration: 2500 }); this.carregar(); },
      error: e => this.snack.open(mensagemErro(e), 'OK', { duration: 4000 }),
    });
  }

  testar() {
    this.testando.set(true);
    this.http.post<ResultadoTeste>(`${API}/testar`, {}).subscribe({
      next: t => { this.testando.set(false); this.teste.set(t); this.carregar(); },
      error: e => { this.testando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  nomeModelo(p: PainelIa, id: string) { return p.modelos.find(m => m.id === id)?.nome ?? id; }
}
