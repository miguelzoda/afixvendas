import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { mensagemErro } from '../../core/api.service';
import { ComprasService } from '../../core/compras.service';
import { StatusAppDespesasDto } from '../../core/compras.models';
import { CrmService } from '../../core/crm.service';
import { ResultadoTesteCrmDto, StatusCrmConfigDto } from '../../core/crm.models';

interface McpClienteDto {
  clientId: string;
  clientName: string;
  redirectUris: string[];
  criadoEm: string;
}

interface McpStatusAdminDto {
  clientesRegistrados: number;
  sessoesRefreshAtivas: number;
  clientes: McpClienteDto[];
}

@Component({
  selector: 'app-parametros-integracoes',
  imports: [
    FormsModule,
    DatePipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
  ],
  template: `
    <div class="grade-int">
      <!-- AfixCRM -->
      <mat-card appearance="outlined">
        <mat-card-header>
          <mat-card-title>AfixCRM · API REST</mat-card-title>
          <mat-card-subtitle>Envio direto de propostas e registro de notas (120 leituras / 30 escritas por min)</mat-card-subtitle>
        </mat-card-header>
        <mat-card-content>
          @if (crm(); as c) {
            <div class="alerta" [class.ok]="c.configurada" [class.aviso]="!c.configurada" style="margin-bottom: 12px;">
              <mat-icon>{{ c.configurada ? 'cloud_done' : 'cloud_off' }}</mat-icon>
              <span>
                @if (c.configurada) {
                  Token configurado (…{{ c.finalToken }}) · Ambiente ativo:
                  <strong>{{ c.ambiente === 'producao' ? 'PRODUÇÃO' : 'TESTES (X-Ambiente: teste)' }}</strong>
                  @if (c.atualizadaEm) { · {{ c.atualizadaEm | date:'dd/MM/yyyy HH:mm' }} }
                } @else {
                  Token do AfixCRM não configurado. Gere em Configurações → Dados do usuário → API token no AfixCRM.
                }
              </span>
            </div>

            <div class="col-form">
              <mat-form-field appearance="outline">
                <mat-label>Base URL do AfixCRM</mat-label>
                <input matInput [(ngModel)]="baseUrlEdit" />
              </mat-form-field>

              <mat-form-field appearance="outline">
                <mat-label>Ambiente</mat-label>
                <mat-select [(ngModel)]="ambienteEdit">
                  <mat-option value="teste">Banco de Testes (Recomendado — X-Ambiente: teste)</mat-option>
                  <mat-option value="producao">Produção (grava propostas reais)</mat-option>
                </mat-select>
              </mat-form-field>

              @if (ambienteEdit === 'producao') {
                <div class="alerta erro" style="margin-bottom: 8px;">
                  <mat-icon>warning</mat-icon>
                  <span>Atenção: o token do banco de testes não funciona na produção e vice-versa.</span>
                </div>
              }

              <mat-form-field appearance="outline">
                <mat-label>{{ c.configurada ? 'Trocar API Token (X-Api-Key)' : 'API Token (X-Api-Key)' }}</mat-label>
                <input matInput type="password" autocomplete="off" [(ngModel)]="tokenEdit" />
              </mat-form-field>
            </div>

            <div class="acoes">
              <button mat-flat-button color="primary" type="button" class="btn-primario" (click)="salvarCrm()" [disabled]="salvando()">
                <mat-icon>save</mat-icon> Salvar AfixCRM
              </button>
              <button mat-stroked-button type="button" (click)="testarCrm()" [disabled]="!c.configurada || testandoCrm()">
                <mat-icon>bolt</mat-icon> {{ testandoCrm() ? 'Testando…' : 'Testar conexão' }}
              </button>
              @if (c.configurada) {
                <button mat-button type="button" (click)="removerTokenCrm()">
                  <mat-icon>delete</mat-icon> Remover token
                </button>
              }
            </div>

            @if (testeCrm(); as tc) {
              <div class="alerta" [class.ok]="tc.ok" [class.erro]="!tc.ok" style="margin-top: 12px;">
                <mat-icon>{{ tc.ok ? 'check_circle' : 'error' }}</mat-icon>
                <span>{{ tc.mensagem }} ({{ tc.latenciaMs }} ms)</span>
              </div>
            }
          }
        </mat-card-content>
      </mat-card>

      <!-- App AFIX Despesas -->
      <mat-card appearance="outlined">
        <mat-card-header>
          <mat-card-title>
            App AFIX Despesas (afixotk001 · Somente Leitura)
            @if (!appStatus()?.configurada) {
              <span class="pill pill-neutro" style="margin-left: 8px; vertical-align: middle;">Em breve</span>
            }
          </mat-card-title>
          <mat-card-subtitle>Leitura de TBLDES001, TBLDES010 (CDDESPESA = 6 KM) e TBLDES007</mat-card-subtitle>
        </mat-card-header>
        <mat-card-content>
          @if (appStatus(); as app) {
            <div class="alerta" [class.ok]="app.configurada" [class.info]="!app.configurada" style="margin-bottom: 12px;">
              <mat-icon>{{ app.configurada ? 'storage' : 'info' }}</mat-icon>
              <span>
                @if (app.configurada) {
                  Conexão somente-leitura ativa ({{ app.origem }}).
                } @else {
                  Recurso desabilitado no momento (implementação futura). Quando ativado no servidor/IIS, permitirá importar automaticamente as despesas lançadas pelos técnicos no app mobile. A Central de Compras já funciona normalmente com lançamentos diretos.
                }
              </span>
            </div>
            <button mat-stroked-button type="button" (click)="testarApp()" [disabled]="!app.configurada || testandoApp()">
              <mat-icon>sync_alt</mat-icon> {{ app.configurada ? (testandoApp() ? 'Testando SQL…' : 'Testar leitura SQL') : 'Integração futura (desabilitada)' }}
            </button>
            @if (testeApp(); as ta) {
              <div class="alerta" [class.ok]="ta.ok" [class.erro]="!ta.ok" style="margin-top: 12px;">
                <mat-icon>{{ ta.ok ? 'check_circle' : 'error' }}</mat-icon>
                <span>{{ ta.mensagem }}</span>
              </div>
            }
          }
        </mat-card-content>
      </mat-card>

      <!-- Servidor MCP (Claude & ChatGPT) -->
      <mat-card appearance="outlined">
        <mat-card-header>
          <mat-card-title>Servidor MCP (/mcp · Claude &amp; ChatGPT)</mat-card-title>
          <mat-card-subtitle>OAuth 2.1 + PKCE S256 + Dynamic Client Registration (HTTPS público no IIS)</mat-card-subtitle>
        </mat-card-header>
        <mat-card-content>
          <div class="alerta info" style="margin-bottom: 12px;">
            <mat-icon>hub</mat-icon>
            <span class="mcp-url-linha">
              URL do conector: <code class="url-code">{{ mcpUrl }}</code>
              <button mat-button type="button" (click)="copiarMcpUrl()">Copiar URL</button>
            </span>
          </div>

          @if (mcp(); as m) {
            <p class="muted">
              Clientes registrados (DCR): <strong>{{ m.clientesRegistrados }}</strong> ·
              Sessões refresh ativas: <strong>{{ m.sessoesRefreshAtivas }}</strong>
            </p>
            @if (m.clientes.length > 0) {
              <ul class="lista-mcp">
                @for (cli of m.clientes; track cli.clientId) {
                  <li><strong>{{ cli.clientName }}</strong> · <code>{{ cli.clientId }}</code></li>
                }
              </ul>
            }
          }

          <button mat-stroked-button color="warn" type="button" (click)="revogarSessoesMcp()" [disabled]="revogandoMcp()">
            <mat-icon>logout</mat-icon> {{ revogandoMcp() ? 'Revogando…' : 'Revogar todas as sessões MCP' }}
          </button>
        </mat-card-content>
      </mat-card>
    </div>
  `,
  styles: `
    .grade-int { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 420px), 1fr)); gap: 16px; }
    .col-form { display: grid; grid-template-columns: 1fr; gap: 10px; margin-top: 10px; }
    .col-form mat-form-field { width: 100%; min-width: 0; }
    .acoes { display: flex; gap: 8px; flex-wrap: wrap; }
    .lista-mcp { margin: 8px 0 12px; padding-left: 18px; font-size: 0.86rem; }
    .mcp-url-linha { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; min-width: 0; }
    .url-code { overflow-wrap: anywhere; font-family: var(--font-mono); font-size: 0.8rem; }
  `,
})
export class ParametrosIntegracoesTab implements OnInit {
  private readonly crmSvc = inject(CrmService);
  private readonly comprasSvc = inject(ComprasService);
  private readonly http = inject(HttpClient);
  private readonly snack = inject(MatSnackBar);

