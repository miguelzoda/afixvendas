import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatTabsModule } from '@angular/material/tabs';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatMenuModule } from '@angular/material/menu';
import { MatDividerModule } from '@angular/material/divider';
import { MatSnackBar } from '@angular/material/snack-bar';
import { AuthService } from '../../core/auth.service';
import { ServicosService } from '../../core/servicos.service';
import { ViagemV2Service } from '../../core/viagem-v2.service';
import { IaGeminiService } from '../../core/ia-gemini.service';
import { CotacaoCidadeIaResultado, EscopoExtraidoIaResponse } from '../../core/ia-gemini.models';
import { ComprasService } from '../../core/compras.service';
import { LogisticaService } from '../../core/logistica.service';
import { CrmService } from '../../core/crm.service';
import {
  CrmEmpresaDto,
  CrmNegocioDto,
  CrmPublicarPropostaResponse,
  CrmReferenciasPropostaDto,
  StatusCrmPublicoDto,
} from '../../core/crm.models';
import { RelatorioViagemPdfService } from '../../core/relatorio-viagem-pdf.service';
import { MapaViagemComponent } from '../../shared/mapa-viagem';
import { MontadorPlacasComponent } from './montador-placas';
import {
  CronogramaViagem,
  ModoCronogramaViagem,
  construirCronogramaViagem,
  proximaSegundaIso,
  rotuloModalViagem,
} from './cronograma-viagem';
import {
  CalculoViagemV2Request,
  CalculoViagemV2Response,
  EstrategiaFds,
  MunicipioBuscaDto,
  UnidadeViagemV2Input,
} from '../../core/viagem-v2.models';
import {
  CalculoServicosRequest,
  CalculoServicosResponse,
  CivilSelecionadaInput,
  ItemAdicionalInput,
  OrcamentoServicoResumoDto,
  PlacaSelecionadaInput,
  SETORES_AFIXCODE,
  SnapshotReferenciasServicosDto,
} from '../../core/servicos.models';

