import { CalculoViagemV2Request, CalculoViagemV2Response } from './viagem-v2.models';

export type EmpresaFaturamento = 'Patrimonio' | 'SolAdm';
export type PresetMargem = 'Desespero' | 'Minimo' | 'Padrao' | 'Desejavel' | 'Alta' | 'Excelente' | 'Top' | 'Personalizada';
export type TipoServicoComercial = 'Padrao' | 'Premium' | 'LowCost';
export type PrazoPagamentoComercial = 'Ate30' | 'Ate60' | 'Ate90' | 'Mais120';
export type RegimeDespesasViagem = 'Reembolso' | 'InclusasNaNf';
export type EscopoAvaliacaoCivil = 'Completa' | 'SomenteVu' | 'Seguros';

export interface EmpresaCnpjDto {
  cnpj: string;
  razaoSocial: string;
  nomeFantasia?: string | null;
  cidade?: string | null;
  uf?: string | null;
  telefone?: string | null;
  email?: string | null;
  situacao?: string | null;
  cnaeCodigo?: string | null;
  cnaeDescricao?: string | null;
  setorId: number;
  setorNome: string;
  setorPorCnae: boolean;
}

export interface CargoMdoDto {
  id: number;
  codigo: string;
  nome: string;
  grupo: string;
  salarioMensal: number;
  horasMes: number;
  percentualEncargos: number;
  custoHoraBaseOverride?: number | null;
  ativo: boolean;
  custoHora: number;
}

export interface MatrizSetorPorteDto {
  id: number;
  setorId: number;
  setorNome: string;
  ordemFaixa: number;
  faixaDescricao: string;
  itensMin: number;
  itensMax?: number | null;
  prodFisico: number;
  prodContabil: number;
  prodAvaliacao: number;
  prodReconstituicao: number;
  horasSaneamento: number;
  prazoDias: number;
}

export interface ParametrosComerciaisServicosDto {
  id: number;
  admComPercentual: number;
  impostoPatrimonio: number;
  impostoSolAdm: number;
  fatorPorteAte1000: number;
  fatorPorteAte3000: number;
  fatorPorteAcima3000: number;
  tetoDenominadorV1: number;
  margemDesespero: number;
  margemMinimo: number;
  margemPadrao: number;
  margemDesejavel: number;
  margemAlta: number;
  margemExcelente: number;
  margemTop: number;
  trimestre1: number;
  trimestre2: number;
  trimestre3: number;
  trimestre4: number;
  adicPremium: number;
  adicPadrao: number;
  adicLowCost: number;
  prazoAte30: number;
  prazoAte60: number;
  prazoAte90: number;
  prazoMais120: number;
  pisoInv: number;
  pisoCtb: number;
  pisoInvCtb: number;
  pisoAval: number;
  minimoItensContabil: number;
  limiarConsultoriaItens: number;
  auxiliaresPorSupervisor: number;
  pctCampoPleno: number;
  pctCampoJunior: number;
  horasGerenteInvRemoto: number;
  horasCoordInvRemoto: number;
  pctCtbSenior: number;
  pctCtbPleno: number;
  pctCtbJunior: number;
  pctCtbGestao: number;
  pctAvalEngenheiro: number;
  pctAvalAuxiliar: number;
  atualizadoEm: string;
}

export interface ItemCatalogoPlacaDto {
  id: number;
  codigo: string;
  nome: string;
  fornecedor: string;
  unidade: string;
  qtdMinima: number;
  precoMinimo: number;
  precoSugerido: number;
  ativo: boolean;
}

export interface ItemCatalogoCivilDto {
  id: number;
  codigo: string;
  nome: string;
  categoria: string;
  valorCompleta: number;
  valorSomenteVu: number;
  valorSeguros: number;
  acrescimoDistanciaPct: number;
  ativo: boolean;
}

export interface SnapshotReferenciasServicosDto {
  comercial: ParametrosComerciaisServicosDto;
  cargos: CargoMdoDto[];
  matrizes: MatrizSetorPorteDto[];
  placas: ItemCatalogoPlacaDto[];
  civil: ItemCatalogoCivilDto[];
}

export interface PlacaSelecionadaInput {
  codigo: string;
  quantidade: number;
  valorUnitarioOverride?: number | null;
  customNome?: string | null;
  customUnidade?: string | null;
  customCustoUnitario?: number | null;
}

export interface CivilSelecionadaInput {
  codigo: string;
  quantidade: number;
  escopo: EscopoAvaliacaoCivil;
  distancia300a500Km: boolean;
  valorUnitarioOverride?: number | null;
}

export interface ItemAdicionalInput {
  descricao: string;
  unidade: string;
  quantidade: number;
  valorUnitario: number;
}

