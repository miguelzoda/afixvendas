import { EmpresaFaturamento, RegimeDespesasViagem } from './servicos.models';

export type ModalViagemV2 =
  | 'Automatico'
  | 'BateVoltaCarro'
  | 'CarroBase'
  | 'AviaoCarro'
  | 'AviaoSemCarro'
  | 'Onibus';

export type EstrategiaFds = 'AutomaticoMaisBarato' | 'SempreFicar' | 'SempreVoltar';

export interface ParametrosViagemV2Dto {
  id: number;
  baseCidade: string;
  baseUf: string;
  baseLat: number;
  baseLon: number;
  passageirosPorCarro: number;
  raioBateVoltaKm: number;
  raioCarroBaseKm: number;
  raioPoloKm: number;
  alimentacaoBateVolta: number;
  alimentacaoPernoite: number;
  custoKmTaxaUnica: number;
  locomocaoDiariaSemCarro: number;
  tarifaOnibusKm: number;
  percentualOutros: number;
  horasTrocaLocal: number;
  custoTrocaLocalSemCarro: number;
  atualizadoEm: string;
}

export interface MunicipioBuscaDto {
  ibge: number;
  nome: string;
  uf: string;
  lat: number;
  lon: number;
  capital: boolean;
  aeroportoIata: string;
  aeroportoNome: string;
  kmAeroporto: number;
}

export interface UnidadeViagemV2Input {
  nome: string;
  cidade: string;
  uf: string;
  qtdeItens: number;
  qtdeTecnicos?: number | null;
  produtividadeOverride?: number | null;
  modalOverride: ModalViagemV2;
  distanciaKmOverride?: number | null;
  qtdeLocais: number;
  hospedagemDiariaOverride?: number | null;
  passagemAereaOverride?: number | null;
  locacaoCarroDiariaOverride?: number | null;
}

export interface CalculoViagemV2Request {
  titulo?: string | null;
  clienteNome?: string | null;
  clienteCnpj?: string | null;
  produtividadePadrao: number;
  custoMoDiarioTecnico: number;
  empresaFaturamento: EmpresaFaturamento;
  regimeFiscal: RegimeDespesasViagem;
  agruparPolos: boolean;
  estrategiaFds: EstrategiaFds;
  unidades: UnidadeViagemV2Input[];
}

export interface ComparativoFdsDto {
  finaisDeSemana: number;
  custoFicar: number;
  custoVoltar: number;
  opcaoEscolhida: string;
  economiaFds: number;
}

export interface OpcaoEquipeViagemDto {
  tecnicos: number;
  diasUteis: number;
  custoMo: number;
  custoViagem: number;
  custoTotal: number;
  selecionada: boolean;
}

export interface UnidadeViagemV2Resultado {
  indice: number;
  nome: string;
  cidade: string;
  uf: string;
  classificacaoRegional: string;
  qtdeItens: number;
  tecnicos: number;
  diasUteis: number;
  diasDespesa: number;
  noitesHospedagem: number;
  quartos: number;
  carros: number;
  distanciaBaseKm: number;
  aeroportoIata: string;
  aeroportoNome: string;
  kmAeroporto: number;
  modalEfetivo: ModalViagemV2;
  papelPolo: string;
  poloSedeNome?: string | null;
  hospedagem: number;
  alimentacao: number;
  locacaoCarro: number;
  deslocamentoTerrestre: number;
  passagemAerea: number;
  locomocaoDiaria: number;
  outros: number;
  subtotal: number;
  impostos: number;
  total: number;
  comparativoFds?: ComparativoFdsDto | null;
  tecnicosRecomendados: number;
  opcoesEquipe: OpcaoEquipeViagemDto[];
}

export interface ResumoCategoriasViagemDto {
  hospedagem: number;
  alimentacao: number;
  aereo: number;
  veiculoEDeslocamento: number;
  locomocao: number;
  outros: number;
  subtotal: number;
  aliquotaImposto: number;
  impostos: number;
  totalGeral: number;
}

export interface PontoMapaDto {
  nome: string;
  cidade: string;
  uf: string;
  lat: number;
  lon: number;
  modal: string;
  papelPolo: string;
  aeroportoIata: string;
  total: number;
  aeroportoLat?: number | null;
  aeroportoLon?: number | null;
}

export interface ConexaoPoloMapaDto {
  sedeLat: number;
  sedeLon: number;
  satLat: number;
  satLon: number;
  km: number;
}

export interface RotaMapaDto {
  origemNome: string;
  destinoNome: string;
  modal: string;
  tipoTrajeto: 'Terrestre' | 'Aereo' | 'FallbackReto' | string;
  rotaComprovada: boolean;
  distanciaKm: number;
  aeroportoIata?: string | null;
  pontos: number[][];
}

export interface MapaViagemDto {
  baseNome: string;
  baseLat: number;
  baseLon: number;
  raioBateVoltaKm: number;
  pontos: PontoMapaDto[];
  conexoesPolo: ConexaoPoloMapaDto[];
  rotas?: RotaMapaDto[] | null;
}

export interface CalculoViagemV2Response {
  resumo: ResumoCategoriasViagemDto;
  unidades: UnidadeViagemV2Resultado[];
  mapa: MapaViagemDto;
}
