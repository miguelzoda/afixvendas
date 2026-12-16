import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatTabsModule } from '@angular/material/tabs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { mensagemErro } from '../../core/api.service';
import { ServicosService } from '../../core/servicos.service';
import { OrcamentoServicoResumoDto } from '../../core/servicos.models';
import { InventarioService } from '../../core/inventario.service';
import { InventarioResumo } from '../../core/inventario.models';

interface GrupoAno {
  ano: number;
  itens: OrcamentoServicoResumoDto[];
}

interface GrupoCliente {
  chave: string;
  nome: string;
  cnpj?: string | null;
  setorId: number;
  totalCotacoes: number;
  ultimoValor: number;
  anos: GrupoAno[];
}

@Component({
  selector: 'app-historico',
  imports: [
    FormsModule,
    RouterLink,
    CurrencyPipe,
    DatePipe,
    MatCardModule,
    MatTabsModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatTooltipModule,
    MatProgressBarModule,
  ],
  template: `
    <div class="page-header">
      <div>
        <div class="page-eyebrow">Comercial · Histórico</div>
        <div class="page-title-row">
          <h1>Clientes &amp; Histórico</h1>
        </div>
        <p class="page-sub">Cotações organizadas por cliente e ano, com vínculo direto à cotação de despesas.</p>
      </div>
      <div class="page-actions">
        <a mat-flat-button color="primary" class="btn-primario link-limpo" routerLink="/">
          <mat-icon>add</mat-icon> Novo Orçamento
        </a>
      </div>
    </div>

    <mat-tab-group mat-stretch-tabs="false" animationDuration="0ms">
      <!-- ABA 1: ATIVO IMOBILIZADO -->
      <mat-tab label="Ativo Imobilizado">
        <div class="aba-corpo">
          <div class="g12" style="margin-bottom: 14px;">
            <mat-form-field appearance="outline" class="c-6">
              <mat-label>Buscar cliente, CNPJ ou título</mat-label>
              <input matInput [ngModel]="buscaServicos()" (ngModelChange)="buscaServicos.set($event)" />
              @if (buscaServicos()) {
                <button matSuffix mat-icon-button type="button" (click)="buscaServicos.set('')" aria-label="Limpar busca">
                  <mat-icon>close</mat-icon>
                </button>
              }
            </mat-form-field>

            <mat-form-field appearance="outline" class="c-3">
              <mat-label>Ano</mat-label>
              <mat-select [ngModel]="filtroAno()" (ngModelChange)="filtroAno.set($event)">
                <mat-option [value]="0">Todos os anos</mat-option>
                @for (ano of anosDisponiveis(); track ano) {
                  <mat-option [value]="ano">{{ ano }}</mat-option>
                }
              </mat-select>
            </mat-form-field>

            <mat-form-field appearance="outline" class="c-3">
              <mat-label>Status</mat-label>
              <mat-select [ngModel]="filtroStatus()" (ngModelChange)="filtroStatus.set($event)">
                <mat-option value="">Todos</mat-option>
                <mat-option value="Rascunho">Rascunho</mat-option>
                <mat-option value="AguardandoAprovacao">Aguardando Aprovação</mat-option>
                <mat-option value="Aprovado">Aprovado</mat-option>
                <mat-option value="EnviadoCompras">Enviado p/ Compras</mat-option>
              </mat-select>
            </mat-form-field>
          </div>

          @if (carregandoServicos()) {
            <mat-progress-bar mode="indeterminate" style="margin-bottom: 12px;" />
          }

          @for (cli of clientesAgrupados(); track cli.chave) {
            <mat-card class="cliente-card" appearance="outlined">
              <div class="cliente-topo">
                <div class="cliente-ident">
                  <h2>{{ cli.nome }}</h2>
                  <p class="muted">
                    @if (cli.cnpj) { <span class="mono">{{ cli.cnpj }}</span> · }
                    <span>{{ cli.totalCotacoes }} cotação(ões)</span> ·
                    <span>Última: <strong class="num">{{ cli.ultimoValor | currency: 'BRL' }}</strong></span>
                  </p>
                </div>
                <button mat-stroked-button type="button" (click)="novaCotacaoCliente(cli)">
                  <mat-icon>add</mat-icon> Nova cotação
                </button>
              </div>

              @for (gAno of cli.anos; track gAno.ano) {
                <div class="ano-bloco">
                  <div class="ano-titulo">
                    <span class="ano-pill">{{ gAno.ano }}</span>
                    <small class="muted">{{ gAno.itens.length }} registro(s)</small>
                  </div>
                  <div class="tabela-rolagem">
                    <table class="dados tabela-historico">
                      <thead>
                        <tr>
                          <th>Título &amp; Rev.</th>
                          <th>Setor</th>
                          <th class="num">Serviços</th>
                          <th class="num">Viagem / Despesas</th>
                          <th class="num">Total Proposta</th>
                          <th>Status</th>
                          <th>Atualizado</th>
                          <th class="direita">Ações</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (s of gAno.itens; track s.id) {
                          <tr>
                            <td class="col-titulo">
                              <a [routerLink]="['/servicos', s.id]" class="link-orc">{{ s.titulo }}</a>
                              <span class="badge-rev">Rev. {{ s.revisao }}</span>
                            </td>
                            <td class="col-setor">{{ s.setorNome }}</td>
                            <td class="num">{{ s.totalServicos | currency: 'BRL' }}</td>
                            <td class="num">
                              @if (s.unidadesViagem > 0) {
                                <div class="viagem-celula">
                                  <span>{{ s.unidadesViagem }} loc. · {{ s.totalViagem | currency: 'BRL' }}</span>
                                  <a
                                    [routerLink]="['/servicos', s.id]"
                                    [queryParams]="{ aba: 'viagem' }"
                                    class="link-viagem"
                                    matTooltip="Abrir viagem e mapa desta cotação"
                                  >
                                    Ver Viagem
                                  </a>
                                </div>
                              } @else {
                                <span class="muted">—</span>
                              }
                            </td>
                            <td class="num"><strong>{{ s.totalProposta | currency: 'BRL' }}</strong></td>
                            <td>
                              <span class="pill" [class]="classeStatus(s.status)">
                                {{ formatarStatus(s.status) }}
                              </span>
                            </td>
                            <td>{{ s.atualizadoEm | date: 'dd/MM/yy HH:mm' }}</td>
                            <td class="direita acoes-celula">
                              <a mat-icon-button class="btn-acao-tab" [routerLink]="['/servicos', s.id]" matTooltip="Abrir orçamento" aria-label="Abrir orçamento">
                                <mat-icon>open_in_new</mat-icon>
                              </a>
                              <button mat-icon-button class="btn-acao-tab" type="button" (click)="duplicarServico(s)" matTooltip="Nova revisão" aria-label="Nova revisão">
                                <mat-icon>content_copy</mat-icon>
                              </button>
                              <button mat-icon-button class="btn-acao-tab" color="warn" type="button" (click)="excluirServico(s)" matTooltip="Excluir" aria-label="Excluir">
                                <mat-icon>delete</mat-icon>
                              </button>
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                </div>
              }
            </mat-card>
          } @empty {
            @if (!carregandoServicos()) {
              <mat-card appearance="outlined" class="vazio-card">
                <p class="muted">Nenhum orçamento encontrado para os filtros aplicados.</p>
              </mat-card>
            }
          }
        </div>
      </mat-tab>

      <!-- ABA 2: ESTOQUE (SKUS) -->
      <mat-tab label="Estoque (SKUs)">
        <div class="aba-corpo">
          <mat-card appearance="outlined" class="card-pad">
            <div class="section-header">
              <div>
                <h2>Orçamentos de Estoque (SKUs)</h2>
                <p class="muted">Clique no ícone para reabrir o dimensionamento salvo na tela de Estoque.</p>
              </div>
              <a mat-stroked-button class="link-limpo" routerLink="/inventario">
                <mat-icon>inventory_2</mat-icon> Novo Estoque
              </a>
            </div>
            <div class="tabela-rolagem">
              @if (inventarios().length) {
                <table class="dados">
                  <thead>
                    <tr>
                      <th>Data</th>
                      <th>Título / Cliente</th>
                      <th class="num">SKUs</th>
                      <th class="num">Dias</th>
                      <th class="num">Equipe</th>
                      <th class="num">Preço Cliente</th>
                      <th class="direita">Ações</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (inv of inventarios(); track inv.id) {
                      <tr>
                        <td>{{ inv.criadoEm | date: 'dd/MM/yyyy HH:mm' }}</td>
                        <td>
                          <strong>{{ inv.titulo }}</strong>
                          @if (inv.cliente) { <div class="muted">{{ inv.cliente }}</div> }
                        </td>
                        <td class="num">{{ inv.skus }}</td>
                        <td class="num">{{ inv.dias }}</td>
                        <td class="num">{{ inv.inventariantes }}</td>
                        <td class="num"><strong>{{ inv.precoCliente | currency: 'BRL' }}</strong></td>
                        <td class="direita acoes-celula">
                          <a mat-icon-button routerLink="/inventario" [queryParams]="{ id: inv.id }" matTooltip="Abrir no Estoque" aria-label="Abrir no Estoque">
                            <mat-icon>open_in_new</mat-icon>
                          </a>
                          <button mat-icon-button color="warn" type="button" (click)="excluirInventario(inv)" matTooltip="Excluir" aria-label="Excluir">
                            <mat-icon>delete</mat-icon>
                          </button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              } @else {
                <p class="muted" style="padding: 12px 0;">Nenhum orçamento de Estoque (SKUs) salvo ainda.</p>
              }
            </div>
          </mat-card>
        </div>
      </mat-tab>
    </mat-tab-group>
  `,
  styles: [`
    .aba-corpo { padding-top: 14px; }
    .filtros-grid { max-width: 880px; }
    .cliente-card { padding: 18px !important; margin-bottom: 16px; }
    .cliente-topo {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 12px;
      flex-wrap: wrap;
      padding-bottom: 12px;
      border-bottom: 1px solid var(--border-subtle, #d6dce5);
    }
    .cliente-ident h2 { margin: 0 0 4px; font-size: 1.05rem; }
    .ano-bloco { margin-top: 14px; }
    .ano-titulo { display: flex; align-items: center; gap: 8px; margin-bottom: 8px; }
    .ano-pill {
      display: inline-block;
      padding: 2px 10px;
      border-radius: var(--radius-full, 999px);
      background: var(--navy-700, #002449);
      color: var(--text-inverse, #ffffff);
      font-family: var(--font-mono);
      font-weight: 700;
      font-size: 0.78rem;
    }
    .link-orc {
      font-weight: 600;
      color: var(--navy-700, #002449);
      text-decoration: none;
      margin-right: 6px;
    }
    .link-orc:hover { text-decoration: underline; }
    .badge-rev {
      display: inline-block;
      padding: 1px 7px;
      border-radius: var(--radius-full, 999px);
      background: var(--navy-50, #e8edf3);
      color: var(--navy-700, #002449);
      font-size: 0.72rem;
      font-weight: 600;
    }
    .viagem-celula {
      display: inline-flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 3px;
    }
    .tabela-historico th,
    .tabela-historico td {
      padding: 7px 6px !important;
      font-size: 12px;
    }
    .tabela-historico .col-titulo {
      white-space: normal;
      min-width: 120px;
      max-width: 185px;
      line-height: 1.3;
    }
    .tabela-historico .col-setor {
      white-space: normal;
      min-width: 95px;
      max-width: 135px;
      line-height: 1.3;
    }
    .btn-acao-tab {
      width: 32px !important;
      height: 32px !important;
      padding: 4px !important;
      display: inline-flex !important;
      align-items: center;
      justify-content: center;
    }
    .btn-acao-tab mat-icon {
      font-size: 18px;
      width: 18px;
      height: 18px;
    }
    .link-viagem {
      font-family: var(--font-body);
      font-size: 0.72rem;
      font-weight: 600;
      color: var(--text-link, #0b3a66);
      background: var(--cyan-50, #eefcff);
      border: 1px solid var(--cyan-100, #d6f7ff);
      border-radius: var(--radius-full, 999px);
      padding: 1px 8px;
      text-decoration: none;
      white-space: nowrap;
      line-height: 1.35;
    }
    .link-viagem:hover {
      background: var(--cyan-100, #d6f7ff);
      color: var(--navy-700, #002449);
    }
    .acoes-celula { white-space: nowrap; }
    .vazio-card { padding: 24px !important; text-align: center; }
  `],
})
export class Historico implements OnInit {
  private readonly servicosSvc = inject(ServicosService);
  private readonly inventarioSvc = inject(InventarioService);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);

  readonly servicos = signal<OrcamentoServicoResumoDto[]>([]);
  readonly inventarios = signal<InventarioResumo[]>([]);
  readonly carregandoServicos = signal(false);

  readonly buscaServicos = signal('');
  readonly filtroAno = signal<number>(0);
  readonly filtroStatus = signal<string>('');

  readonly anosDisponiveis = computed(() => {
    const set = new Set<number>();
    for (const s of this.servicos()) {
      set.add(s.anoReferencia || new Date(s.criadoEm).getFullYear());
    }
    return Array.from(set).sort((a, b) => b - a);
  });

  readonly clientesAgrupados = computed<GrupoCliente[]>(() => {
    const termo = this.buscaServicos().trim().toLowerCase();
    const anoFiltro = this.filtroAno();
    const statusFiltro = this.filtroStatus();

    const filtrados = this.servicos().filter(s => {
      if (anoFiltro > 0 && (s.anoReferencia || new Date(s.criadoEm).getFullYear()) !== anoFiltro) return false;
      if (statusFiltro && s.status !== statusFiltro) return false;
      if (termo) {
        const texto = `${s.clienteNome ?? ''} ${s.clienteCnpj ?? ''} ${s.titulo}`.toLowerCase();
        if (!texto.includes(termo)) return false;
      }
      return true;
    });

    const porCliente = new Map<string, OrcamentoServicoResumoDto[]>();
    for (const s of filtrados) {
      const cnpjLimpo = (s.clienteCnpj ?? '').replace(/\D/g, '');
      const chave = cnpjLimpo || (s.clienteNome ?? s.titulo).trim().toLowerCase() || 'sem-cliente';
      const arr = porCliente.get(chave) ?? [];
      arr.push(s);
      porCliente.set(chave, arr);
    }

    const grupos: GrupoCliente[] = [];
    for (const [chave, lista] of porCliente.entries()) {
      const ordenados = [...lista].sort((a, b) => b.atualizadoEm.localeCompare(a.atualizadoEm));
      const primeiro = ordenados[0];

      const porAno = new Map<number, OrcamentoServicoResumoDto[]>();
      for (const item of ordenados) {
        const ano = item.anoReferencia || new Date(item.criadoEm).getFullYear();
        const arr = porAno.get(ano) ?? [];
        arr.push(item);
        porAno.set(ano, arr);
      }

      const anos: GrupoAno[] = Array.from(porAno.entries())
        .sort((a, b) => b[0] - a[0])
        .map(([ano, itens]) => ({ ano, itens }));

      grupos.push({
        chave,
        nome: primeiro.clienteNome?.trim() || primeiro.titulo,
        cnpj: primeiro.clienteCnpj,
        setorId: primeiro.setorId,
        totalCotacoes: ordenados.length,
        ultimoValor: primeiro.totalProposta,
        anos,
      });
    }

    return grupos.sort((a, b) => a.nome.localeCompare(b.nome));
  });

  ngOnInit(): void {
    void this.carregarServicos();
    this.carregarInventarios();
  }

  carregarInventarios(): void {
    this.inventarioSvc.listar().subscribe({
      next: lista => this.inventarios.set(lista),
      error: () => this.inventarios.set([]),
    });
  }

  async carregarServicos(): Promise<void> {
    this.carregandoServicos.set(true);
    try {
      this.servicos.set(await this.servicosSvc.listarOrcamentos());
    } catch {
      this.servicos.set([]);
      this.snack.open('Erro ao carregar orçamentos de Ativo Imobilizado.', 'Fechar', { duration: 3500 });
    } finally {
      this.carregandoServicos.set(false);
    }
  }

  novaCotacaoCliente(cli: GrupoCliente): void {
    void this.router.navigate(['/'], {
      queryParams: {
        cliente: cli.nome,
        cnpj: cli.cnpj || undefined,
        setor: cli.setorId,
      },
    });
  }

  async duplicarServico(s: OrcamentoServicoResumoDto): Promise<void> {
    try {
      const nova = await this.servicosSvc.duplicarRevisao(s.id);
      this.snack.open(`Revisão ${nova.resumo.revisao} criada.`, 'OK', { duration: 2500 });
      void this.router.navigate(['/servicos', nova.resumo.id]);
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'Fechar', { duration: 4000 });
    }
  }

  async excluirServico(s: OrcamentoServicoResumoDto): Promise<void> {
    if (!confirm(`Excluir o orçamento "${s.titulo}" (Rev. ${s.revisao})?`)) return;
    try {
      await this.servicosSvc.excluirOrcamento(s.id);
      this.snack.open('Orçamento excluído.', 'OK', { duration: 2500 });
      await this.carregarServicos();
    } catch (e: unknown) {
      this.snack.open(mensagemErro(e), 'Fechar', { duration: 4000 });
    }
  }

  excluirInventario(inv: InventarioResumo): void {
    if (!confirm(`Excluir o orçamento de estoque "${inv.titulo}"?`)) return;
    this.inventarioSvc.excluir(inv.id).subscribe({
      next: () => {
        this.snack.open('Orçamento de estoque excluído.', 'OK', { duration: 2500 });
        this.carregarInventarios();
      },
      error: (e: unknown) => this.snack.open(mensagemErro(e), 'Fechar', { duration: 4000 }),
    });
  }

  classeStatus(status: string): string {
    switch (status) {
      case 'Aprovado':
        return 'pill-ok';
      case 'AguardandoAprovacao':
        return 'pill-aviso';
      case 'EnviadoCompras':
        return 'pill-info';
      default:
        return 'pill-neutro';
    }
  }

  formatarStatus(status: string): string {
    const mapa: Record<string, string> = {
      Rascunho: 'Rascunho',
      AguardandoAprovacao: 'Aguardando Aprovação',
      Aprovado: 'Aprovado',
      EnviadoCompras: 'Enviado p/ Compras',
    };
    return mapa[status] ?? status;
  }
}
