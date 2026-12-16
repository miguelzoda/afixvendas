import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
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
import { IaGeminiService } from '../../core/ia-gemini.service';
import { PainelGeminiDto, ResultadoTesteGeminiDto } from '../../core/ia-gemini.models';

@Component({
  selector: 'app-ia',
  imports: [
    FormsModule,
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonToggleModule,
    MatProgressBarModule,
    MatTooltipModule,
  ],
  template: `
    <div class="page-header">
      <div>
        <div class="page-eyebrow">Administração · IA</div>
        <div class="page-title-row">
          <h1>Config. IA · Google Gemini</h1>
        </div>
        <p class="page-sub">Cotação online de viagem e extração de escopo com teto mensal.</p>
      </div>
    </div>

    @if (erro() && !p()) {
      <div class="alerta erro" role="alert">
        <mat-icon>error</mat-icon>
        <span>{{ erro() }}</span>
        <button mat-stroked-button type="button" (click)="carregar()" style="margin-left: auto;">Tentar novamente</button>
      </div>
    }

    @if (carregando()) {
      <mat-progress-bar mode="indeterminate" style="margin-bottom: 12px;" />
    }

    @if (p(); as p) {
      <div
        class="status"
        [class.ok]="p.status.configurada && !p.status.tetoAtingido && teste()?.ok !== false"
        [class.ruim]="!p.status.configurada || p.status.tetoAtingido || teste()?.ok === false"
      >
        <mat-icon>{{
          !p.status.configurada
            ? 'key_off'
            : p.status.tetoAtingido || teste()?.ok === false
              ? 'error'
              : 'check_circle'
        }}</mat-icon>
        <div>
          @if (!p.status.configurada) {
            <strong>IA desativada</strong>
            <span>Cadastre a chave Gemini abaixo. Sem ela, o sistema funciona 100% com a tabela regional e preenchimento manual.</span>
          } @else if (p.status.tetoAtingido) {
            <strong>Teto mensal atingido (US\$ {{ p.status.gastoMesUsd | number:'1.2-2' }} / US\$ {{ p.status.tetoMensalUsd | number:'1.2-2' }})</strong>
            <span>Novas chamadas Gemini estão bloqueadas até o próximo mês ou aumento do teto abaixo.</span>
          } @else if (teste(); as t) {
            <strong>{{ t.ok ? 'Gemini pronto para usar' : 'Falha na conexão Gemini' }}</strong>
            <span>{{ t.mensagem }} <span class="muted">({{ t.latenciaMs }} ms)</span></span>
          } @else {
            <strong>Chave cadastrada — terminada em …{{ p.status.final }}</strong>
            <span>
              {{
                p.status.origem === 'tela'
                  ? 'Salva no servidor' + (p.status.atualizadaEm ? ' em ' + (p.status.atualizadaEm | date: 'dd/MM/yyyy HH:mm') : '')
                  : 'Configurada via variável de ambiente'
              }}.
            </span>
          }
        </div>
        <button mat-flat-button type="button" class="btn-primario" (click)="testar()" [disabled]="!p.status.configurada || testando()">
          <mat-icon>bolt</mat-icon> {{ testando() ? 'Testando…' : 'Testar conexão' }}
        </button>
      </div>

      @if (testando()) {
        <mat-progress-bar mode="indeterminate" />
      }

      <div class="grade">
        <mat-card appearance="outlined">
          <mat-card-header><mat-card-title>Chave da API Gemini</mat-card-title></mat-card-header>
          <mat-card-content>
            <p class="muted">
              Gere em <a href="https://aistudio.google.com/apikey" target="_blank" rel="noopener">aistudio.google.com/apikey</a>.
              A chave fica protegida no servidor e nunca é exibida novamente.
            </p>
            <mat-form-field class="cheio" appearance="outline">
              <mat-label>{{ p.status.configurada ? 'Trocar chave Gemini' : 'Chave Gemini (AIza...)' }}</mat-label>
              <input
                matInput
                [type]="mostrar() ? 'text' : 'password'"
                autocomplete="off"
                [(ngModel)]="novaChave"
                (keyup.enter)="salvarChave()"
              />
              <button
                matSuffix
                mat-icon-button
                type="button"
                (click)="mostrar.set(!mostrar())"
                [matTooltip]="mostrar() ? 'Ocultar' : 'Mostrar'"
                aria-label="Mostrar ou ocultar chave"
              >
                <mat-icon>{{ mostrar() ? 'visibility_off' : 'visibility' }}</mat-icon>
              </button>
            </mat-form-field>
            <div class="botoes">
              <button mat-flat-button type="button" class="btn-primario" (click)="salvarChave()" [disabled]="salvando() || !novaChave.trim()">
                <mat-icon>key</mat-icon> Salvar chave
              </button>
              @if (p.status.origem === 'tela') {
                <button mat-stroked-button type="button" (click)="removerChave()">
                  <mat-icon>delete</mat-icon> Remover chave
                </button>
              }
            </div>
            @if (erro()) {
              <div class="alerta erro"><mat-icon>error</mat-icon><span>{{ erro() }}</span></div>
            }
          </mat-card-content>
        </mat-card>

        <mat-card appearance="outlined">
          <mat-card-header><mat-card-title>Modelo &amp; Teto Mensal (US\$)</mat-card-title></mat-card-header>
          <mat-card-content>
            <mat-button-toggle-group
              [value]="p.status.modelo"
              (change)="trocarModelo($event.value)"
              class="modelos"
              aria-label="Modelo Gemini"
            >
              @for (m of p.modelos; track m.id) {
                <mat-button-toggle [value]="m.id">{{ m.nome }}</mat-button-toggle>
              }
            </mat-button-toggle-group>

            @for (m of p.modelos; track m.id) {
              @if (m.id === p.status.modelo) {
                <p class="muted">
                  {{ m.descricao }} · US\$ {{ m.usdEntradaMTok }} / US\$ {{ m.usdSaidaMTok }} por 1M tokens + US\$ {{ m.usdGroundingPorRequisicao }} por busca Google.
                </p>
              }
            }

            <div class="form-grid-compact linha-teto">
              <mat-form-field appearance="outline">
                <mat-label>Teto mensal (US\$)</mat-label>
                <input matInput type="number" min="0" max="1000" step="1" [(ngModel)]="tetoEditavel" />
              </mat-form-field>
              <div class="acao-teto">
                <button mat-stroked-button type="button" (click)="salvarTeto()" [disabled]="salvando()">
                  <mat-icon>savings</mat-icon> Salvar teto
                </button>
              </div>
            </div>

            <div class="barra-teto">
              <div class="barra-topo">
                <span>Consumo do mês vs. teto</span>
                <strong class="num">{{ percentualTeto() | number:'1.0-1' }}%</strong>
              </div>
              <mat-progress-bar
                mode="determinate"
                [value]="percentualTeto()"
                [color]="p.status.tetoAtingido ? 'warn' : 'primary'"
              />
            </div>

            <p class="muted" style="margin-top: 10px;">
              Economia automática: cotações de viagem ficam em cache por <strong>20 dias</strong> e cidades vizinhas até <strong>40 km</strong> reaproveitam o cache sem gastar nova chamada.
            </p>
          </mat-card-content>
        </mat-card>
      </div>

      <mat-card appearance="outlined">
        <mat-card-header>
          <mat-card-title>Consumo de IA</mat-card-title>
          <mat-card-subtitle>Estimativa baseada na tabela Gemini + Google Search Grounding</mat-card-subtitle>
        </mat-card-header>
        <mat-card-content>
          <div class="kpis">
            <div>
              <span>Este mês</span>
              <strong class="num">{{ p.mes.custoUsd | currency: 'USD': 'symbol': '1.2-2' }}</strong>
              <small>{{ p.mes.chamadas }} chamada(s) · teto US\$ {{ p.status.tetoMensalUsd | number:'1.2-2' }}</small>
            </div>
            <div>
              <span>Total acumulado</span>
              <strong class="num">{{ p.total.custoUsd | currency: 'USD': 'symbol': '1.2-2' }}</strong>
              <small>{{ p.total.sucessos }} ok · {{ p.total.falhas }} falha(s)</small>
            </div>
            <div>
              <span>Buscas Google</span>
              <strong class="num">{{ p.total.buscasWeb | number }}</strong>
              <small>Grounding em cotações</small>
            </div>
            <div>
              <span>Tokens</span>
              <strong class="num">{{ (p.total.tokensEntrada + p.total.tokensSaida) | number }}</strong>
              <small>{{ p.total.tokensEntrada | number }} entrada · {{ p.total.tokensSaida | number }} saída</small>
            </div>
          </div>

          @if (p.ultimoErro) {
            <div class="alerta aviso">
              <mat-icon>warning</mat-icon>
              <span>Último erro ({{ p.ultimoErroEm | date: 'dd/MM HH:mm' }}): {{ p.ultimoErro }}</span>
            </div>
          }

          @if (p.ultimas.length) {
            <div class="tabela-rolagem">
              <table class="dados">
                <thead>
                  <tr>
                    <th>Data</th>
                    <th>Tipo</th>
                    <th>Descrição</th>
                    <th>Modelo</th>
                    <th class="num">Buscas</th>
                    <th class="num">Tokens</th>
                    <th class="num">Custo</th>
                    <th>Situação</th>
                  </tr>
                </thead>
                <tbody>
                  @for (u of p.ultimas; track u.id) {
                    <tr>
                      <td>{{ u.data | date: 'dd/MM/yyyy HH:mm' }}</td>
                      <td>{{ u.tipo }}</td>
                      <td>{{ u.descricao }}</td>
                      <td>{{ nomeModelo(p, u.modelo) }}</td>
                      <td class="num">{{ u.buscasWeb }}</td>
                      <td class="num">{{ (u.tokensEntrada + u.tokensSaida) | number }}</td>
                      <td class="num">{{ u.custoUsd | currency: 'USD': 'symbol': '1.4-4' }}</td>
                      <td class="quebra">
                        @if (u.sucesso) {
                          <span class="pill pill-ok">OK</span>
                        } @else {
                          <span class="pill pill-erro" [matTooltip]="u.erro || ''">Falha</span>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <p class="muted">Nenhuma chamada Gemini registrada ainda.</p>
          }
        </mat-card-content>
      </mat-card>
    }
  `,
  styles: `
    .status {
      display: flex; align-items: center; gap: 16px; padding: 18px 20px; border-radius: var(--radius-md, 10px);
      margin: 8px 0 16px; flex-wrap: wrap; border: 1px solid var(--border-subtle, #d6dce5);
      > mat-icon { font-size: 32px; width: 32px; height: 32px; flex-shrink: 0; }
      > div { flex: 1; display: flex; flex-direction: column; gap: 4px; min-width: 240px; }
      strong { font-size: 16px; }
      &.ok { background: var(--state-success-bg, #e6f6ee); color: var(--state-success-fg, #146b43); border-color: #bce4ce; }
      &.ruim { background: var(--state-error-bg, #fdeaea); color: var(--state-error-fg, #a52328); border-color: #f4c7c9; }
    }
    .grade { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 420px), 1fr)); gap: 14px; margin-bottom: 14px; }
    .cheio { width: 100%; }
    .botoes { display: flex; gap: 8px; flex-wrap: wrap; }
    .modelos { margin-bottom: 8px; flex-wrap: wrap; }
    .linha-teto { margin-top: 14px; align-items: center; }
    .acao-teto { display: flex; align-items: center; min-height: 40px; }
    .barra-teto { margin-top: 4px; display: flex; flex-direction: column; gap: 6px; }
    .barra-topo { display: flex; justify-content: space-between; font-size: 12px; color: var(--text-secondary, #4c5770); }
    .kpis {
      display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 10px; margin-bottom: 12px;
      div {
        display: flex; flex-direction: column; gap: 2px; padding: 12px 14px;
        border-radius: var(--radius-md, 10px); background: var(--surface-app, #f5f7fa);
        border: 1px solid var(--border-subtle, #d6dce5);
      }
      span, small { font-size: 12px; color: var(--text-secondary, #4c5770); }
      strong { font-size: 20px; color: var(--text-primary, #131b2e); }
    }
    td.quebra { white-space: normal; }
  `,
})
export class Ia implements OnInit {
  private readonly geminiSvc = inject(IaGeminiService);
  private readonly snack = inject(MatSnackBar);

