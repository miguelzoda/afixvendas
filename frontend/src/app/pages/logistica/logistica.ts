import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatSnackBar } from '@angular/material/snack-bar';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/api.service';
import { CategoriaCompra } from '../../core/compras.models';
import { LogisticaService } from '../../core/logistica.service';
import { ViagemV2Service } from '../../core/viagem-v2.service';
import { MunicipioBuscaDto } from '../../core/viagem-v2.models';
import { MapaLogisticaComponent } from '../../shared/mapa-logistica';
import {
  AlocacaoLogisticaDto,
  CriarRequisicaoLogisticaRequest,
  DashboardLogisticaDto,
  RequisicaoCompraLogisticaDto,
  SalvarAlocacaoLogisticaRequest,
  SalvarTecnicoLogisticaRequest,
  StatusAlocacaoLogistica,
  StatusRequisicaoLogistica,
  TecnicoCapacidadeDto,
  VendaDisponivelLogisticaDto,
} from '../../core/logistica.models';

export interface BarraGanttLogistica {
  alocacao: AlocacaoLogisticaDto;
  leftPct: number;
  widthPct: number;
  inicioCurto: string;
  fimCurto: string;
  diasDuracao: number;
}

export interface LinhaGanttTecnico {
  tecnico: TecnicoCapacidadeDto;
  barras: BarraGanttLogistica[];
}

