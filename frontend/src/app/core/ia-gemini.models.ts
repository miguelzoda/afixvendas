export interface ModeloGeminiInfo {
  id: string;
  nome: string;
  descricao: string;
  usdEntradaMTok: number;
  usdSaidaMTok: number;
  usdGroundingPorRequisicao: number;
}

export interface StatusGeminiDto {
  configurada: boolean;
  origem?: string | null;
  final?: string | null;
  atualizadaEm?: string | null;
  modelo: string;
  tetoMensalUsd: number;
  gastoMesUsd: number;
  tetoAtingido: boolean;
}

export interface ResumoUsoIaDto {
  chamadas: number;
  sucessos: number;
  falhas: number;
  tokensEntrada: number;
  tokensSaida: number;
  buscasWeb: number;
  custoUsd: number;
}

export interface UsoIaDto {
  id: number;
  data: string;
  tipo: string;
  descricao: string;
  modelo: string;
  tokensEntrada: number;
  tokensSaida: number;
  buscasWeb: number;
  custoUsd: number;
  sucesso: boolean;
  erro?: string | null;
}

export interface PainelGeminiDto {
  status: StatusGeminiDto;
  modelos: ModeloGeminiInfo[];
  total: ResumoUsoIaDto;
  mes: ResumoUsoIaDto;
  ultimas: UsoIaDto[];
  ultimoErro?: string | null;
  ultimoErroEm?: string | null;
}

export interface ConfigurarGeminiRequest {
  chave?: string | null;
  modelo?: string | null;
  tetoMensalUsd?: number | null;
}

export interface ResultadoTesteGeminiDto {
  ok: boolean;
  mensagem: string;
  latenciaMs: number;
  custoUsd: number;
  modelo: string;
}

export interface FonteWebIaDto {
  titulo: string;
  url: string;
}

export interface ConsultaCidadeViagemIa {
  cidade: string;
  uf: string;
  incluirAereo?: boolean;
  incluirHotel?: boolean;
  incluirCarro?: boolean;
}

export interface CotarViagemIaRequest {
  cidades: ConsultaCidadeViagemIa[];
  origemCidade?: string;
  origemUf?: string;
  forcarNova?: boolean;
}

export interface CotacaoCidadeIaResultado {
  cidade: string;
  uf: string;
  origemDados: string;
  cidadeVizinhaOrigem?: string | null;
  dataCotacao?: string | null;
  hospedagemDiariaDuplo?: number | null;
  passagemAerea?: number | null;
  locacaoCarroDiaria?: number | null;
  fontes: FonteWebIaDto[];
  alertas: string[];
  sucesso: boolean;
}

export interface CotarViagemIaResponse {
  cidades: CotacaoCidadeIaResultado[];
  custoEstimadoUsd: number;
  gastoMesUsd: number;
  tetoMensalUsd: number;
}

export interface UnidadeExtraidaIaDto {
  nome: string;
  cidadeOriginal: string;
  ufOriginal: string;
  cidadeIbge?: string | null;
  ufIbge?: string | null;
  codigoIbge?: number | null;
  cidadeValidadaIbge: boolean;
  aeroportoIata?: string | null;
  kmAeroporto?: number | null;
  qtdeItens: number;
}

export interface EscopoExtraidoIaResponse {
  tituloSugerido?: string | null;
  cnpj?: string | null;
  razaoSocial?: string | null;
  cnaeCodigo?: string | null;
  cnaeDescricao?: string | null;
  setorId?: number | null;
  setorNome?: string | null;
  qtdInventario?: number | null;
  qtdContabil?: number | null;
  incluirSaneamento?: boolean | null;
  qtdAvaliacao?: number | null;
  trocaPlacasAntigas?: boolean | null;
  baseContabilDesorganizada?: boolean | null;
  ambienteRestritoIndustrial?: boolean | null;
  unidades: UnidadeExtraidaIaDto[];
  alertas: string[];
  resumoIa?: string | null;
  custoEstimadoUsd: number;
}
