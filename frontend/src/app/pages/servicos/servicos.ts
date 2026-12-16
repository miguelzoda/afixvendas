import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DecimalPipe } from '@angular/common';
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
import { AuthService } from '../../core/auth.service';
import { ServicosService } from '../../core/servicos.service';
import { ViagemV2Service } from '../../core/viagem-v2.service';
import { IaGeminiService } from '../../core/ia-gemini.service';
import { CotacaoCidadeIaResultado, EscopoExtraidoIaResponse } from '../../core/ia-gemini.models';
import { ComprasService } from '../../core/compras.service';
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
    DecimalPipe,
    RouterLink,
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
    MapaViagemComponent,
  ],
  templateUrl: './servicos.html',
  styleUrl: './servicos.scss',
})
export class ServicosPage implements OnInit {
  private readonly svc = inject(ServicosService);
  private readonly viagemSvc = inject(ViagemV2Service);
  private readonly geminiSvc = inject(IaGeminiService);
  private readonly comprasSvc = inject(ComprasService);
  private readonly crmSvc = inject(CrmService);
  private readonly pdfSvc = inject(RelatorioViagemPdfService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  readonly setores = SETORES_AFIXCODE;
  readonly referencias = signal<SnapshotReferenciasServicosDto | null>(null);
  readonly resultado = signal<CalculoServicosResponse | null>(null);
  readonly resumoSalvo = signal<OrcamentoServicoResumoDto | null>(null);

  // Viagem V2 + IBGE + Mapa
  readonly viagemResultado = signal<CalculoViagemV2Response | null>(null);
  readonly calculandoViagem = signal(false);
  readonly buscaCidade = signal<MunicipioBuscaDto[]>([]);

  // IA Gemini (2 botões cirúrgicos)
  textoEscopoIa = '';
  readonly extraindoEscopoIa = signal(false);
  readonly previaEscopoIa = signal<EscopoExtraidoIaResponse | null>(null);
  readonly cotandoViagemIa = signal(false);
  readonly cotacoesIaPorChave = signal<Record<string, CotacaoCidadeIaResultado>>({});
  readonly resumoCotacaoIa = signal<string | null>(null);

  // Fase 4: Compras + AfixCRM
  readonly enviandoCompras = signal(false);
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
  novaUnidadeItens = 1000;
  agruparPolos = true;
  estrategiaFds: EstrategiaFds = 'AutomaticoMaisBarato';
  unidadesViagem: UnidadeViagemV2Input[] = [
    {
      nome: 'Matriz (Exemplo)',
      cidade: 'Campinas',
      uf: 'SP',
      qtdeItens: 2500,
      qtdeTecnicos: null,
      produtividadeOverride: null,
      modalOverride: 'Automatico',
      distanciaKmOverride: null,
      qtdeLocais: 1,
    },
  ];

  readonly carregando = signal(false);
  readonly buscandoCnpj = signal(false);
  readonly salvando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly avisoCnpj = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly copiadoCrm = signal(false);

  req: CalculoServicosRequest = this.criarPadrao();
  private timerCalculo: ReturnType<typeof setTimeout> | null = null;

  readonly horasEditadasCount = computed(() =>
    Object.keys(this.req.horasPorCargoOverride ?? {}).length,
  );

  async ngOnInit(): Promise<void> {
    this.carregando.set(true);
    try {
      const refs = await this.svc.referencias();
      this.referencias.set(refs);
      void this.carregarStatusCrm();

      const id = this.route.snapshot.paramMap.get('id');
      if (id) {
        const detalhe = await this.svc.obterOrcamento(id);
        this.resumoSalvo.set(detalhe.resumo);
        this.req = {
          ...detalhe.request,
          horasPorCargoOverride: detalhe.request.horasPorCargoOverride ?? {},
          placas: detalhe.request.placas ?? [],
          avaliacoesCivis: detalhe.request.avaliacoesCivis ?? [],
          itensAdicionais: detalhe.request.itensAdicionais ?? [],
        };
        this.resultado.set(detalhe.response);
      } else {
        await this.recalcular();
      }
    } catch {
      this.erro.set('Não foi possível carregar os parâmetros iniciais de Serviços.');
    } finally {
      this.carregando.set(false);
    }
  }

  agendarCalculo(): void {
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
    this.agendarCalculo();
  }

  limparHorasManuais(): void {
    this.req.horasPorCargoOverride = {};
    void this.recalcular();
  }

  // ---- Blocos Opcionais ----
  adicionarPlaca(): void {
    const primeira = this.referencias()?.placas[0];
    if (!primeira) return;
    const item: PlacaSelecionadaInput = {
      codigo: primeira.codigo,
      quantidade: Math.max(primeira.qtdMinima, this.req.qtdInventario || 0),
      valorUnitarioOverride: null,
    };
    this.req.placas = [...this.req.placas, item];
    void this.recalcular();
  }

  copiarQtdInventarioParaPlaca(idx: number): void {
    const lista = [...this.req.placas];
    if (!lista[idx]) return;
    lista[idx] = { ...lista[idx], quantidade: Math.max(0, this.req.qtdInventario) };
    this.req.placas = lista;
    void this.recalcular();
  }

  removerPlaca(idx: number): void {
    this.req.placas = this.req.placas.filter((_, i) => i !== idx);
    void this.recalcular();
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
  async salvar(): Promise<void> {
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const id = this.resumoSalvo()?.id ?? null;
      const detalhe = await this.svc.salvarOrcamento(this.req, id);
      this.resumoSalvo.set(detalhe.resumo);
      this.resultado.set(detalhe.response);
      this.feedback.set(`Orçamento salvo (Rev. ${detalhe.resumo.revisao}) com snapshot congelado.`);
      if (!id) {
        void this.router.navigate(['/servicos', detalhe.resumo.id], { replaceUrl: true });
      }
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao salvar orçamento.'));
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
      this.req = nova.request;
      this.resultado.set(nova.response);
      this.feedback.set(`Revisão ${nova.resumo.revisao} criada.`);
      void this.router.navigate(['/servicos', nova.resumo.id]);
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao criar revisão.'));
    } finally {
      this.salvando.set(false);
    }
  }

  async solicitarAprovacao(): Promise<void> {
    const id = this.resumoSalvo()?.id;
    if (!id) return;
    try {
      const resumo = await this.svc.solicitarAprovacao(id);
      this.resumoSalvo.set(resumo);
      this.feedback.set('Enviado para aprovação do Glauco.');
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
      this.feedback.set('Orçamento aprovado.');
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
      setTimeout(() => this.copiadoCrm.set(false), 2200);
    });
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
        qtdeItens: Math.max(1, this.novaUnidadeItens || 1000),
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
    void this.calcularViagem();
  }