@Component({
  selector: 'app-servicos',
  imports: [
    FormsModule,
    RouterLink,
    CurrencyPipe,
    DecimalPipe,
    MatCardModule,
    MatTabsModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatExpansionModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    MatProgressBarModule,
    MatMenuModule,
    MatDividerModule,
    MapaViagemComponent,
    MontadorPlacasComponent,
  ],
  templateUrl: './servicos.html',
  styleUrl: './servicos.scss',
})
export class ServicosPage implements OnInit {
  private readonly svc = inject(ServicosService);
  private readonly viagemSvc = inject(ViagemV2Service);
  private readonly geminiSvc = inject(IaGeminiService);
  private readonly comprasSvc = inject(ComprasService);
  private readonly logisticaSvc = inject(LogisticaService);
  private readonly crmSvc = inject(CrmService);
  private readonly pdfSvc = inject(RelatorioViagemPdfService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly snack = inject(MatSnackBar);
  readonly auth = inject(AuthService);

  readonly setores = SETORES_AFIXCODE;
  readonly referencias = signal<SnapshotReferenciasServicosDto | null>(null);
  readonly resultado = signal<CalculoServicosResponse | null>(null);
  readonly resumoSalvo = signal<OrcamentoServicoResumoDto | null>(null);
  readonly recentes = signal<OrcamentoServicoResumoDto[]>([]);
  readonly sujo = signal(false);
  readonly mostrarPainelIa = signal(false);
  readonly visitouPasso2 = signal(false);
  readonly visitouPasso3 = signal(false);
  readonly visitouPasso4 = signal(false);

  // Navegação guiada 5 passos
  abaAtiva = 0;

  // Cronograma de campo
  dataInicioViagem = proximaSegundaIso();
  modoCronograma: ModoCronogramaViagem = 'Sequencial';

  // Viagem V2 + IBGE + Mapa + Importação
  readonly viagemResultado = signal<CalculoViagemV2Response | null>(null);
  readonly calculandoViagem = signal(false);
  readonly importandoPlanilha = signal(false);
  readonly buscaCidade = signal<MunicipioBuscaDto[]>([]);
  readonly sincronizarItensComLocais = signal(true);
  private viagemSuja = false;

  // IA Gemini
  textoEscopoIa = '';
  readonly extraindoEscopoIa = signal(false);
  readonly previaEscopoIa = signal<EscopoExtraidoIaResponse | null>(null);
  readonly cotandoViagemIa = signal(false);
  readonly cotacoesIaPorChave = signal<Record<string, CotacaoCidadeIaResultado>>({});
  readonly resumoCotacaoIa = signal<string | null>(null);

  // Compras + Logística + AfixCRM
  readonly enviandoCompras = signal(false);
  readonly enviandoLogistica = signal(false);
  readonly crmStatus = signal<StatusCrmPublicoDto | null>(null);
  readonly crmEmpresas = signal<CrmEmpresaDto[]>([]);
  readonly crmNegocios = signal<CrmNegocioDto[]>([]);
  readonly crmRefs = signal<CrmReferenciasPropostaDto | null>(null);
  readonly carregandoCrm = signal(false);
  readonly publicandoCrm = signal(false);
  readonly resultadoCrm = signal<CrmPublicarPropostaResponse | null>(null);
  crmBuscaEmpresa = '';
  crmEmpresaSelecionadaId = '';
  crmDealSelecionadoId = '';
  crmModelId = '';
  crmPaymentFormId = '';
  crmCatalogoPorItem: Record<number, string> = {};
  crmGerarLink = true;
  crmRegistrarNota = true;
  crmValidadeDias = 15;

  termoCidade = '';
  novaUnidadeNome = '';
  novaUnidadeItens = 500;
  agruparPolos = true;
  estrategiaFds: EstrategiaFds = 'AutomaticoMaisBarato';
  unidadesViagem: UnidadeViagemV2Input[] = [];

  readonly carregando = signal(false);
  readonly buscandoCnpj = signal(false);
  readonly salvando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly avisoCnpj = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly copiadoCrm = signal(false);
  readonly horasEditadasCount = signal(0);

  req: CalculoServicosRequest = this.criarPadrao();
  private timerCalculo: ReturnType<typeof setTimeout> | null = null;

  async ngOnInit(): Promise<void> {
    this.carregando.set(true);
    try {
      const refs = await this.svc.referencias();
      this.referencias.set(refs);
      void this.carregarStatusCrm();
      void this.carregarRecentes();

      let primeiraCarga = true;
      this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
        const id = params.get('id');
        if (primeiraCarga) {
          primeiraCarga = false;
          void this.carregarRota(id, true);
        } else if (id !== (this.resumoSalvo()?.id ?? null)) {
          void this.carregarRota(id, false);
        }
      });
    } catch {
      this.erro.set('Não foi possível carregar os parâmetros iniciais de Serviços.');
      this.carregando.set(false);
    }
  }

  private async carregarRota(id: string | null, inicial: boolean): Promise<void> {
    if (!inicial) this.carregando.set(true);
    try {
      const qp = this.route.snapshot.queryParamMap;
      const abaSolicitada = this.resolverAbaQueryParam(qp.get('aba'));

      if (id) {
        const detalhe = await this.svc.obterOrcamento(id);
        this.resumoSalvo.set(detalhe.resumo);
        this.req = {
          ...detalhe.request,
          anoReferencia: detalhe.request.anoReferencia ?? detalhe.resumo.anoReferencia ?? new Date().getFullYear(),
          horasPorCargoOverride: detalhe.request.horasPorCargoOverride ?? {},
          placas: detalhe.request.placas ?? [],
          avaliacoesCivis: detalhe.request.avaliacoesCivis ?? [],
          itensAdicionais: detalhe.request.itensAdicionais ?? [],
        };
        this.horasEditadasCount.set(Object.keys(this.req.horasPorCargoOverride ?? {}).length);
        this.resultado.set(detalhe.response);
        if (detalhe.request.viagem) {
          this.unidadesViagem = detalhe.request.viagem.unidades.map(u => ({ ...u }));
          this.agruparPolos = detalhe.request.viagem.agruparPolos;
          this.estrategiaFds = detalhe.request.viagem.estrategiaFds;
        } else {
          this.unidadesViagem = [];
        }
        this.viagemResultado.set(detalhe.viagemResponse ?? null);
        this.sujo.set(false);
        this.visitouPasso2.set(true);
        this.visitouPasso3.set(true);
        this.visitouPasso4.set(Boolean(detalhe.viagemResponse));
        this.viagemSuja = false;
        if (abaSolicitada !== null) {
          this.abaAtiva = abaSolicitada;
          await this.aoTrocarAba(this.abaAtiva);
        }
      } else {
        this.resumoSalvo.set(null);
        this.req = this.criarPadrao();
        this.unidadesViagem = [];
        this.viagemResultado.set(null);
        this.visitouPasso2.set(false);
        this.visitouPasso3.set(false);
        this.visitouPasso4.set(false);
        const cliente = qp.get('cliente');
        const cnpj = qp.get('cnpj');
        const setor = Number(qp.get('setor'));
        const ano = Number(qp.get('ano'));
        if (cliente) this.req.razaoSocial = cliente;
        if (cnpj) this.req.cnpj = cnpj;
        if (Number.isFinite(setor) && setor >= 1 && setor <= 8) this.req.setorId = setor;
        if (Number.isFinite(ano) && ano > 2000) this.req.anoReferencia = ano;
        await this.recalcular();
        this.sujo.set(Boolean(cliente || cnpj));
        if (abaSolicitada !== null) {
          this.abaAtiva = abaSolicitada;
          await this.aoTrocarAba(this.abaAtiva);
        }
      }
    } catch {
      this.erro.set('Não foi possível carregar o orçamento.');
    } finally {
      this.carregando.set(false);
    }
  }

  async carregarRecentes(): Promise<void> {
    try {
      const lista = await this.svc.listarOrcamentos();
      this.recentes.set(lista.slice(0, 6));
    } catch {
      // silencioso
    }
  }

  abrirRecente(id: string): void {
    if (id === this.resumoSalvo()?.id) return;
    if (this.sujo() && !confirm('Existem alterações não salvas. Deseja abrir outro orçamento?')) return;
    void this.router.navigate(['/servicos', id]);
  }

  passo1Concluido(): boolean {
    return Boolean(this.req.razaoSocial?.trim() || this.req.titulo?.trim() || this.unidadesViagem.length > 0);
  }

  passo2Concluido(): boolean {
    return (this.visitouPasso2() || Boolean(this.resumoSalvo())) &&
      (this.req.qtdInventario + this.req.qtdContabil + this.req.qtdAvaliacao) > 0;
  }

  passo3Concluido(): boolean {
    return this.visitouPasso3() || Boolean(this.resumoSalvo());
  }

  passo4Concluido(): boolean {
    return Boolean(this.viagemResultado()) || (this.visitouPasso4() && this.unidadesViagem.length === 0);
  }

  passo5Concluido(): boolean {
    return Boolean(this.resumoSalvo());
  }

  progressoPercentual(): number {
    return (
      (this.passo1Concluido() ? 20 : 0) +
      (this.passo2Concluido() ? 20 : 0) +
      (this.passo3Concluido() ? 20 : 0) +
      (this.passo4Concluido() ? 20 : 0) +
      (this.passo5Concluido() ? 20 : 0)
    );
  }

  proximoPassoRotulo(): string {
    const rotulos: Record<number, string> = {
      0: 'Escopo & Placas',
      1: 'Comercial & Equipe',
      2: 'Viagem & Cronograma',
      3: 'Resumo & CRM',
    };
    return rotulos[this.abaAtiva] ?? 'Continuar';
  }

  irParaAba(indice: number): void {
    this.abaAtiva = indice;
    void this.aoTrocarAba(indice);
  }

  async aoTrocarAba(indice: number): Promise<void> {
    if (indice >= 1) this.visitouPasso2.set(true);
    if (indice >= 2) this.visitouPasso3.set(true);
    if (indice >= 3) this.visitouPasso4.set(true);
    if (indice === 3 && this.unidadesViagem.length > 0 && (!this.viagemResultado() || this.viagemSuja)) {
      await this.calcularViagem();
    }
  }

  cronogramaAtual(): CronogramaViagem | null {
    const vr = this.viagemResultado();
    if (!vr || vr.unidades.length === 0) return null;
    return construirCronogramaViagem(vr.unidades, this.dataInicioViagem, this.modoCronograma);
  }

  categoriasViagemResumo(): Array<{ rotulo: string; valor: number; pct: number; nota?: string }> {
    const r = this.viagemResultado()?.resumo;
    if (!r) return [];
    const base = Math.max(r.totalGeral, 1);
    const item = (rotulo: string, valor: number, nota?: string) => ({
      rotulo,
      valor,
      pct: Math.min(100, Math.round((valor / base) * 1000) / 10),
      nota,
    });
    return [
      item('Hospedagem', r.hospedagem),
      item('Alimentação', r.alimentacao),
      item('Aéreo', r.aereo),
      item('Veículo / Desloc.', r.veiculoEDeslocamento),
      item(
        'Locomoção Local',
        r.locomocao,
        r.locomocao === 0 ? 'Só em modal s/ carro (Uber/táxi)' : undefined,
      ),
      item(
        r.impostos > 0 ? `Outros + Imp. (${(r.aliquotaImposto * 100).toFixed(1)}%)` : 'Outros (10%)',
        r.outros + r.impostos,
      ),
    ];
  }

  totalItensUnidades(): number {
    return this.unidadesViagem.reduce((acc, u) => acc + (Number(u.qtdeItens) || 0), 0);
  }

  alternarFrente(frente: 'inv' | 'ctb' | 'aval', ativa: boolean): void {
    const base = this.totalItensUnidades() || 5000;
    if (frente === 'inv') this.req.qtdInventario = ativa ? (this.req.qtdInventario > 0 ? this.req.qtdInventario : base) : 0;
    if (frente === 'ctb') this.req.qtdContabil = ativa ? (this.req.qtdContabil > 0 ? this.req.qtdContabil : base) : 0;
    if (frente === 'aval') this.req.qtdAvaliacao = ativa ? (this.req.qtdAvaliacao > 0 ? this.req.qtdAvaliacao : base) : 0;
    this.agendarCalculo();
  }

  sincronizarItensSeAtivo(): void {
    if (!this.sincronizarItensComLocais() || this.unidadesViagem.length === 0) return;
    const total = this.totalItensUnidades();
    if (total <= 0) return;
    this.req.qtdInventario = total;
    if (this.req.qtdContabil > 0) this.req.qtdContabil = total;
    if (this.req.qtdAvaliacao > 0) this.req.qtdAvaliacao = total;
    this.agendarCalculo();
  }

  aoMudarSincronizacao(ativo: boolean): void {
    this.sincronizarItensComLocais.set(ativo);
    if (ativo) this.sincronizarItensSeAtivo();
  }

  agendarCalculo(): void {
    this.viagemSuja = true;
    this.sujo.set(true);
    if (this.timerCalculo) clearTimeout(this.timerCalculo);
    this.timerCalculo = setTimeout(() => {
      void this.recalcular();
    }, 180);
  }

  async recalcular(): Promise<void> {
    this.erro.set(null);
    try {
      const res = await this.svc.calcular(this.req);
      this.resultado.set(res);
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao calcular o orçamento.'));
    }
  }

  async consultarCnpj(): Promise<void> {
    const cnpj = (this.req.cnpj ?? '').replace(/\D/g, '');
    if (cnpj.length !== 14) {
      this.avisoCnpj.set('Informe os 14 dígitos do CNPJ.');
      return;
    }
    this.avisoCnpj.set(null);
    this.buscandoCnpj.set(true);
    try {
      const emp = await this.svc.consultarCnpj(cnpj);
      this.req.cnpj = emp.cnpj;
      this.req.razaoSocial = emp.razaoSocial;
      this.req.cnaeCodigo = emp.cnaeCodigo ?? null;
      this.req.cnaeDescricao = emp.cnaeDescricao ?? null;
      this.req.setorId = emp.setorId;
      if (!this.req.titulo) this.req.titulo = emp.nomeFantasia || emp.razaoSocial;
      this.avisoCnpj.set(
        emp.setorPorCnae
          ? `CNAE ${emp.cnaeCodigo} → Setor "${emp.setorNome}" identificado.`
          : 'CNPJ localizado. Setor padrão aplicado (ajuste se necessário).',
      );
      await this.recalcular();
    } catch {
      this.avisoCnpj.set('CNPJ não encontrado na BrasilAPI. Preencha manualmente.');
    } finally {
      this.buscandoCnpj.set(false);
    }
  }

  alterarHorasCargo(etapa: string, cargoCodigo: string, valor: number): void {
    const horas = Number.isFinite(valor) && valor >= 0 ? valor : 0;
    const atual = { ...(this.req.horasPorCargoOverride ?? {}) };
    atual[`${etapa}:${cargoCodigo}`] = horas;
    this.req.horasPorCargoOverride = atual;
    this.horasEditadasCount.set(Object.keys(atual).length);
    this.agendarCalculo();
  }

  limparHorasManuais(): void {
    this.req.horasPorCargoOverride = {};
    this.horasEditadasCount.set(0);
    void this.recalcular();
  }

  // ---- Blocos Opcionais (Montador de Placas, Civil, Extras) ----
  aoAlterarPlacas(placas: PlacaSelecionadaInput[]): void {
    this.req.placas = placas;
    this.agendarCalculo();
  }

  adicionarCivil(): void {
    const primeiro = this.referencias()?.civil[0];
    if (!primeiro) return;
    const item: CivilSelecionadaInput = {
      codigo: primeiro.codigo,
      quantidade: 1,
      escopo: 'Completa',
      distancia300a500Km: false,
      valorUnitarioOverride: null,
    };
    this.req.avaliacoesCivis = [...this.req.avaliacoesCivis, item];
    void this.recalcular();
  }

  removerCivil(idx: number): void {
    this.req.avaliacoesCivis = this.req.avaliacoesCivis.filter((_, i) => i !== idx);
    void this.recalcular();
  }

  adicionarAdicional(): void {
    const item: ItemAdicionalInput = {
      descricao: '',
      unidade: 'Serv',
      quantidade: 1,
      valorUnitario: 0,
    };
    this.req.itensAdicionais = [...this.req.itensAdicionais, item];
  }

  removerAdicional(idx: number): void {
    this.req.itensAdicionais = this.req.itensAdicionais.filter((_, i) => i !== idx);
    void this.recalcular();
  }

  // ---- Persistência & Fluxo ----
  novoOrcamento(): void {
    if (this.sujo() && !confirm('Descartar alterações não salvas e iniciar um novo orçamento?')) return;
    this.resumoSalvo.set(null);
    this.req = this.criarPadrao();
    this.horasEditadasCount.set(0);
    this.unidadesViagem = [];
    this.viagemResultado.set(null);
    this.resultadoCrm.set(null);
    this.avisoCnpj.set(null);
    this.feedback.set(null);
    this.erro.set(null);
    this.sujo.set(false);
    this.visitouPasso2.set(false);
    this.visitouPasso3.set(false);
    this.visitouPasso4.set(false);
    this.abaAtiva = 0;
    void this.router.navigate(['/']);
    void this.recalcular();
  }

  async salvar(): Promise<OrcamentoServicoResumoDto | null> {
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const payload: CalculoServicosRequest = {
        ...this.req,
        viagem: this.unidadesViagem.length > 0 ? this.montarViagemRequest() : null,
      };
      const id = this.resumoSalvo()?.id ?? null;
      const detalhe = await this.svc.salvarOrcamento(payload, id);
      this.resumoSalvo.set(detalhe.resumo);
      this.resultado.set(detalhe.response);
      if (detalhe.viagemResponse) {
        this.viagemResultado.set(detalhe.viagemResponse);
        this.viagemSuja = false;
      }
      this.sujo.set(false);
      void this.carregarRecentes();
      this.feedback.set(`Orçamento salvo (Rev. ${detalhe.resumo.revisao}) com snapshot congelado.`);
      this.snack.open(`Orçamento salvo (Rev. ${detalhe.resumo.revisao}).`, 'OK', { duration: 3000 });
      if (!id) {
        void this.router.navigate(['/servicos', detalhe.resumo.id], {
          queryParams: { aba: this.abaAtiva },
          replaceUrl: true,
        });
      }
      return detalhe.resumo;
    } catch (e: unknown) {
      const msg = this.extrairErro(e, 'Erro ao salvar orçamento.');
      this.erro.set(msg);
      this.snack.open(msg, 'Fechar', { duration: 4500 });
      return null;
    } finally {
      this.salvando.set(false);
    }
  }

  async duplicarRevisao(): Promise<void> {
    const id = this.resumoSalvo()?.id;
    if (!id) return;
    this.salvando.set(true);
    try {
      const nova = await this.svc.duplicarRevisao(id);
      this.resumoSalvo.set(nova.resumo);
      this.req = {
        ...nova.request,
        horasPorCargoOverride: nova.request.horasPorCargoOverride ?? {},
        placas: nova.request.placas ?? [],
        avaliacoesCivis: nova.request.avaliacoesCivis ?? [],
        itensAdicionais: nova.request.itensAdicionais ?? [],
      };
      this.horasEditadasCount.set(Object.keys(this.req.horasPorCargoOverride ?? {}).length);
      this.resultado.set(nova.response);
      if (nova.request.viagem) {
        this.unidadesViagem = nova.request.viagem.unidades.map(u => ({ ...u }));
      }
      this.viagemResultado.set(nova.viagemResponse ?? null);
      this.snack.open(`Revisão ${nova.resumo.revisao} criada.`, 'OK', { duration: 3000 });
      void this.router.navigate(['/servicos', nova.resumo.id]);
    } catch (e: unknown) {
      const msg = this.extrairErro(e, 'Erro ao criar revisão.');
      this.erro.set(msg);
      this.snack.open(msg, 'Fechar', { duration: 4000 });
    } finally {
      this.salvando.set(false);
    }
  }

  async solicitarAprovacao(): Promise<void> {
    let id = this.resumoSalvo()?.id;
    if (!id) {
      const salvo = await this.salvar();
      id = salvo?.id;
    }
    if (!id) return;
    try {
      const resumo = await this.svc.solicitarAprovacao(id);
      this.resumoSalvo.set(resumo);
      this.snack.open('Orçamento enviado para aprovação gerencial.', 'OK', { duration: 3000 });
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao solicitar aprovação.'));
    }
  }

  async aprovar(): Promise<void> {
    const id = this.resumoSalvo()?.id;
    if (!id) return;
    try {
      const resumo = await this.svc.aprovar(id);
      this.resumoSalvo.set(resumo);
      this.snack.open('Orçamento aprovado.', 'OK', { duration: 3000 });
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao aprovar orçamento.'));
    }
  }

  copiarTabelaCrm(): void {
    const itens = this.resultado()?.itensProposta ?? [];
    if (itens.length === 0) return;
    const linhas = [
      ['Qtd.', 'Un.', 'Item', 'Valor unit.', 'Desconto', 'Total'].join('\t'),
      ...itens.map(i => [
        i.quantidade.toLocaleString('pt-BR'),
        i.unidade,
        i.item,
        i.valorUnitario.toFixed(2).replace('.', ','),
        `${i.descontoPercentual}%`,
        i.total.toFixed(2).replace('.', ','),
      ].join('\t')),
    ];
    void navigator.clipboard.writeText(linhas.join('\n')).then(() => {
      this.copiadoCrm.set(true);
      this.snack.open('Tabela P&S copiada.', 'OK', { duration: 2000 });
      setTimeout(() => this.copiadoCrm.set(false), 2200);
    });
  }

  // ---- Importação Planilha + IBGE ----
  async baixarModeloPlanilha(): Promise<void> {
    try {
      const blob = await this.viagemSvc.baixarModeloImportacao();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'modelo-locais-afixvendas.xlsx';
      a.click();
      URL.revokeObjectURL(url);
    } catch {
      this.snack.open('Não foi possível baixar o modelo.', 'Fechar', { duration: 3500 });
    }
  }

  async importarPlanilhaLocais(ev: Event): Promise<void> {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    this.importandoPlanilha.set(true);
    this.erro.set(null);
    try {
      const res = await this.viagemSvc.importarPlanilha(file);
      if (res.unidades.length === 0) {
        const motivo = res.rejeitadas[0]?.motivo || 'Nenhuma unidade válida encontrada na planilha.';
        this.erro.set(motivo);
        this.snack.open(motivo, 'Fechar', { duration: 4500 });
        return;
      }
      this.unidadesViagem = res.unidades;
      this.viagemSuja = true;
      this.sujo.set(true);
      this.sincronizarItensSeAtivo();
      await this.calcularViagem();
      const avisoRej = res.rejeitadas.length > 0 ? ` (${res.rejeitadas.length} linha(s) ignorada(s))` : '';
      this.snack.open(
        `${res.unidades.length} local(is) e ${res.totalItens.toLocaleString('pt-BR')} itens importados${avisoRej}.`,
        'OK',
        { duration: 4000 },
      );
    } catch (e: unknown) {
      const msg = this.extrairErro(e, 'Erro ao importar planilha de locais.');
      this.erro.set(msg);
      this.snack.open(msg, 'Fechar', { duration: 4500 });
    } finally {
      this.importandoPlanilha.set(false);
    }
  }

  async pesquisarMunicipio(): Promise<void> {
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

  adicionarUnidadeDeBusca(m: MunicipioBuscaDto): void {
    this.unidadesViagem = [
      ...this.unidadesViagem,
      {
        nome: this.novaUnidadeNome.trim() || `${m.nome}/${m.uf}`,
        cidade: m.nome,
        uf: m.uf,
        qtdeItens: Math.max(1, this.novaUnidadeItens || 500),
        qtdeTecnicos: null,
        produtividadeOverride: null,
        modalOverride: 'Automatico',
        distanciaKmOverride: null,
        qtdeLocais: 1,
      },
    ];
    this.termoCidade = '';
    this.novaUnidadeNome = '';
    this.buscaCidade.set([]);
    this.viagemSuja = true;
    this.sujo.set(true);
    this.sincronizarItensSeAtivo();
    this.snack.open(`${m.nome}/${m.uf} adicionado ao projeto.`, 'OK', { duration: 2500 });
  }

  aoEditarUnidade(): void {
    this.viagemSuja = true;
    this.sujo.set(true);
    this.sincronizarItensSeAtivo();
    if (this.abaAtiva === 3) {
      void this.calcularViagem();
    }
  }

  removerUnidadeViagem(idx: number): void {
    this.unidadesViagem = this.unidadesViagem.filter((_, i) => i !== idx);
    this.viagemSuja = true;
    this.sujo.set(true);
    this.sincronizarItensSeAtivo();
    if (this.unidadesViagem.length === 0) {
      this.viagemResultado.set(null);
    } else if (this.abaAtiva === 3) {
      void this.calcularViagem();
    }
  }

  aplicarEquipeOtima(idx: number, tecnicosRecomendados: number): void {
    this.unidadesViagem = this.unidadesViagem.map((u, i) =>
      i === idx ? { ...u, qtdeTecnicos: tecnicosRecomendados } : u,
    );
    void this.calcularViagem();
  }

  // ---- IA Gemini ----
  async extrairEscopoComIa(): Promise<void> {
    const texto = this.textoEscopoIa.trim();
    if (texto.length < 10) {
      this.erro.set('Cole um texto ou planilha com pelo menos 10 caracteres.');
      return;
    }
    this.erro.set(null);
    this.extraindoEscopoIa.set(true);
    try {
      const previa = await this.geminiSvc.extrairEscopo(texto);
      this.previaEscopoIa.set(previa);
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Falha ao extrair escopo com IA.'));
    } finally {
      this.extraindoEscopoIa.set(false);
    }
  }

  aplicarPreviaEscopoIa(): void {
    const p = this.previaEscopoIa();
    if (!p) return;

    if (p.tituloSugerido) this.req.titulo = p.tituloSugerido;
    if (p.cnpj) this.req.cnpj = p.cnpj;
    if (p.razaoSocial) this.req.razaoSocial = p.razaoSocial;
    if (p.cnaeCodigo) this.req.cnaeCodigo = p.cnaeCodigo;
    if (p.cnaeDescricao) this.req.cnaeDescricao = p.cnaeDescricao;
    if (p.setorId) this.req.setorId = p.setorId;
    if (p.qtdInventario !== null && p.qtdInventario !== undefined) this.req.qtdInventario = p.qtdInventario;
    if (p.qtdContabil !== null && p.qtdContabil !== undefined) this.req.qtdContabil = p.qtdContabil;
    if (p.incluirSaneamento !== null && p.incluirSaneamento !== undefined) this.req.incluirSaneamento = p.incluirSaneamento;
    if (p.qtdAvaliacao !== null && p.qtdAvaliacao !== undefined) this.req.qtdAvaliacao = p.qtdAvaliacao;
    if (p.trocaPlacasAntigas !== null && p.trocaPlacasAntigas !== undefined) this.req.trocaPlacasAntigas = p.trocaPlacasAntigas;
    if (p.baseContabilDesorganizada !== null && p.baseContabilDesorganizada !== undefined) {
      this.req.baseContabilDesorganizada = p.baseContabilDesorganizada;
    }
    if (p.ambienteRestritoIndustrial !== null && p.ambienteRestritoIndustrial !== undefined) {
      this.req.ambienteRestritoIndustrial = p.ambienteRestritoIndustrial;
    }

    const unidadesValidas = p.unidades.filter(u => u.cidadeValidadaIbge && u.cidadeIbge && u.ufIbge);
    if (unidadesValidas.length > 0) {
      this.unidadesViagem = unidadesValidas.map(u => ({
        nome: u.nome,
        cidade: u.cidadeIbge!,
        uf: u.ufIbge!,
        qtdeItens: u.qtdeItens > 0 ? u.qtdeItens : 500,
        qtdeTecnicos: null,
        produtividadeOverride: null,
        modalOverride: 'Automatico',
        distanciaKmOverride: null,
        qtdeLocais: 1,
      }));
      this.viagemSuja = true;
      this.sincronizarItensSeAtivo();
      void this.calcularViagem();
    }

    this.previaEscopoIa.set(null);
    this.snack.open('Dados da IA aplicados no orçamento.', 'OK', { duration: 3000 });
    void this.recalcular();
  }

  descartarPreviaEscopoIa(): void {
    this.previaEscopoIa.set(null);
  }

  async atualizarPrecosViagemComIa(): Promise<void> {
    if (this.unidadesViagem.length === 0) return;
    this.erro.set(null);
    this.resumoCotacaoIa.set(null);
    this.cotandoViagemIa.set(true);
    try {
      const mapaUnicas = new Map<string, { cidade: string; uf: string; incluirAereo: boolean; incluirHotel: boolean; incluirCarro: boolean }>();
      for (const u of this.unidadesViagem) {
        const cid = u.cidade.trim();
        const uf = u.uf.trim().toUpperCase();
        if (!cid || !uf) continue;
        const chave = `${cid.toLowerCase()}|${uf}`;
        if (!mapaUnicas.has(chave)) {
          mapaUnicas.set(chave, {
            cidade: cid,
            uf,
            incluirAereo: true,
            incluirHotel: true,
            incluirCarro: true,
          });
        }
      }

      const distintas = Array.from(mapaUnicas.values());
      const tamanhoLote = 20;
      const totalLotes = Math.max(1, Math.ceil(distintas.length / tamanhoLote));
      const mapa: Record<string, CotacaoCidadeIaResultado> = {};
      let custoTotal = 0;
      let gastoMes = 0;
      let tetoMes = 0;

      for (let i = 0; i < totalLotes; i++) {
        const lote = distintas.slice(i * tamanhoLote, (i + 1) * tamanhoLote);
        if (totalLotes > 1) {
          this.resumoCotacaoIa.set(
            `Cotando lote ${i + 1}/${totalLotes} (${Math.min((i + 1) * tamanhoLote, distintas.length)} de ${distintas.length} cidades distintas)…`,
          );
        }
        const resp = await this.geminiSvc.cotarViagem({ cidades: lote });
        for (const c of resp.cidades) {
          mapa[`${c.cidade.toLowerCase()}|${c.uf.toUpperCase()}`] = c;
        }
        custoTotal += resp.custoEstimadoUsd;
        gastoMes = resp.gastoMesUsd;
        tetoMes = resp.tetoMensalUsd;
      }

      this.cotacoesIaPorChave.set(mapa);

      this.unidadesViagem = this.unidadesViagem.map(u => {
        const cot = mapa[`${u.cidade.trim().toLowerCase()}|${u.uf.trim().toUpperCase()}`];
        if (!cot) return u;
        return {
          ...u,
          hospedagemDiariaOverride: cot.hospedagemDiariaDuplo ?? u.hospedagemDiariaOverride ?? null,
          passagemAereaOverride: cot.passagemAerea ?? u.passagemAereaOverride ?? null,
          locacaoCarroDiariaOverride: cot.locacaoCarroDiaria ?? u.locacaoCarroDiariaOverride ?? null,
        };
      });

      this.resumoCotacaoIa.set(
        `Cotações aplicadas (${distintas.length} cidade(s) distinta(s)) · Custo: US$ ${custoTotal.toFixed(4)} · Mês: US$ ${gastoMes.toFixed(2)} / US$ ${tetoMes.toFixed(2)}`,
      );
      await this.calcularViagem();
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Falha ao atualizar preços online com IA.'));
    } finally {
      this.cotandoViagemIa.set(false);
    }
  }

  limparPrecosIaViagem(): void {
    this.unidadesViagem = this.unidadesViagem.map(u => ({
      ...u,
      hospedagemDiariaOverride: null,
      passagemAereaOverride: null,
      locacaoCarroDiariaOverride: null,
    }));
    this.cotacoesIaPorChave.set({});
    this.resumoCotacaoIa.set(null);
    void this.calcularViagem();
  }

  cotacaoIaDaUnidade(cidade: string, uf: string): CotacaoCidadeIaResultado | null {
    return this.cotacoesIaPorChave()[`${cidade.toLowerCase()}|${uf.toUpperCase()}`] ?? null;
  }

  temOverridesIaViagem(): boolean {
    return this.unidadesViagem.some(
      u => u.hospedagemDiariaOverride != null || u.passagemAereaOverride != null || u.locacaoCarroDiariaOverride != null,
    );
  }

  // ---- Enviar para Compras & AfixCRM ----
  async enviarParaCompras(): Promise<void> {
    const res = this.resultado();
    if (!res) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.enviandoCompras.set(true);
    try {
      let orcId = this.resumoSalvo()?.id ?? null;
      if (!orcId || this.sujo() || this.viagemSuja) {
        const salvo = await this.salvar();
        orcId = salvo?.id ?? null;
      }
      if (this.unidadesViagem.length > 0 && !this.viagemResultado()) {
        await this.calcularViagem();
      }
      const vr = this.viagemResultado()?.resumo;
      const placas = res.itensProposta
        .filter(i => i.grupo === 'Placas')
        .reduce((acc: number, p) => acc + p.total, 0);
      const criado = await this.comprasSvc.criarProjeto({
        titulo: this.req.titulo?.trim() || this.req.razaoSocial?.trim() || 'Projeto Ativo Imobilizado',
        clienteNome: this.req.razaoSocial?.trim() || 'Cliente AFIXCODE',
        clienteCnpj: this.req.cnpj || null,
        orcamentoServicoId: orcId,
        crmDealId: this.crmDealSelecionadoId || null,
        budgetAereo: vr?.aereo ?? 0,
        budgetHospedagem: vr?.hospedagem ?? 0,
        budgetVeiculoCombustivel: vr?.veiculoEDeslocamento ?? 0,
        budgetAlimentacao: vr?.alimentacao ?? 0,
        budgetPlacasInsumos: Math.round(placas * 100) / 100,
        budgetOutros: (vr?.locomocao ?? 0) + (vr?.outros ?? 0),
      });
      this.feedback.set(`Projeto enviado para a Central de Compras (${criado.resumo.titulo}).`);
      if (this.resumoSalvo()) {
        this.resumoSalvo.update(r => (r ? { ...r, status: 'EnviadoCompras' } : r));
      }
      if (this.auth.ehCompras()) {
        const ref = this.snack.open(`Enviado para Compras (${criado.resumo.titulo}).`, 'Abrir Compras', { duration: 5000 });
        ref.onAction().subscribe(() => {
          void this.router.navigate(['/compras']);
        });
      } else {
        this.snack.open(`Enviado para Compras (${criado.resumo.titulo}).`, 'OK', { duration: 5000 });
      }
    } catch (e: unknown) {
      const msg = this.extrairErro(e, 'Erro ao enviar projeto para Compras.');
      this.erro.set(msg);
      this.snack.open(msg, 'Fechar', { duration: 4500 });
    } finally {
      this.enviandoCompras.set(false);
    }
  }

  async enviarParaLogistica(): Promise<void> {
    this.erro.set(null);
    this.feedback.set(null);
    this.enviandoLogistica.set(true);
    try {
      let orcId = this.resumoSalvo()?.id ?? null;
      if (!orcId || this.sujo() || this.viagemSuja) {
        const salvo = await this.salvar();
        orcId = salvo?.id ?? null;
      }
      if (!orcId) return;
      const res = await this.logisticaSvc.importarVenda({
        orcamentoServicoId: orcId,
        dataInicioPrevista: this.dataInicioViagem || null,
        modoSequencial: this.modoCronograma === 'Sequencial',
      });
      this.feedback.set(res.mensagem);
      const ref = this.snack.open(res.mensagem, 'Abrir Logística', { duration: 5000 });
      ref.onAction().subscribe(() => {
        void this.router.navigate(['/logistica']);
      });
    } catch (e: unknown) {
      const msg = this.extrairErro(e, 'Erro ao enviar venda para Logística.');
      this.erro.set(msg);
      this.snack.open(msg, 'Fechar', { duration: 4500 });
    } finally {
      this.enviandoLogistica.set(false);
    }
  }

  async carregarStatusCrm(): Promise<void> {
    try {
      this.crmStatus.set(await this.crmSvc.statusPublico());
    } catch {
      this.crmStatus.set(null);
    }
  }

  async buscarEmpresasCrm(): Promise<void> {
    this.carregandoCrm.set(true);
    this.erro.set(null);
    try {
      const termo = this.crmBuscaEmpresa.trim() || this.req.razaoSocial?.trim() || '';
      const [empresas, refs] = await Promise.all([
        this.crmSvc.buscarEmpresas(termo),
        this.crmRefs() ? Promise.resolve(this.crmRefs()!) : this.crmSvc.obterReferencias(),
      ]);
      this.crmEmpresas.set(empresas);
      this.crmRefs.set(refs);
      if (!this.crmModelId && refs.modelos.length > 0) {
        const pref = refs.modelos.find(m => /servi/i.test(m.nome) && !/teste/i.test(m.nome));
        this.crmModelId = (pref ?? refs.modelos[0]).id;
      }
      if (!this.crmPaymentFormId && refs.formasPagamento.length > 0) this.crmPaymentFormId = refs.formasPagamento[0].id;

      const itensPs = this.resultado()?.itensProposta ?? [];
      const novoMapa: Record<number, string> = { ...this.crmCatalogoPorItem };
      itensPs.forEach((it, idx) => {
        if (novoMapa[idx]) return;
        const nomeNorm = it.item.toLowerCase();
        const match = refs.catalogo.find(c =>
          c.nome.toLowerCase().includes(nomeNorm.slice(0, 12)) ||
          nomeNorm.includes(c.nome.toLowerCase().slice(0, 12)),
        );
        if (match) novoMapa[idx] = match.id;
        else if (refs.catalogo[0]) novoMapa[idx] = refs.catalogo[0].id;
      });
      this.crmCatalogoPorItem = novoMapa;

      if (empresas.length === 1) {
        this.crmEmpresaSelecionadaId = empresas[0].id;
        await this.carregarNegociosCrm();
      } else if (empresas.length === 0) {
        this.crmEmpresaSelecionadaId = '';
        await this.carregarNegociosCrm();
      }
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao consultar AfixCRM.'));
    } finally {
      this.carregandoCrm.set(false);
    }
  }

  async listarTodosNegociosAbertosCrm(): Promise<void> {
    this.crmEmpresaSelecionadaId = '';
    if (!this.crmRefs()) {
      this.carregandoCrm.set(true);
      try {
        this.crmRefs.set(await this.crmSvc.obterReferencias());
        const refs = this.crmRefs()!;
        if (!this.crmModelId && refs.modelos.length > 0) {
          const pref = refs.modelos.find(m => /servi/i.test(m.nome) && !/teste/i.test(m.nome));
          this.crmModelId = (pref ?? refs.modelos[0]).id;
        }
        if (!this.crmPaymentFormId && refs.formasPagamento.length > 0) this.crmPaymentFormId = refs.formasPagamento[0].id;
      } catch (e: unknown) {
        this.erro.set(this.extrairErro(e, 'Erro ao carregar referências do AfixCRM.'));
      } finally {
        this.carregandoCrm.set(false);
      }
    }
    await this.carregarNegociosCrm();
  }

  async carregarNegociosCrm(): Promise<void> {
    this.carregandoCrm.set(true);
    try {
      const lista = await this.crmSvc.listarNegocios(this.crmEmpresaSelecionadaId || undefined);
      this.crmNegocios.set(lista);
      if (lista.length === 1) this.crmDealSelecionadoId = lista[0].id;
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao listar negócios do AfixCRM.'));
    } finally {
      this.carregandoCrm.set(false);
    }
  }

  async publicarPropostaCrm(): Promise<void> {
    const res = this.resultado();
    if (!res || !this.crmDealSelecionadoId) return;
    this.erro.set(null);
    this.publicandoCrm.set(true);
    try {
      const items = res.itensProposta.map((it, idx) => ({
        catalogItemId: this.crmCatalogoPorItem[idx] || this.crmRefs()?.catalogo[0]?.id || '',
        quantity: it.quantidade,
        discountPercent: it.descontoPercentual,
        unitPrice: it.valorUnitario,
      })).filter(i => i.catalogItemId);

      const resp = await this.crmSvc.publicarProposta(this.crmDealSelecionadoId, {
        modelId: this.crmModelId || null,
        paymentFormId: this.crmPaymentFormId || null,
        validityDays: this.crmValidadeDias || 15,
        notes: `Proposta AfixVendas · ${res.resumoComercial.setorNome} · Total R$ ${res.resumoComercial.totalProposta.toFixed(2)}`,
        gerarLinkPublico: this.crmGerarLink,
        registrarNotaResumo: this.crmRegistrarNota,
        orcamentoServicoId: this.resumoSalvo()?.id ?? null,
        items,
      });
      this.resultadoCrm.set(resp);
      this.snack.open(resp.mensagem, 'OK', { duration: 4000 });
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Falha ao publicar proposta no AfixCRM.'));
    } finally {
      this.publicandoCrm.set(false);
    }
  }

  async calcularViagem(): Promise<void> {
    if (this.unidadesViagem.length === 0) {
      this.viagemResultado.set(null);
      this.viagemSuja = false;
      return;
    }
    this.calculandoViagem.set(true);
    try {
      const vReq = this.montarViagemRequest();
      this.viagemResultado.set(await this.viagemSvc.calcular(vReq));
      this.viagemSuja = false;
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao calcular despesas de viagem.'));
    } finally {
      this.calculandoViagem.set(false);
    }
  }

  baixarRelatorioViagemPdf(): void {
    const resp = this.viagemResultado();
    if (!resp) return;
    this.pdfSvc.gerar(this.montarViagemRequest(), resp, this.cronogramaAtual());
  }

  async baixarRelatorioViagemExcel(): Promise<void> {
    try {
      const blob = await this.viagemSvc.exportarExcel(this.montarViagemRequest());
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `${(this.req.razaoSocial || 'estimativa-viagem').replace(/[^\w\-]+/g, '_')}-viagem.xlsx`;
      a.click();
      URL.revokeObjectURL(url);
    } catch {
      this.erro.set('Falha ao exportar relatório de viagem em Excel.');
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

  rotuloModal(modal: string): string {
    return rotuloModalViagem(modal);
  }

  private resolverAbaQueryParam(raw: string | null): number | null {
    if (!raw) return null;
    const norm = raw.trim().toLowerCase();
    const aliases: Record<string, number> = {
      cliente: 0,
      locais: 0,
      escopo: 1,
      servicos: 1,
      placas: 1,
      civil: 1,
      comercial: 2,
      equipe: 2,
      ajustes: 2,
      viagem: 3,
      mapa: 3,
      cronograma: 3,
      resumo: 4,
      crm: 4,
      proposta: 4,
    };
    if (norm in aliases) return aliases[norm];
    const num = Number(norm);
    return Number.isInteger(num) && num >= 0 && num <= 4 ? num : null;
  }

  private montarViagemRequest(): CalculoViagemV2Request {
    const campo = this.resultado()?.resumoCampoParaViagem;
    return {
      titulo: this.req.titulo,
      clienteNome: this.req.razaoSocial,
      clienteCnpj: this.req.cnpj,
      produtividadePadrao: Math.round(campo?.produtividadeInvEfetiva || 145),
      custoMoDiarioTecnico: campo?.custoMoDiarioMedioCampo && campo.custoMoDiarioMedioCampo > 0 ? campo.custoMoDiarioMedioCampo : 320,
      empresaFaturamento: this.req.empresaFaturamento,
      regimeFiscal: this.req.regimeDespesasViagem,
      agruparPolos: this.agruparPolos,
      estrategiaFds: this.estrategiaFds,
      unidades: this.unidadesViagem,
    };
  }

  private criarPadrao(): CalculoServicosRequest {
    return {
      titulo: '',
      cnpj: '',
      razaoSocial: '',
      cnaeCodigo: null,
      cnaeDescricao: null,
      setorId: 6,
      qtdInventario: 5000,
      qtdContabil: 5000,
      incluirSaneamento: true,
      incluirCpcs: false,
      qtdAvaliacao: 5000,
      diasVisitaTecnicaEngenheiro: 0,
      trocaPlacasAntigas: false,
      baseContabilDesorganizada: false,
      ambienteRestritoIndustrial: false,
      percentualJaEmplaquetado: 0,
      produtividadeInvOverride: null,
      produtividadeCtbOverride: null,
      produtividadeAvalOverride: null,
      tecnicosCampoDesejados: null,
      empresaFaturamento: 'Patrimonio',
      margemPreset: 'Padrao',
      margemPersonalizada: null,
      trimestre: 2,
      tipoServico: 'Padrao',
      prazoPagamento: 'Ate30',
      regimeDespesasViagem: 'Reembolso',
      descontoPercentual: 0,
      anoReferencia: new Date().getFullYear(),
      viagem: null,
      horasPorCargoOverride: {},
      placas: [],
      avaliacoesCivis: [],
      itensAdicionais: [],
    };
  }

  private extrairErro(e: unknown, fallback: string): string {
    if (e instanceof HttpErrorResponse) {
      const body = e.error as { erro?: string; detalhes?: string[] } | null;
      if (body?.detalhes?.length) return body.detalhes.join(' ');
      if (body?.erro) return body.erro;
    }
    return fallback;
  }
}