export interface CalculoServicosRequest {
  titulo?: string | null;
  cnpj?: string | null;
  razaoSocial?: string | null;
  cnaeCodigo?: string | null;
  cnaeDescricao?: string | null;
  setorId: number;
  qtdInventario: number;
  qtdContabil: number;
  incluirSaneamento: boolean;
  incluirCpcs: boolean;
  qtdAvaliacao: number;
  diasVisitaTecnicaEngenheiro: number;
  trocaPlacasAntigas: boolean;
  baseContabilDesorganizada: boolean;
  ambienteRestritoIndustrial: boolean;
  percentualJaEmplaquetado: number;
  produtividadeInvOverride?: number | null;
  produtividadeCtbOverride?: number | null;
  produtividadeAvalOverride?: number | null;
  tecnicosCampoDesejados?: number | null;
  empresaFaturamento: EmpresaFaturamento;
  margemPreset: PresetMargem;
  margemPersonalizada?: number | null;
  trimestre: number;
  tipoServico: TipoServicoComercial;
  prazoPagamento: PrazoPagamentoComercial;
  regimeDespesasViagem: RegimeDespesasViagem;
  descontoPercentual: number;
  anoReferencia?: number | null;
  viagem?: CalculoViagemV2Request | null;
  horasPorCargoOverride?: Record<string, number> | null;
  placas: PlacaSelecionadaInput[];
  avaliacoesCivis: CivilSelecionadaInput[];
  itensAdicionais: ItemAdicionalInput[];
}

export interface AlocacaoCargoDto {
  etapa: string;
  cargoCodigo: string;
  cargoNome: string;
  horas: number;
  custoHora: number;
  custoTotal: number;
  editadoManual: boolean;
}

export interface EtapaEquipeDto {
  etapa: string;
  titulo: string;
  totalHoras: number;
  custoTotal: number;
  cargos: AlocacaoCargoDto[];
}

export interface ResumoCampoParaViagemDto {
  tecnicosCampo: number;
  diasUteisCampo: number;
  produtividadeInvEfetiva: number;
  produtividadeCtbEfetiva: number;
  produtividadeAvalEfetiva: number;
  custoMoDiarioMedioCampo: number;
}

export interface ItemPropostaDto {
  grupo: 'Servico' | 'Placas' | 'Civil' | 'Adicional';
  quantidade: number;
  unidade: string;
  item: string;
  valorUnitario: number;
  descontoPercentual: number;
  total: number;
  abaixoMinimoCatalogo: boolean;
}

export interface SemaforoPisoDto {
  codigo: string;
  rotulo: string;
  valorAtual: number;
  pisoMinimo: number;
  aprovado: boolean;
}

export interface ResumoComercialDto {
  porteReferencia: number;
  faixaDescricao: string;
  setorNome: string;
  fatorPorte: number;
  margemBase: number;
  margemEfetiva: number;
  admComPercentual: number;
  impostoPercentual: number;
  adicionalTrimestre: number;
  adicionalTipoServico: number;
  adicionalPrazo: number;
  fatorV1: number;
  divisor: number;
  custoMoTotal: number;
  valorAdmCom: number;
  valorImpostos: number;
  valorMargemLiquida: number;
  pvServicosExato: number;
  subtotalServicosArredondado: number;
  diferencaArredondamento: number;
  subtotalExtras: number;
  totalProposta: number;
}

export interface CalculoServicosResponse {
  resumoComercial: ResumoComercialDto;
  etapasEquipe: EtapaEquipeDto[];
  resumoCampoParaViagem: ResumoCampoParaViagemDto;
  itensProposta: ItemPropostaDto[];
  semaforoPisos: SemaforoPisoDto[];
  alertas: string[];
  requerAprovacaoGlauco: boolean;
}

export interface OrcamentoServicoResumoDto {
  id: string;
  orcamentoOrigemId?: string | null;
  revisao: number;
  titulo: string;
  clienteCnpj?: string | null;
  clienteNome?: string | null;
  setorId: number;
  setorNome: string;
  status: 'Rascunho' | 'AguardandoAprovacao' | 'Aprovado' | 'EnviadoCompras';
  totalServicos: number;
  totalExtras: number;
  totalProposta: number;
  requerAprovacao: boolean;
  aprovadoPor?: string | null;
  aprovadoEm?: string | null;
  criadoPor: string;
  criadoEm: string;
  atualizadoEm: string;
  anoReferencia: number;
  unidadesViagem: number;
  totalViagem: number;
}

export interface OrcamentoServicoDetalheDto {
  resumo: OrcamentoServicoResumoDto;
  request: CalculoServicosRequest;
  response: CalculoServicosResponse;
  viagemResponse?: CalculoViagemV2Response | null;
}

export const SETORES_AFIXCODE: ReadonlyArray<{ id: number; nome: string }> = [
  { id: 1, nome: 'Educação (Universidades, Escolas)' },
  { id: 2, nome: 'Instituições Financeiras' },
  { id: 3, nome: 'Outras Empresas de Serviços' },
  { id: 4, nome: 'Varejistas / Comércio' },
  { id: 5, nome: 'Saúde (Hospitais e Laboratórios)' },
  { id: 6, nome: 'Indústrias' },
  { id: 7, nome: 'Órgãos Públicos' },
  { id: 8, nome: 'Energia e Infraestrutura' },
];