  removerUnidadeViagem(idx: number): void {
    this.unidadesViagem = this.unidadesViagem.filter((_, i) => i !== idx);
    if (this.unidadesViagem.length > 0) void this.calcularViagem();
    else this.viagemResultado.set(null);
  }

  aplicarEquipeOtima(idx: number, tecnicosRecomendados: number): void {
    this.unidadesViagem = this.unidadesViagem.map((u, i) =>
      i === idx ? { ...u, qtdeTecnicos: tecnicosRecomendados } : u,
    );
    void this.calcularViagem();
  }

  // ---- IA Gemini (Botão 2: Extrair Escopo / Botão 1: Cotar Viagem) ----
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
        qtdeItens: u.qtdeItens > 0 ? u.qtdeItens : 1000,
        qtdeTecnicos: null,
        produtividadeOverride: null,
        modalOverride: 'Automatico',
        distanciaKmOverride: null,
        qtdeLocais: 1,
      }));
      void this.calcularViagem();
    }

    this.previaEscopoIa.set(null);
    this.feedback.set('Dados da IA aplicados no orçamento. Revise os valores e salve quando estiver pronto.');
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
      const resp = await this.geminiSvc.cotarViagem({
        cidades: this.unidadesViagem.map(u => ({
          cidade: u.cidade,
          uf: u.uf,
          incluirAereo: true,
          incluirHotel: true,
          incluirCarro: true,
        })),
      });

      const mapa: Record<string, CotacaoCidadeIaResultado> = {};
      for (const c of resp.cidades) {
        mapa[`${c.cidade.toLowerCase()}|${c.uf.toUpperCase()}`] = c;
      }
      this.cotacoesIaPorChave.set(mapa);

      this.unidadesViagem = this.unidadesViagem.map(u => {
        const cot = mapa[`${u.cidade.toLowerCase()}|${u.uf.toUpperCase()}`];
        if (!cot) return u;
        return {
          ...u,
          hospedagemDiariaOverride: cot.hospedagemDiariaDuplo ?? u.hospedagemDiariaOverride ?? null,
          passagemAereaOverride: cot.passagemAerea ?? u.passagemAereaOverride ?? null,
          locacaoCarroDiariaOverride: cot.locacaoCarroDiaria ?? u.locacaoCarroDiariaOverride ?? null,
        };
      });

      this.resumoCotacaoIa.set(
        `Cotações aplicadas (${resp.cidades.length} cidade(s)) · Custo desta consulta: US\$ ${resp.custoEstimadoUsd.toFixed(4)} · Mês: US\$ ${resp.gastoMesUsd.toFixed(2)} / US\$ ${resp.tetoMensalUsd.toFixed(2)}`,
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

  // ---- Fase 4: Enviar para Compras & AfixCRM ----
  async enviarParaCompras(): Promise<void> {
    const res = this.resultado();
    if (!res) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.enviandoCompras.set(true);
    try {
      const vr = this.viagemResultado()?.resumo;
      const placas = res.itensProposta
        .filter(i => /placa|etiqueta/i.test(i.item))
        .reduce((acc: number, p) => acc + p.total, 0);
      const criado = await this.comprasSvc.criarProjeto({
        titulo: this.req.titulo?.trim() || this.req.razaoSocial?.trim() || 'Projeto Ativo Imobilizado',
        clienteNome: this.req.razaoSocial?.trim() || 'Cliente AFIXCODE',
        clienteCnpj: this.req.cnpj || null,
        orcamentoServicoId: this.resumoSalvo()?.id ?? null,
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
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao enviar projeto para Compras.'));
    } finally {
      this.enviandoCompras.set(false);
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
      if (!this.crmModelId && refs.modelos.length > 0) this.crmModelId = refs.modelos[0].id;
      if (!this.crmPaymentFormId && refs.formasPagamento.length > 0) this.crmPaymentFormId = refs.formasPagamento[0].id;

      // Auto-sugestão de item de catálogo por nome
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
      }
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao consultar AfixCRM.'));
    } finally {
      this.carregandoCrm.set(false);
    }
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
      this.feedback.set(resp.mensagem);
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Falha ao publicar proposta no AfixCRM.'));
    } finally {
      this.publicandoCrm.set(false);
    }
  }

  async calcularViagem(): Promise<void> {
    if (this.unidadesViagem.length === 0) {
      this.viagemResultado.set(null);
      return;
    }
    this.calculandoViagem.set(true);
    try {
      const vReq = this.montarViagemRequest();
      this.viagemResultado.set(await this.viagemSvc.calcular(vReq));
    } catch (e: unknown) {
      this.erro.set(this.extrairErro(e, 'Erro ao calcular despesas de viagem.'));
    } finally {
      this.calculandoViagem.set(false);
    }
  }

  baixarRelatorioViagemPdf(): void {
    const resp = this.viagemResultado();
    if (!resp) return;
    this.pdfSvc.gerar(this.montarViagemRequest(), resp);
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