  readonly crm = signal<StatusCrmConfigDto | null>(null);
  readonly appStatus = signal<StatusAppDespesasDto | null>(null);
  readonly mcp = signal<McpStatusAdminDto | null>(null);
  readonly testeCrm = signal<ResultadoTesteCrmDto | null>(null);
  readonly testeApp = signal<{ ok: boolean; mensagem: string } | null>(null);

  readonly salvando = signal(false);
  readonly testandoCrm = signal(false);
  readonly testandoApp = signal(false);
  readonly revogandoMcp = signal(false);

  readonly mcpUrl = typeof window !== 'undefined' ? `${window.location.origin}/mcp` : '/mcp';

  baseUrlEdit = 'https://sistemas.afixcode.com.br/afixcrm-api';
  ambienteEdit: 'teste' | 'producao' = 'teste';
  tokenEdit = '';

  ngOnInit(): void {
    void this.carregar();
  }

  async carregar(): Promise<void> {
    const [resCrm, resApp, resMcp] = await Promise.allSettled([
      this.crmSvc.obterConfig(),
      this.comprasSvc.statusAppDespesas(),
      firstValueFrom(this.http.get<McpStatusAdminDto>('/api/v1/mcp/admin/status')),
    ]);

    if (resCrm.status === 'fulfilled') {
      this.crm.set(resCrm.value);
      this.baseUrlEdit = resCrm.value.baseUrl;
      this.ambienteEdit = resCrm.value.ambiente;
    } else {
      this.snack.open(mensagemErro(resCrm.reason), 'OK', { duration: 4000 });
    }

    if (resApp.status === 'fulfilled') {
      this.appStatus.set(resApp.value);
    }

    if (resMcp.status === 'fulfilled') {
      this.mcp.set(resMcp.value);
    }
  }

