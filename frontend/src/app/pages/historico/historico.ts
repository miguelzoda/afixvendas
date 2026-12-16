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
import { ApiService, mensagemErro } from '../../core/api.service';
import { EstimativaResumo, MODOS } from '../../core/models';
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
    <div class="section-header">
      <div>
        <h1>Clientes &amp; Histórico</h1>
        <p class="muted">Cotações organizadas por cliente e ano, com viagem vinculada.</p>
      </div>
      <div class="btn-group">
        <a mat-flat-button color="primary" class="btn-primario link-limpo" routerLink="/">
          <mat-icon>add</mat-icon> Novo Orçamento
        </a>
      </div>
    </div>

    <mat-tab-group mat-stretch-tabs="false" animationDuration="0ms">
      <!-- ABA 1: ATIVO IMOBILIZADO -->
      <mat-tab label="Ativo Imobilizado">
        <div class="aba-corpo">
          <div class="linha">
            <mat-form-field class="w-lg">
              <mat-label>Buscar cliente, CNPJ ou título</mat-label>
              <input matInput [ngModel]="buscaServicos()" (ngModelChange)="buscaServicos.set($event)" />
              @if (buscaServicos()) {
                <button matSuffix mat-icon-button type="button" (click)="buscaServicos.set('')" aria-label="Limpar busca">
                  <mat-icon>close</mat-icon>
                </button>
              }
            </mat-form-field>

            <mat-form-field class="w-md">
              <mat-label>Ano</mat-label>
              <mat-select [ngModel]="filtroAno()" (ngModelChange)="filtroAno.set($event)">
                <mat-option [value]="0">Todos os anos</mat-option>
                @for (ano of anosDisponiveis(); track ano) {
                  <mat-option [value]="ano">{{ ano }}</mat-option>
                }
              </mat-select>
            </mat-form-field>

            <mat-form-field class="w-md">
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
                <div>
                  <h2>{{ cli.nome }}</h2>
                  <p class="muted">
                    @if (cli.cnpj) { <span class="mono">{{ cli.cnpj }}</span> · }
                    {{ cli.totalCotacoes }} cotação(ões) · Última: <strong class="num">{{ cli.ultimoValor | currency: 'BRL' }}</strong>
                  </p>
                </div>
                <button mat-stroked-button type="button" (click)="novaCotacaoCliente(cli)">
                  <mat-icon>add</mat-icon> Nova cotação p/ cliente
                </button>
              </div>

              @for (gAno of cli.anos; track gAno.ano) {
                <div class="ano-bloco">
                  <div class="ano-titulo">
                    <span class="ano-pill">{{ gAno.ano }}</span>
                    <small class="muted">{{ gAno.itens.length }} registro(s)</small>
                  </div>
                  <div class="tabela-rolagem">
                    <table class="dados">
                      <thead>
                        <tr>
                          <th>Título &amp; Rev.</th>
                          <th>Setor</th>
                          <th class="num">Serviços</th>
                          <th class="num">Viagem</th>
                          <th class="num">Total Proposta</th>
                          <th>Status</th>
                          <th>Atualizado</th>
                          <th></th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (s of gAno.itens; track s.id) {
                          <tr>
                            <td>
                              <a [routerLink]="['/servicos', s.id]" class="link-orc">{{ s.titulo }}</a>
                              <span class="badge-rev">Rev. {{ s.revisao }}</span>
                            </td>
                            <td>{{ s.setorNome }}</td>
                            <td class="num">{{ s.totalServicos | currency: 'BRL' }}</td>
                            <td class="num">
                              @if (s.unidadesViagem > 0) {
                                <span>{{ s.unidadesViagem }} loc. · {{ s.totalViagem | currency: 'BRL' }}</span>
                              } @else {
                                <span class="muted">—</span>
                              }
                            </td>
                            <td class="num"><strong>{{ s.totalProposta | currency: 'BRL' }}</strong></td>
                            <td>
                              <span class="badge-st" [class.ok]="s.status === 'Aprovado'" [class.pend]="s.status === 'AguardandoAprovacao'">
                                {{ formatarStatus(s.status) }}
                              </span>
                            </td>
                            <td>{{ s.atualizadoEm | date: 'dd/MM/yyyy HH:mm' }}</td>
                            <td class="direita">
                              <a mat-icon-button [routerLink]="['/servicos', s.id]" matTooltip="Abrir orçamento" aria-label="Abrir">
                                <mat-icon>open_in_new</mat-icon>
                              </a>
                              <button mat-icon-button type="button" (click)="duplicarServico(s)" matTooltip="Nova revisão" aria-label="Duplicar revisão">
                                <mat-icon>content_copy</mat-icon>
                              </button>
                              <button mat-icon-button color="warn" type="button" (click)="excluirServico(s)" matTooltip="Excluir" aria-label="Excluir">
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
          <mat-card appearance="outlined">
            <mat-card-content class="tabela-rolagem">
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
                      <th></th>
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
                        <td class="direita">
                          <a mat-icon-button routerLink="/inventario" [queryParams]="{ id: inv.id }" matTooltip="Abrir no Estoque">
                            <mat-icon>open_in_new</mat-icon>
                          </a>
                          <button mat-icon-button color="warn" type="button" (click)="excluirInventario(inv)" matTooltip="Excluir">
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
            </mat-card-content>
          </mat-card>
        </div>
      </mat-tab>

      <!-- ABA 3: LEGADO CPMS -->
      <mat-tab label="Legado CPMS">
        <div class="aba-corpo">
          <div class="linha">
            <mat-form-field class="w-lg">
              <mat-label>Buscar estimativa CPMS por título</mat-label>
              <input matInput [(ngModel)]="busca" (keyup.enter)="carregar()" />
              <button matSuffix mat-icon-button type="button" (click)="carregar()" aria-label="Buscar"><mat-icon>search</mat-icon></button>
            </mat-form-field>
          </div>

          <mat-card appearance="outlined">
            <mat-card-content class="tabela-rolagem">
              @if (itens().length) {
                <table class="dados">
                  <thead>
                    <tr>
                      <th>Data</th>
                      <th>Título</th>
                      <th>Tipo</th>
                      <th class="num">Unidades</th>
                      <th class="num">Total padrão</th>
                      <th class="num">Total otimizado</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (e of itens(); track e.id) {
                      <tr>
                        <td>{{ e.criadoEm | date: 'dd/MM/yyyy HH:mm' }}</td>
                        <td><a [routerLink]="['/estimativa', e.id]">{{ e.titulo }}</a></td>
                        <td>{{ modos[e.modo].titulo }}</td>
                        <td class="num">{{ e.qtdeUnidades }}</td>
                        <td class="num">{{ e.totalPadrao != null ? (e.totalPadrao | currency: 'BRL') : '—' }}</td>
                        <td class="num">{{ e.totalOtimizado != null ? (e.totalOtimizado | currency: 'BRL') : '—' }}</td>
                        <td class="direita">
                          <a mat-icon-button [routerLink]="['/calculo', e.modo]" [queryParams]="{ de: e.id }" matTooltip="Reabrir">
                            <mat-icon>edit</mat-icon>
                          </a>
                          <button mat-icon-button color="warn" type="button" (click)="excluir(e)" matTooltip="Excluir">
                            <mat-icon>delete</mat-icon>
                          </button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              } @else {
                <p class="muted" style="padding: 12px 0;">Nenhuma estimativa CPMS salva.</p>
              }
            </mat-card-content>
          </mat-card>
        </div>
      </mat-tab>
    </mat-tab-group>
  `,
  styles: [`
    .aba-corpo { padding-top: 14px; }
    .cliente-card { padding: 18px; margin-bottom: 16px; }
    .cliente-topo {
      display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; flex-wrap: wrap;
      padding-bottom: 12px; border-bottom: 1px solid var(--gray-200, #d6dce5);
      h2 { margin: 0 0 4px; font-size: 1.05rem; }
    }
    .ano-bloco { margin-top: 14px; }
    .ano-titulo { display: flex; align-items: center; gap: 8px; margin-bottom: 6px; }
    .ano-pill {
      display: inline-block; padding: 2px 10px; border-radius: 999px;
      background: var(--navy-700, #002449); color: #fff; font-weight: 700; font-size: 0.78rem;
    }
    .link-orc { font-weight: 600; color: var(--navy-700, #002449); text-decoration: none; margin-right: 6px; }
    .link-orc:hover { text-decoration: underline; }
    .badge-rev {
      display: inline-block; padding: 1px 7px; border-radius: 999px;
      background: var(--navy-50, #e8edf3); color: var(--navy-700, #002449);
      font-size: 0.74rem; font-weight: 600;
    }
    .badge-st { padding: 2px 8px; border-radius: 999px; font-size: 12px; background: var(--surface-sunken, #e9edf2); font-weight: 600; }
    .badge-st.ok { background: #dff5e3; color: #0f5223; }
    .badge-st.pend { background: #fff4d6; color: #5c4300; }
    .vazio-card { padding: 24px; text-align: center; }
  `],
})
export class Historico implements OnInit {
  private readonly api = inject(ApiService);
  private readonly servicosSvc = inject(ServicosService);
  private readonly inventarioSvc = inject(InventarioService);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);

  modos = MODOS;
  busca = '';
  readonly itens = signal<EstimativaResumo[]>([]);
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
    this.carregar();
    void this.carregarServicos();
    this.carregarInventarios();
  }

  carregar(): void {
    this.api.listar(this.busca.trim() || undefined).subscribe({
      next: i => this.itens.set(i),
      error: () => this.snack.open('Erro ao carregar estimativas CPMS.', 'Fechar', { duration: 3500 }),
    });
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

  excluir(e: EstimativaResumo): void {
    if (!confirm(`Excluir a estimativa "${e.titulo}"?`)) return;
    this.api.excluir(e.id).subscribe({
      next: () => {
        this.snack.open('Estimativa excluída.', 'OK', { duration: 2500 });
        this.carregar();
      },
      error: (err: unknown) => this.snack.open(mensagemErro(err), 'Fechar', { duration: 4000 }),
    });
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