@Component({
  selector: 'app-logistica',
  imports: [
    FormsModule,
    DatePipe,
    DecimalPipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatProgressBarModule,
    MatTooltipModule,
    MapaLogisticaComponent,
  ],
  templateUrl: './logistica.html',
  styleUrl: './logistica.scss',
})
export class LogisticaPage implements OnInit {
  private readonly svc = inject(LogisticaService);
  private readonly viagemSvc = inject(ViagemV2Service);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);
  readonly auth = inject(AuthService);

  readonly abaAtiva = signal<'bi' | 'cronograma' | 'equipe' | 'compras'>('bi');
  readonly modoGantt = signal<'tecnicos' | 'projetos'>('projetos');

  readonly dashboard = signal<DashboardLogisticaDto | null>(null);
  readonly equipe = signal<TecnicoCapacidadeDto[]>([]);
  readonly alocacoes = signal<AlocacaoLogisticaDto[]>([]);
  readonly requisicoes = signal<RequisicaoCompraLogisticaDto[]>([]);

  readonly carregando = signal(false);
  readonly salvando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);

  // Filtros BI & Equipe
  horizonteDias = 30;
  filtroUf = '';
  filtroStatusBi: StatusAlocacaoLogistica | '' = '';
  buscaEquipe = signal('');
  filtroSituacaoEquipe = signal<'Todos' | 'Em Campo' | 'Disponível'>('Todos');
  readonly filtroStatusReq = signal<StatusRequisicaoLogistica | ''>('');
  readonly filtroStatusAloc = signal<StatusAlocacaoLogistica | ''>('');
  readonly offsetSemanasGantt = signal(0);

  // Drawers de criação/edição
  readonly exibirFormTecnico = signal(false);
  readonly editandoTecnicoId = signal<string | null>(null);
  formTecnico: SalvarTecnicoLogisticaRequest = this.tecnicoPadrao();

  readonly exibirFormAlocacao = signal(false);
  readonly editandoAlocacaoId = signal<string | null>(null);
  formAlocacao: SalvarAlocacaoLogisticaRequest = this.alocacaoPadrao();
  termoCidade = '';
  readonly buscaCidade = signal<MunicipioBuscaDto[]>([]);

  // Realocação rápida no cronograma
  readonly alocacaoEmRealoque = signal<AlocacaoLogisticaDto | null>(null);
  realoqueInicio = '';
  realoqueFim = '';
  realoqueStatus: StatusAlocacaoLogistica = 'Planejado';
  realoqueTecnicosIds: string[] = [];

  // Solicitação para Compras
  readonly exibirFormRequisicao = signal(false);
  formRequisicao: CriarRequisicaoLogisticaRequest = this.requisicaoPadrao();

  // Importar Venda Fechada
  readonly exibirImportarVenda = signal(false);
  readonly carregandoVendas = signal(false);
  readonly vendasDisponiveis = signal<VendaDisponivelLogisticaDto[]>([]);
  importInicio = '';
  importSequencial = true;

  readonly tecnicosEmCampoIds = computed(() => {
    const ids = new Set<string>();
    for (const t of this.equipe()) {
      if (t.situacaoHoje === 'Em Campo') ids.add(t.id);
    }
    return ids;
  });

  readonly equipeFiltrada = computed(() => {
    const termo = this.buscaEquipe().trim().toLowerCase();
    const sit = this.filtroSituacaoEquipe();
    return this.equipe().filter(t => {
      if (sit !== 'Todos' && t.situacaoHoje !== sit) return false;
      if (!termo) return true;
      return (
        t.nome.toLowerCase().includes(termo) ||
        t.cargo.toLowerCase().includes(termo) ||
        t.especialidade.toLowerCase().includes(termo) ||
        (t.projetoAtual ?? '').toLowerCase().includes(termo)
      );
    });
  });

  readonly requisicoesFiltradas = computed(() => {
    const st = this.filtroStatusReq();
    return this.requisicoes().filter(r => !st || r.status === st);
  });

  readonly alocacoesFiltradas = computed(() => {
    const st = this.filtroStatusAloc();
    return this.alocacoes().filter(a => !st || a.status === st);
  });

  readonly janelaGantt = computed(() => {
    const hoje = new Date();
    const base = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate());
    const deslocDias = this.offsetSemanasGantt() * 7;
    const inicio = new Date(base.getFullYear(), base.getMonth(), base.getDate() - 7 + deslocDias);
    const totalDias = 42; // 6 semanas: -7d até +35d a partir da janela selecionada
    const fim = new Date(inicio.getFullYear(), inicio.getMonth(), inicio.getDate() + totalDias - 1);
    const hojePct = (((base.getTime() - inicio.getTime()) / 86_400_000) / totalDias) * 100;
    const mostrarLinhaHoje = hojePct >= 0 && hojePct <= 100;

    const semanas: Array<{ rotulo: string; leftPct: number; widthPct: number }> = [];
    for (let s = 0; s < 6; s++) {
      const d = new Date(inicio.getFullYear(), inicio.getMonth(), inicio.getDate() + s * 7);
      const dd = String(d.getDate()).padStart(2, '0');
      const mm = String(d.getMonth() + 1).padStart(2, '0');
      semanas.push({
        rotulo: `Sem ${s + 1} · ${dd}/${mm}`,
        leftPct: ((s * 7) / totalDias) * 100,
        widthPct: (7 / totalDias) * 100,
      });
    }

    return { inicio, fim, totalDias, hojePct, mostrarLinhaHoje, semanas };
  });

  readonly barrasGanttProjetos = computed<BarraGanttLogistica[]>(() => {
    const { inicio, totalDias } = this.janelaGantt();
    const lista = this.alocacoes().filter(a => a.status !== 'Cancelado');
    return lista
      .map(a => this.calcularBarraGantt(a, inicio, totalDias))
      .filter((b): b is BarraGanttLogistica => b !== null);
  });

  readonly linhasGanttTecnicos = computed<LinhaGanttTecnico[]>(() => {
    const { inicio, totalDias } = this.janelaGantt();
    const alocs = this.alocacoes().filter(a => a.status !== 'Cancelado');
    return this.equipe()
      .filter(t => t.ativo)
      .map(t => {
        const minhas = alocs.filter(a => a.membros.some(m => m.tecnicoId === t.id));
        const barras = minhas
          .map(a => this.calcularBarraGantt(a, inicio, totalDias))
          .filter((b): b is BarraGanttLogistica => b !== null);
        return { tecnico: t, barras };
      });
  });

  readonly maxAtividadeDias = computed(() => {
    const lista = this.dashboard()?.porAtividade ?? [];
    return Math.max(...lista.map(a => a.diasEquipe), 1);
  });

  readonly maxUfProjetos = computed(() => {
    const lista = this.dashboard()?.porUf ?? [];
    return Math.max(...lista.map(u => u.projetos), 1);
  });

  ngOnInit(): void {
    void this.recarregarTudo();
  }

  async recarregarTudo(): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const [dash, eq, alocs, reqs] = await Promise.all([
        this.svc.obterDashboard({
          horizonteDias: this.horizonteDias,
          uf: this.filtroUf,
          status: this.filtroStatusBi,
        }),
        this.svc.listarEquipe(),
        this.svc.listarAlocacoes(),
        this.svc.listarRequisicoes(),
      ]);
      this.dashboard.set(dash);
      this.equipe.set(eq);
      this.alocacoes.set(alocs);
      this.requisicoes.set(reqs);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  async atualizarDashboard(): Promise<void> {
    this.erro.set(null);
    try {
      this.dashboard.set(
        await this.svc.obterDashboard({
          horizonteDias: this.horizonteDias,
          uf: this.filtroUf,
          status: this.filtroStatusBi,
        }),
      );
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  // ---- Técnicos ----
  abrirNovoTecnico(): void {
    this.editandoTecnicoId.set(null);
    this.formTecnico = this.tecnicoPadrao();
    this.exibirFormTecnico.set(true);
    this.exibirFormAlocacao.set(false);
    this.exibirImportarVenda.set(false);
    this.rolarTopo();
  }

  editarTecnico(t: TecnicoCapacidadeDto): void {
    this.editandoTecnicoId.set(t.id);
    this.formTecnico = {
      nome: t.nome,
      cargo: t.cargo,
      especialidade: t.especialidade,
      baseCidade: t.baseCidade,
      baseUf: t.baseUf,
      ativo: t.ativo,
      custoDiarioEstimado: t.custoDiarioEstimado,
      observacoes: t.observacoes ?? '',
    };
    this.exibirFormTecnico.set(true);
    this.exibirFormAlocacao.set(false);
    this.exibirImportarVenda.set(false);
    this.rolarTopo();
  }

  async salvarTecnico(): Promise<void> {
    this.erro.set(null);
    this.salvando.set(true);
    try {
      const id = this.editandoTecnicoId();
      if (id) {
        await this.svc.atualizarTecnico(id, this.formTecnico);
        this.snack.open('Técnico atualizado.', 'OK', { duration: 2500 });
      } else {
        await this.svc.criarTecnico(this.formTecnico);
        this.snack.open('Técnico adicionado à equipe.', 'OK', { duration: 2500 });
      }
      this.exibirFormTecnico.set(false);
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async excluirTecnico(t: TecnicoCapacidadeDto): Promise<void> {
    if (!confirm(`Remover "${t.nome}" da equipe?`)) return;
    this.erro.set(null);
    try {
      await this.svc.excluirTecnico(t.id);
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  // ---- Alocações & Realocação Rápida ----
  abrirNovaAlocacao(): void {
    this.editandoAlocacaoId.set(null);
    this.formAlocacao = this.alocacaoPadrao();
    this.termoCidade = '';
    this.buscaCidade.set([]);
    this.exibirFormAlocacao.set(true);
    this.exibirFormTecnico.set(false);
    this.exibirImportarVenda.set(false);
    this.rolarTopo();
  }

  async abrirImportarVenda(): Promise<void> {
    this.exibirFormTecnico.set(false);
    this.exibirFormAlocacao.set(false);
    const abrindo = !this.exibirImportarVenda();
    this.exibirImportarVenda.set(abrindo);
    if (!abrindo) return;
    this.rolarTopo();

    if (!this.importInicio) {
      const hoje = new Date();
      const dow = hoje.getDay();
      const delta = dow === 1 ? 0 : dow === 0 ? 1 : 8 - dow;
      const seg = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() + delta);
      this.importInicio = `${seg.getFullYear()}-${String(seg.getMonth() + 1).padStart(2, '0')}-${String(seg.getDate()).padStart(2, '0')}`;
    }

    this.carregandoVendas.set(true);
    try {
      this.vendasDisponiveis.set(await this.svc.listarVendasDisponiveis());
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregandoVendas.set(false);
    }
  }

  async importarVendaSelecionada(v: VendaDisponivelLogisticaDto): Promise<void> {
    this.erro.set(null);
    this.salvando.set(true);
    try {
      const res = await this.svc.importarVenda({
        orcamentoServicoId: v.orcamentoServicoId ?? null,
        projetoCompraId: v.projetoCompraId ?? null,
        dataInicioPrevista: this.importInicio || null,
        modoSequencial: this.importSequencial,
      });
      this.feedback.set(res.mensagem);
      this.snack.open(res.mensagem, 'OK', { duration: 3500 });
      this.exibirImportarVenda.set(false);
      this.abaAtiva.set('cronograma');
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  editarAlocacao(a: AlocacaoLogisticaDto): void {
    this.editandoAlocacaoId.set(a.id);
    this.formAlocacao = {
      tituloProjeto: a.tituloProjeto,
      clienteNome: a.clienteNome,
      codigoProjeto: a.codigoProjeto ?? '',
      atividade: a.atividade,
      cidade: a.cidade,
      uf: a.uf,
      dataInicio: a.dataInicio.slice(0, 10),
      dataFim: a.dataFim.slice(0, 10),
      status: a.status,
      observacoes: a.observacoes ?? '',
      projetoCompraId: a.projetoCompraId ?? null,
      tecnicosIds: a.membros.map(m => m.tecnicoId),
    };
    this.termoCidade = `${a.cidade}/${a.uf}`;
    this.buscaCidade.set([]);
    this.exibirFormAlocacao.set(true);
    this.exibirFormTecnico.set(false);
    this.exibirImportarVenda.set(false);
    this.rolarTopo();
  }

  async pesquisarCidade(): Promise<void> {
    if (this.termoCidade.trim().length < 2) {
      this.buscaCidade.set([]);
      return;
    }
    try {
      this.buscaCidade.set(await this.viagemSvc.buscarMunicipios(this.termoCidade.trim()));
    } catch {
      this.buscaCidade.set([]);
    }
  }

  selecionarMunicipio(m: MunicipioBuscaDto): void {
    this.formAlocacao.cidade = m.nome;
    this.formAlocacao.uf = m.uf;
    this.termoCidade = `${m.nome}/${m.uf}`;
    this.buscaCidade.set([]);
  }

  alternarTecnicoForm(tecnicoId: string): void {
    const atual = this.formAlocacao.tecnicosIds;
    if (atual.includes(tecnicoId)) {
      this.formAlocacao.tecnicosIds = atual.filter(id => id !== tecnicoId);
    } else {
      this.formAlocacao.tecnicosIds = [...atual, tecnicoId];
    }
  }

  async salvarAlocacao(): Promise<void> {
    this.erro.set(null);
    const digitado = this.termoCidade.trim();
    const atual = `${this.formAlocacao.cidade}/${this.formAlocacao.uf}`.toLowerCase();
    if (digitado && digitado.toLowerCase() !== atual) {
      const mCidadeUf = /^(.+?)\s*[/,-]\s*([A-Za-z]{2})$/.exec(digitado);
      if (mCidadeUf) {
        this.formAlocacao.cidade = mCidadeUf[1].trim();
        this.formAlocacao.uf = mCidadeUf[2].toUpperCase();
      } else if (this.buscaCidade().length > 0) {
        const primeiro = this.buscaCidade()[0];
        this.formAlocacao.cidade = primeiro.nome;
        this.formAlocacao.uf = primeiro.uf;
      }
    }
    this.salvando.set(true);
    try {
      const id = this.editandoAlocacaoId();
      if (id) {
        await this.svc.atualizarAlocacao(id, this.formAlocacao);
        this.snack.open('Alocação atualizada.', 'OK', { duration: 2500 });
      } else {
        await this.svc.criarAlocacao(this.formAlocacao);
        this.snack.open('Alocação criada no cronograma.', 'OK', { duration: 2500 });
      }
      this.exibirFormAlocacao.set(false);
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  abrirRealoqueRapido(a: AlocacaoLogisticaDto): void {
    this.alocacaoEmRealoque.set(a);
    this.realoqueInicio = a.dataInicio.slice(0, 10);
    this.realoqueFim = a.dataFim.slice(0, 10);
    this.realoqueStatus = a.status;
    this.realoqueTecnicosIds = a.membros.map(m => m.tecnicoId);
  }

  deslocarDiasRealoque(dias: number): void {
    this.realoqueInicio = this.adicionarDiasIso(this.realoqueInicio, dias);
    this.realoqueFim = this.adicionarDiasIso(this.realoqueFim, dias);
  }

  alternarTecnicoRealoque(tecnicoId: string): void {
    if (this.realoqueTecnicosIds.includes(tecnicoId)) {
      this.realoqueTecnicosIds = this.realoqueTecnicosIds.filter(id => id !== tecnicoId);
    } else {
      this.realoqueTecnicosIds = [...this.realoqueTecnicosIds, tecnicoId];
    }
  }

  async confirmarRealoque(): Promise<void> {
    const aloc = this.alocacaoEmRealoque();
    if (!aloc) return;
    this.erro.set(null);
    this.salvando.set(true);
    try {
      await this.svc.moverAlocacao(aloc.id, {
        dataInicio: this.realoqueInicio,
        dataFim: this.realoqueFim,
        status: this.realoqueStatus,
        tecnicosIds: this.realoqueTecnicosIds,
      });
      this.alocacaoEmRealoque.set(null);
      this.snack.open('Cronograma e equipe atualizados.', 'OK', { duration: 2500 });
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async excluirAlocacao(a: AlocacaoLogisticaDto): Promise<void> {
    if (!confirm(`Excluir a alocação "${a.tituloProjeto}"?`)) return;
    this.erro.set(null);
    try {
      await this.svc.excluirAlocacao(a.id);
      if (this.alocacaoEmRealoque()?.id === a.id) this.alocacaoEmRealoque.set(null);
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  // ---- Solicitações para Compras ----
  abrirNovaRequisicao(alocacaoId?: string): void {
    this.formRequisicao = this.requisicaoPadrao(alocacaoId ?? this.alocacoes()[0]?.id ?? '');
    this.exibirFormRequisicao.set(true);
    this.abaAtiva.set('compras');
  }

  async criarRequisicao(): Promise<void> {
    this.erro.set(null);
    this.salvando.set(true);
    try {
      await this.svc.criarRequisicao(this.formRequisicao);
      this.exibirFormRequisicao.set(false);
      this.snack.open('Solicitação criada.', 'OK', { duration: 2500 });
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  deslocarJanelaGantt(semanas: number): void {
    this.offsetSemanasGantt.update(v => v + semanas);
  }

  resetarJanelaGantt(): void {
    this.offsetSemanasGantt.set(0);
  }

  resolverConflito(alocacaoId: string): void {
    this.abaAtiva.set('cronograma');
    this.modoGantt.set('tecnicos');
    const aloc = this.alocacoes().find(a => a.id === alocacaoId);
    if (aloc) {
      this.abrirRealoqueRapido(aloc);
    }
  }

  async enviarRequisicaoParaCompras(r: RequisicaoCompraLogisticaDto): Promise<void> {
    this.erro.set(null);
    this.salvando.set(true);
    try {
      await this.svc.enviarParaCompras(r.id);
      this.feedback.set(`Solicitação "${r.descricao}" enviada para a Central de Compras.`);
      if (this.auth.ehCompras()) {
        const ref = this.snack.open('Enviada para Compras.', 'Abrir Compras', { duration: 4000 });
        ref.onAction().subscribe(() => {
          void this.router.navigate(['/compras']);
        });
      } else {
        this.snack.open('Enviada para Compras.', 'OK', { duration: 3000 });
      }
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  private rolarTopo(): void {
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  async excluirRequisicao(r: RequisicaoCompraLogisticaDto): Promise<void> {
    if (!confirm(`Excluir a solicitação "${r.descricao}"?`)) return;
    this.erro.set(null);
    try {
      await this.svc.excluirRequisicao(r.id);
      await this.recarregarTudo();
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  rotuloStatusAlocacao(st: StatusAlocacaoLogistica): string {
    const m: Record<StatusAlocacaoLogistica, string> = {
      Planejado: 'Planejado',
      EmCampo: 'Em Campo',
      Concluido: 'Concluído',
      Cancelado: 'Cancelado',
    };
    return m[st] ?? st;
  }

  rotuloStatusReq(st: StatusRequisicaoLogistica): string {
    const m: Record<StatusRequisicaoLogistica, string> = {
      Pendente: 'Pendente',
      EnviadaCompras: 'Enviada p/ Compras',
      Comprada: 'Comprada',
      Cancelada: 'Cancelada',
    };
    return m[st] ?? st;
  }

  private calcularBarraGantt(
    a: AlocacaoLogisticaDto,
    inicioJanela: Date,
    totalDias: number,
  ): BarraGanttLogistica | null {
    const dIni = this.parseIsoLocal(a.dataInicio);
    const dFim = this.parseIsoLocal(a.dataFim);
    if (!dIni || !dFim) return null;

    const fimJanela = new Date(
      inicioJanela.getFullYear(),
      inicioJanela.getMonth(),
      inicioJanela.getDate() + totalDias - 1,
    );
    if (dFim < inicioJanela || dIni > fimJanela) return null;

    const visIni = dIni < inicioJanela ? inicioJanela : dIni;
    const visFim = dFim > fimJanela ? fimJanela : dFim;

    const offset = Math.max(0, Math.round((visIni.getTime() - inicioJanela.getTime()) / 86_400_000));
    const durVis = Math.max(1, Math.round((visFim.getTime() - visIni.getTime()) / 86_400_000) + 1);
    const diasDuracao = Math.max(1, Math.round((dFim.getTime() - dIni.getTime()) / 86_400_000) + 1);

    return {
      alocacao: a,
      leftPct: (offset / totalDias) * 100,
      widthPct: Math.max(4, Math.min(100 - (offset / totalDias) * 100, (durVis / totalDias) * 100)),
      inicioCurto: `${String(dIni.getDate()).padStart(2, '0')}/${String(dIni.getMonth() + 1).padStart(2, '0')}`,
      fimCurto: `${String(dFim.getDate()).padStart(2, '0')}/${String(dFim.getMonth() + 1).padStart(2, '0')}`,
      diasDuracao,
    };
  }

  private parseIsoLocal(iso: string): Date | null {
    const m = /^(\d{4})-(\d{2})-(\d{2})/.exec((iso ?? '').trim());
    if (!m) return null;
    return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]));
  }

  private adicionarDiasIso(iso: string, dias: number): string {
    const dt = this.parseIsoLocal(iso) ?? new Date();
    const res = new Date(dt.getFullYear(), dt.getMonth(), dt.getDate() + dias);
    return `${res.getFullYear()}-${String(res.getMonth() + 1).padStart(2, '0')}-${String(res.getDate()).padStart(2, '0')}`;
  }

  private tecnicoPadrao(): SalvarTecnicoLogisticaRequest {
    return {
      nome: '',
      cargo: 'Técnico Pleno',
      especialidade: 'Inventário Físico',
      baseCidade: 'São Paulo',
      baseUf: 'SP',
      ativo: true,
      custoDiarioEstimado: 280,
      observacoes: '',
    };
  }

  private alocacaoPadrao(): SalvarAlocacaoLogisticaRequest {
    const hoje = new Date();
    const ini = `${hoje.getFullYear()}-${String(hoje.getMonth() + 1).padStart(2, '0')}-${String(hoje.getDate()).padStart(2, '0')}`;
    const fim = this.adicionarDiasIso(ini, 4);
    return {
      tituloProjeto: '',
      clienteNome: '',
      codigoProjeto: '',
      atividade: 'Inventário Físico',
      cidade: 'São Paulo',
      uf: 'SP',
      dataInicio: ini,
      dataFim: fim,
      status: 'Planejado',
      observacoes: '',
      projetoCompraId: null,
      tecnicosIds: [],
    };
  }

  private requisicaoPadrao(alocacaoId = ''): CriarRequisicaoLogisticaRequest {
    const hoje = new Date();
    return {
      alocacaoLogisticaId: alocacaoId,
      categoria: 'Hospedagem' as CategoriaCompra,
      descricao: '',
      quantidade: 1,
      valorEstimado: 0,
      dataNecessidade: `${hoje.getFullYear()}-${String(hoje.getMonth() + 1).padStart(2, '0')}-${String(hoje.getDate()).padStart(2, '0')}`,
      observacao: '',
    };
  }
}