  async salvarCrm(): Promise<void> {
    this.salvando.set(true);
    try {
      const res = await this.crmSvc.salvarConfig({
        baseUrl: this.baseUrlEdit,
        ambiente: this.ambienteEdit,
        token: this.tokenEdit.trim() || null,
      });
      this.crm.set(res);
      this.tokenEdit = '';
      this.snack.open('Configuração AfixCRM salva.', 'OK', { duration: 3000 });
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    } finally {
      this.salvando.set(false);
    }
  }

  async removerTokenCrm(): Promise<void> {
    if (!confirm('Remover o token do AfixCRM?')) return;
    try {
      const res = await this.crmSvc.removerToken();
      this.crm.set(res);
      this.testeCrm.set(null);
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    }
  }

  async testarCrm(): Promise<void> {
    this.testandoCrm.set(true);
    try {
      this.testeCrm.set(await this.crmSvc.testarConexao());
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    } finally {
      this.testandoCrm.set(false);
    }
  }

  async testarApp(): Promise<void> {
    this.testandoApp.set(true);
    try {
      this.testeApp.set(await this.comprasSvc.testarAppDespesas());
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    } finally {
      this.testandoApp.set(false);
    }
  }

  copiarMcpUrl(): void {
    void navigator.clipboard.writeText(this.mcpUrl).then(() => {
      this.snack.open('URL /mcp copiada!', 'OK', { duration: 2200 });
    });
  }

  async revogarSessoesMcp(): Promise<void> {
    if (!confirm('Revogar todas as sessões OAuth MCP ativas? Claude e ChatGPT precisarão autenticar novamente.')) return;
    this.revogandoMcp.set(true);
    try {
      const res = await firstValueFrom(this.http.post<{ mensagem: string }>('/api/v1/mcp/admin/revogar-sessoes', {}));
      this.snack.open(res.mensagem, 'OK', { duration: 3000 });
      await this.carregar();
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 4000 });
    } finally {
      this.revogandoMcp.set(false);
    }
  }
}
