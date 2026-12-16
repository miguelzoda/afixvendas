import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatSnackBar } from '@angular/material/snack-bar';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/api.service';
import { ComprasService } from '../../core/compras.service';
import { LogisticaService } from '../../core/logistica.service';
import { RequisicaoCompraLogisticaDto } from '../../core/logistica.models';
import {
  CategoriaCompra,
  CriarLancamentoCompraRequest,
  CriarProjetoCompraRequest,
  DashboardComprasDto,
  HistoricoClienteComprasDto,
  OrigemLancamentoCompra,
  ProjetoCompraDetalheDto,
  ProjetoCompraResumoDto,
  StatusProjetoCompra,
} from '../../core/compras.models';

export interface GrupoClienteCompras {
  chave: string;
  nome: string;
  cnpj: string | null;
  projetos: ProjetoCompraResumoDto[];
  totalOrcado: number;
  totalRealizado: number;
  saldoGlobal: number;
  qtdEstouro: number;
}

export interface BarraMensalSvg {
  rotuloMes: string;
  compras: number;
  appTecnicos: number;
  total: number;
  x: number;
  barW: number;
  yApp: number;
  hApp: number;
  yCompras: number;
  hCompras: number;
}

@Component({
  selector: 'app-compras',
  imports: [
    FormsModule,
    RouterLink,
    DatePipe,
    DecimalPipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressBarModule,
    MatTooltipModule,
  ],
  templateUrl: './compras.html',
  styleUrl: './compras.scss',
})
export class ComprasPage implements OnInit {
  private readonly svc = inject(ComprasService);
  private readonly logisticaSvc = inject(LogisticaService);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);
  readonly auth = inject(AuthService);

  readonly abaAtiva = signal<'projetos' | 'analise'>('projetos');
  readonly projetoAberto = signal(false);
  readonly modoCentral = signal<'kanban' | 'clientes'>('kanban');

  readonly projetos = signal<ProjetoCompraResumoDto[]>([]);
  readonly detalhe = signal<ProjetoCompraDetalheDto | null>(null);
  readonly historicoCliente = signal<HistoricoClienteComprasDto | null>(null);
  readonly dashboard = signal<DashboardComprasDto | null>(null);
  readonly requisicoesLogistica = signal<RequisicaoCompraLogisticaDto[]>([]);
  readonly requisicaoEmAtendimentoId = signal<string | null>(null);

  readonly carregando = signal(false);
  readonly carregandoHistorico = signal(false);
  readonly carregandoDashboard = signal(false);
  readonly salvando = signal(false);
  readonly sincronizando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);

  readonly buscaCentral = signal('');
  filtroStatus: StatusProjetoCompra | '' = '';
  readonly filtroCategoria = signal<CategoriaCompra | ''>('');
  readonly filtroOrigem = signal<OrigemLancamentoCompra | ''>('');

  dashStatus: StatusProjetoCompra | '' = '';
  dashCliente = '';
  dashMeses: number | null = null;

  exibirNovoProjeto = signal(false);
  exibirLancamento = signal(false);
  exibirConfigProjeto = signal(false);
  novoProjeto: CriarProjetoCompraRequest = this.criarProjetoPadrao();

  codigoProjetoEdit = '';
  statusEdit: StatusProjetoCompra = 'Aberto';

  lancamento: CriarLancamentoCompraRequest = this.criarLancamentoPadrao();
  readonly lancamentoCategoria = signal<CategoriaCompra>('Hospedagem');
  readonly lancamentoValor = signal<number>(0);

  readonly projetosFiltrados = computed(() => {
    const termo = this.buscaCentral().trim().toLowerCase();
    const lista = this.projetos();
    if (!termo) return lista;
    return lista.filter(p =>
      p.titulo.toLowerCase().includes(termo) ||
      p.clienteNome.toLowerCase().includes(termo) ||
      (p.clienteCnpj ?? '').toLowerCase().includes(termo) ||
      (p.codigoProjeto ?? '').toLowerCase().includes(termo),
    );
  });

  readonly kanbanAbertos = computed(() =>
    this.projetosFiltrados().filter(p => p.status === 'Aberto'),
  );

  readonly kanbanExecucao = computed(() =>
    this.projetosFiltrados().filter(p => p.status === 'EmExecucao'),
  );

  readonly kanbanEncerrados = computed(() =>
    this.projetosFiltrados().filter(p => p.status === 'Encerrado'),
  );

  readonly qtdEstouros = computed(() =>
    this.projetos().filter(p => p.saldoGlobal < 0).length,
  );

  readonly clientesAgrupados = computed<GrupoClienteCompras[]>(() => {
    const mapa = new Map<string, GrupoClienteCompras>();
    for (const p of this.projetosFiltrados()) {
      const cnpjLimpo = (p.clienteCnpj ?? '').replace(/\D/g, '');
      const nomeNorm = p.clienteNome.trim().toLowerCase();
      const chave = cnpjLimpo.length === 14 ? `cnpj:${cnpjLimpo}` : `nome:${nomeNorm}`;
      const atual = mapa.get(chave);
      if (atual) {
        atual.projetos.push(p);
        atual.totalOrcado += p.totalOrcado;
        atual.totalRealizado += p.totalRealizado;
        atual.saldoGlobal += p.saldoGlobal;
        if (p.saldoGlobal < 0) atual.qtdEstouro++;
        if (!atual.cnpj && p.clienteCnpj) atual.cnpj = p.clienteCnpj;
      } else {
        mapa.set(chave, {
          chave,
          nome: p.clienteNome,
          cnpj: p.clienteCnpj ?? null,
          projetos: [p],
          totalOrcado: p.totalOrcado,
          totalRealizado: p.totalRealizado,
          saldoGlobal: p.saldoGlobal,
          qtdEstouro: p.saldoGlobal < 0 ? 1 : 0,
        });
      }
    }
    return Array.from(mapa.values()).sort((a, b) => b.totalOrcado - a.totalOrcado);
  });

  readonly estouroPrevisto = computed(() => {
    const det = this.detalhe();
    const cat = this.lancamentoCategoria();
    const val = Number(this.lancamentoValor()) || 0;
    if (!det || val <= 0) return null;
    const caixa = det.caixinhas.find(c => c.categoria === cat);
    if (!caixa) return null;
    const apos = caixa.realizadoTotal + val;
    if (apos <= caixa.orcado) return null;
    return {
      rotulo: caixa.rotulo,
      orcado: caixa.orcado,
      apos,
      excesso: apos - caixa.orcado,
    };
  });

  readonly lancamentosFiltrados = computed(() => {
    const det = this.detalhe();
    const cat = this.filtroCategoria();
    const orig = this.filtroOrigem();
    if (!det) return [];
    return det.lancamentos.filter(l => {
      if (cat && l.categoria !== cat) return false;
      if (orig && l.origem !== orig) return false;
      return true;
    });
  });

  readonly donutOrigem = computed(() => {
    const d = this.dashboard();
    const compras = d?.realizadoCompras ?? 0;
    const app = d?.realizadoAppTecnicos ?? 0;
    const total = compras + app;
    const circ = 2 * Math.PI * 52; // 326.7256
    if (total <= 0) {
      return {
        total: 0,
        comprasPct: 0,
        appPct: 0,
        dashCompras: `0 ${circ}`,
        dashApp: `0 ${circ}`,
        offsetApp: 0,
        circ,
      };
    }
    const lenCompras = (compras / total) * circ;
    const lenApp = (app / total) * circ;
    return {
      total,
      comprasPct: Math.round((compras / total) * 1000) / 10,
      appPct: Math.round((app / total) * 1000) / 10,
      dashCompras: `${lenCompras.toFixed(2)} ${circ.toFixed(2)}`,
      dashApp: `${lenApp.toFixed(2)} ${circ.toFixed(2)}`,
      offsetApp: -lenCompras,
      circ,
    };
  });

  readonly barrasMensaisSvg = computed<BarraMensalSvg[]>(() => {
    const lista = this.dashboard()?.evolucaoMensal ?? [];
    if (lista.length === 0) return [];
    const maxTotal = Math.max(...lista.map(m => m.total), 1);
    const chartW = 520;
    const chartH = 148;
    const step = chartW / lista.length;
    const barW = Math.min(34, Math.max(14, step * 0.56));

    return lista.map((m, i) => {
      const hTotal = (m.total / maxTotal) * chartH;
      const hApp = m.total > 0 ? (m.appTecnicos / m.total) * hTotal : 0;
      const hCompras = Math.max(0, hTotal - hApp);
      const x = 10 + i * step + (step - barW) / 2;
      const yCompras = 16 + (chartH - hCompras);
      const yApp = yCompras - hApp;
      return {
        rotuloMes: m.rotuloMes,
        compras: m.compras,
        appTecnicos: m.appTecnicos,
        total: m.total,
        x,
        barW,
        yApp,
        hApp,
        yCompras,
        hCompras,
      };
    });
  });

  readonly maxCategoriaBi = computed(() => {
    const cats = this.dashboard()?.porCategoria ?? [];
    return Math.max(...cats.map(c => Math.max(c.orcado, c.realizadoTotal)), 1);
  });

  readonly maxDesvioProjeto = computed(() => {
    const projs = this.dashboard()?.desempenhoProjetos ?? [];
    return Math.max(...projs.map(p => Math.abs(p.saldo)), 1);
  });

  readonly maxTecnicoApp = computed(() => {
    const tecs = this.dashboard()?.porTecnicoApp ?? [];
    return Math.max(...tecs.map(t => t.total), 1);
  });

  ngOnInit(): void {
    void this.carregarProjetos();
    void this.carregarRequisicoesLogistica();
  }

  trocarAba(aba: 'projetos' | 'analise'): void {
    this.abaAtiva.set(aba);
    if (aba === 'analise') {
      void this.carregarDashboard();
    }
  }

  abrirProjetoEmCompras(id: string): void {
    this.abaAtiva.set('projetos');
    this.projetoAberto.set(true);
    void this.selecionarProjeto(id);
  }

  voltarParaProjetos(): void {
    this.projetoAberto.set(false);
    this.exibirLancamento.set(false);
    this.exibirConfigProjeto.set(false);
    this.requisicaoEmAtendimentoId.set(null);
  }

  fecharLancamento(): void {
    this.exibirLancamento.set(false);
    this.requisicaoEmAtendimentoId.set(null);
  }

  async carregarRequisicoesLogistica(): Promise<void> {
    try {
      this.requisicoesLogistica.set(
        await this.logisticaSvc.listarRequisicoes({ status: 'EnviadaCompras' }),
      );
    } catch {
      this.requisicoesLogistica.set([]);
    }
  }

  async atenderRequisicaoLogistica(r: RequisicaoCompraLogisticaDto): Promise<void> {
    if (!r.projetoCompraId) return;
    this.requisicaoEmAtendimentoId.set(r.id);
    this.lancamento = {
      categoria: r.categoria,
      dataDespesa: (r.dataNecessidade || new Date().toISOString()).slice(0, 10),
      descricao: r.descricao,
      fornecedor: '',
      valor: r.valorEstimado,
      numeroNfOuRecibo: '',
      observacao: r.observacao ?? `Solicitação da Logística (${r.cidadeUf})`,
      justificativaEstouro: '',
    };
    this.lancamentoCategoria.set(r.categoria);
    this.lancamentoValor.set(r.valorEstimado);
    this.abaAtiva.set('projetos');
    this.projetoAberto.set(true);
    await this.selecionarProjeto(r.projetoCompraId);
    this.exibirLancamento.set(true);
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  async enviarProjetoParaLogistica(projetoId: string): Promise<void> {
    this.erro.set(null);
    this.salvando.set(true);
    try {
      const res = await this.logisticaSvc.importarVenda({
        projetoCompraId: projetoId,
        modoSequencial: true,
      });
      this.feedback.set(res.mensagem);
      const ref = this.snack.open(res.mensagem, 'Abrir Logística', { duration: 4500 });
      ref.onAction().subscribe(() => {
        void this.router.navigate(['/logistica']);
      });
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async carregarProjetos(selecionarId?: string): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const lista = await this.svc.listarProjetos('', this.filtroStatus);
      this.projetos.set(lista);
      const alvo = selecionarId ?? this.detalhe()?.resumo.id ?? lista[0]?.id;
      if (alvo && lista.some(p => p.id === alvo)) {
        await this.selecionarProjeto(alvo);
      } else if (lista.length === 0) {
        this.detalhe.set(null);
        this.historicoCliente.set(null);
      }
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  async selecionarProjeto(id: string): Promise<void> {
    this.erro.set(null);
    try {
      const det = await this.svc.obterProjeto(id);
      this.detalhe.set(det);
      this.codigoProjetoEdit = det.resumo.codigoProjeto ?? '';
      this.statusEdit = det.resumo.status;
      void this.carregarHistoricoCliente(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async carregarHistoricoCliente(projetoId: string): Promise<void> {
    this.carregandoHistorico.set(true);
    try {
      this.historicoCliente.set(await this.svc.obterHistoricoCliente(projetoId));
    } catch {
      this.historicoCliente.set(null);
    } finally {
      this.carregandoHistorico.set(false);
    }
  }

  async carregarDashboard(): Promise<void> {
    this.carregandoDashboard.set(true);
    this.erro.set(null);
    try {
      this.dashboard.set(
        await this.svc.obterDashboard({
          status: this.dashStatus,
          cliente: this.dashCliente,
          meses: this.dashMeses,
        }),
      );
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregandoDashboard.set(false);
    }
  }

  async moverStatusProjeto(p: ProjetoCompraResumoDto, novoStatus: StatusProjetoCompra, ev: Event): Promise<void> {
    ev.stopPropagation();
    this.erro.set(null);
    this.salvando.set(true);
    try {
      await this.svc.atualizarProjeto(p.id, { status: novoStatus });
      this.snack.open(`"${p.titulo}" movido para ${this.formatarStatus(novoStatus)}.`, 'OK', { duration: 2500 });
      await this.carregarProjetos(p.id);
      if (this.dashboard()) void this.carregarDashboard();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async criarNovoProjeto(): Promise<void> {
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const criado = await this.svc.criarProjeto(this.novoProjeto);
      this.novoProjeto = this.criarProjetoPadrao();
      this.exibirNovoProjeto.set(false);
      this.feedback.set(`Projeto "${criado.resumo.titulo}" criado com caixinhas congeladas.`);
      await this.carregarProjetos(criado.resumo.id);
      this.abaAtiva.set('projetos');
      this.projetoAberto.set(true);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async salvarCabecalhoProjeto(): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const att = await this.svc.atualizarProjeto(id, {
        codigoProjeto: this.codigoProjetoEdit,
        status: this.statusEdit,
      });
      this.detalhe.set(att);
      this.feedback.set('Dados do projeto atualizados.');
      await this.carregarProjetos(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async lancarRapido(): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const idsAntes = new Set((this.detalhe()?.lancamentos ?? []).map(l => l.id));
      const att = await this.svc.lancarDespesa(id, this.lancamento);
      this.detalhe.set(att);
      const reqLogId = this.requisicaoEmAtendimentoId();
      if (reqLogId) {
        this.requisicaoEmAtendimentoId.set(null);
        const novoLancId = att.lancamentos.find(l => !idsAntes.has(l.id))?.id ?? att.lancamentos[0]?.id ?? null;
        await this.logisticaSvc.atualizarStatusRequisicao(reqLogId, 'Comprada', novoLancId);
        await this.carregarRequisicoesLogistica();
      }
      this.lancamento = this.criarLancamentoPadrao(this.lancamento.categoria);
      this.lancamentoCategoria.set(this.lancamento.categoria);
      this.lancamentoValor.set(0);
      this.exibirLancamento.set(false);
      this.feedback.set('Despesa lançada na caixinha.');
      this.snack.open('Despesa lançada na caixinha.', 'OK', { duration: 3000 });
      await this.carregarProjetos(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async excluirLancamento(lancamentoId: string): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id || !confirm('Excluir este lançamento?')) return;
    this.erro.set(null);
    try {
      const att = await this.svc.excluirLancamento(id, lancamentoId);
      this.detalhe.set(att);
      await this.carregarProjetos(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async sincronizarApp(): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.sincronizando.set(true);
    try {
      const res = await this.svc.sincronizarApp(id);
      if (res.projeto) this.detalhe.set(res.projeto);
      if (res.conectado) {
        this.feedback.set(res.mensagem);
        await this.carregarProjetos(id);
      } else {
        this.erro.set(res.mensagem);
      }
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.sincronizando.set(false);
    }
  }

  totalOrcadoColuna(lista: ProjetoCompraResumoDto[]): number {
    return lista.reduce((s, p) => s + p.totalOrcado, 0);
  }

  abrirLancamentoPara(cat?: CategoriaCompra): void {
    if (cat) {
      this.lancamento.categoria = cat;
      this.lancamentoCategoria.set(cat);
    }
    this.exibirLancamento.set(true);
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  iconeCategoria(cat: CategoriaCompra): string {
    const mapa: Record<CategoriaCompra, string> = {
      Aereo: 'flight',
      Hospedagem: 'hotel',
      VeiculoCombustivel: 'directions_car',
      Alimentacao: 'restaurant',
      PlacasInsumos: 'qr_code_2',
      Outros: 'receipt_long',
    };
    return mapa[cat] ?? 'receipt_long';
  }

  corStatus(status: StatusProjetoCompra): string {
    const mapa: Record<StatusProjetoCompra, string> = {
      Aberto: 'ok',
      EmExecucao: 'info',
      Encerrado: 'idle',
    };
    return mapa[status] ?? 'idle';
  }

  formatarStatus(status: StatusProjetoCompra): string {
    const mapa: Record<StatusProjetoCompra, string> = {
      Aberto: 'Aberto',
      EmExecucao: 'Em Execução',
      Encerrado: 'Encerrado',
    };
    return mapa[status] ?? status;
  }

  private criarProjetoPadrao(): CriarProjetoCompraRequest {
    return {
      titulo: '',
      clienteNome: '',
      clienteCnpj: '',
      codigoProjeto: '',
      budgetAereo: 0,
      budgetHospedagem: 0,
      budgetVeiculoCombustivel: 0,
      budgetAlimentacao: 0,
      budgetPlacasInsumos: 0,
      budgetOutros: 0,
    };
  }

  private criarLancamentoPadrao(cat: CategoriaCompra = 'Hospedagem'): CriarLancamentoCompraRequest {
    return {
      categoria: cat,
      dataDespesa: new Date().toISOString().slice(0, 10),
      descricao: '',
      fornecedor: '',
      valor: 0,
      numeroNfOuRecibo: '',
      observacao: '',
      justificativaEstouro: '',
    };
  }
}