  readonly p = signal<PainelGeminiDto | null>(null);
  readonly teste = signal<ResultadoTesteGeminiDto | null>(null);
  readonly carregando = signal(true);
  readonly testando = signal(false);
  readonly salvando = signal(false);
  readonly mostrar = signal(false);
  readonly erro = signal<string | null>(null);

  novaChave = '';
  tetoEditavel = 20;

  readonly percentualTeto = computed(() => {
    const painel = this.p();
    if (!painel || painel.status.tetoMensalUsd <= 0) return 0;
    return Math.min(100, (painel.status.gastoMesUsd / painel.status.tetoMensalUsd) * 100);
  });

  ngOnInit(): void {
    void this.carregar();
  }

  async carregar(): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const painel = await this.geminiSvc.painelGemini();
      this.p.set(painel);
      this.tetoEditavel = painel.status.tetoMensalUsd;
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  async salvarChave(): Promise<void> {
    if (!this.novaChave.trim()) return;
    this.erro.set(null);
    this.salvando.set(true);
    try {
      await this.geminiSvc.configurarGemini({ chave: this.novaChave.trim() });
      this.novaChave = '';
      this.mostrar.set(false);
      this.snack.open('Chave Gemini salva. Testando conexão…', 'OK', { duration: 3000 });
      await this.carregar();
      await this.testar();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async removerChave(): Promise<void> {
    if (!confirm('Remover a chave Gemini salva no banco?')) return;
    try {
      await this.geminiSvc.removerChaveGemini();
      this.teste.set(null);
      await this.carregar();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async trocarModelo(modelo: string): Promise<void> {
    try {
      await this.geminiSvc.configurarGemini({ modelo });
      this.snack.open('Modelo Gemini atualizado.', 'OK', { duration: 2500 });
      await this.carregar();
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    }
  }

  async salvarTeto(): Promise<void> {
    this.salvando.set(true);
    try {
      await this.geminiSvc.configurarGemini({ tetoMensalUsd: Number(this.tetoEditavel) });
      this.snack.open('Teto mensal atualizado.', 'OK', { duration: 2500 });
      await this.carregar();
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    } finally {
      this.salvando.set(false);
    }
  }

  async testar(): Promise<void> {
    this.testando.set(true);
    this.erro.set(null);
    try {
      const res = await this.geminiSvc.testarGemini();
      this.teste.set(res);
      await this.carregar();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.testando.set(false);
    }
  }

  nomeModelo(p: PainelGeminiDto, id: string): string {
    return p.modelos.find(m => m.id === id)?.nome ?? id;
  }
}
