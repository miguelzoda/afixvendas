export type ModoCalculo = 'Padrao' | 'Otimizado' | 'Comparativo';
export type ModoExecucao = 'Paralela' | 'Sequencial' | 'Mista';
export type TipoLocalidade = 'Capital' | 'Interior';
export type MeioTransporte = 'Planilha' | 'Aviao' | 'AviaoCarro' | 'CarroAlugado' | 'Onibus';
export type TipoAlertaPrazo = 'Ok' | 'SemPrazo' | 'Atraso' | 'EquipeSuperdimensionada';

export interface CabecalhoEstimativa {
  titulo?: string | null;
  produtividadePadrao?: number | null;
  valorRefeicaoPadrao?: number | null;
  prazoDias?: number | null;
  prazoData?: string | null; // yyyy-MM-dd
  dataInicio?: string | null;
  execucao: ModoExecucao;
  valorPassagemPadrao?: number | null;
  valorHospedagemPadrao?: number | null;
  valorLocacaoCarroPadrao?: number | null;
  forcarNovaPesquisa?: boolean;
  valorPassagemOnibusPadrao?: number | null;
  tecnicosDisponiveis?: number | null;
  objetivoDistribuicao?: ObjetivoDistribuicao;
  calcularVenda?: boolean;
  custoMoDia?: number | null;
  impostosVenda?: number | null;
  admComVenda?: number | null;
  lucroVenda?: number | null;
  agruparProximos?: boolean;
  otimizarRota?: boolean;
}

export interface VendaUnidade {
  tecnicoDias: number; custoMaoDeObra: number; pvMaoDeObra: number; despesasRepassadas: number;
  precoVenda: number; porLocal: number; porItem: number;
}
export interface VendaCenario {
  custoMoDia: number; impostosPct: number; admComPct: number; lucroPct: number; markup: number;
  tecnicoDias: number; custoMaoDeObra: number; pvMaoDeObra: number; impostosMaoDeObra: number; admComMaoDeObra: number; lucroMaoDeObra: number;
  despesas: number; impostosDespesas: number; despesasRepassadas: number; precoVenda: number;
  locais: number; itens: number; porLocal: number; porItem: number;
}

export type ObjetivoDistribuicao = 'UsarTodos' | 'MinimoParaPrazo';
export type SituacaoDistribuicao = 'Cumpre' | 'NaoCumpre' | 'SemPrazo' | 'SemEquipe';
export interface LinhaDistribuicao {
  indice: number; descricao: string; itens: number; produtividade: number;
  tecnicosAtuais: number; tecnicosSugeridos: number; diasPrevistos: number; minimoParaPrazo?: number | null; tecnicoDias: number;
  diaInicio?: number | null; diaFim?: number | null; equipeMaxima?: number | null;
}
export interface ComparacaoExecucao { execucao: ModoExecucao; nome: string; dias?: number | null; cumpre: boolean; observacao: string; }
export interface DistribuicaoTecnicos {
  execucao: ModoExecucao;
  objetivo: ObjetivoDistribuicao;
  prazoDiasUteis?: number | null;
  tecnicosDisponiveis?: number | null;
  tecnicosUsados: number;
  tecnicosSobrando: number;
  tecnicosNecessariosParaPrazo?: number | null;
  prazoMinimoComDisponiveis?: number | null;
  diasPrevistos: number;
  tecnicoDiasTotal: number;
  situacao: SituacaoDistribuicao;
  linhas: LinhaDistribuicao[];
  recomendacoes: string[];
  alternativa?: string | null;
  comparacao: ComparacaoExecucao[];
  movimentos: string[];
}

export interface UnidadeEntrada {
  descricao: string;
  uf: string;
  cidade: string;
  cep?: string | null;
  qtdeItens: number;
  qtdeTecnicos: number;
  produtividade?: number | null;
  qtdeLocais?: number | null;
  classificacao?: TipoLocalidade | null;
  transporte?: MeioTransporte;
  distanciaKm?: number | null;
  // valores informados para a unidade (vazio = planilha/pesquisa)
  diasViagem?: number | null;
  hospedagemDiaria?: number | null;
  alimentacaoDiaria?: number | null;
  locacaoCarroDiaria?: number | null;
  locomocaoDiaria?: number | null;
  passagemOnibusIdaVolta?: number | null;
}

/** Campos de {@link UnidadeEntrada} que substituem os valores da planilha/pesquisa só nesta unidade. */
export const VALORES_UNIDADE = ['diasViagem', 'hospedagemDiaria', 'alimentacaoDiaria', 'locacaoCarroDiaria', 'locomocaoDiaria', 'passagemOnibusIdaVolta'] as const;
export type ValoresUnidade = Pick<UnidadeEntrada, typeof VALORES_UNIDADE[number]>;

/** Copia só os valores preenchidos (vazio/'' = não informado). */
export function valoresDaUnidade(u: ValoresUnidade): ValoresUnidade {
  const v: ValoresUnidade = {};
  for (const k of VALORES_UNIDADE) { const x = u[k]; if (x != null && String(x) !== '') v[k] = Number(x); }
  return v;
}

export interface EstimativaRequest {
  modo: ModoCalculo;
  cabecalho: CabecalhoEstimativa;
  unidades: UnidadeEntrada[];
}

export interface PrecosUnitarios {
  hospedagemDiariaDuplo: number;
  alimentacaoDiariaTecnico: number;
  locacaoCarroDiaria: number;
  locomocaoDiaria: number;
  locomocaoUnico: number;
  usaAereo: boolean;
  passagemAereaPorTecnico: number;
  percentualOutros: number;
  trabalhaFimDeSemana: boolean;
  transporte: MeioTransporte;
  distanciaKm: number;
  custoKmCarro: number;
  passagemOnibusPorTecnico: number;
}

export interface ResultadoUnidade {
  qtdeLocais?: number;
  trocasLocais?: number;
  horasDeslocamento?: number;
  deslocamentoLocais?: number;
  deslocamentoPolo?: number;
  itens?: number;
  tecnicos?: number;
  diasTrabalho: number;
  finaisDeSemana: number;
  diasDespesa: number;
  diasViagem?: number;
  noitesHospedagem?: number;
  quartos: number;
  hospedagem: number;
  alimentacao: number;
  carros: number;
  locacaoCarro: number;
  locomocaoDiaria: number;
  locomocaoUnico: number;
  usaAereo: boolean;
  passagemAerea: number;
  transporte: MeioTransporte;
  distanciaKm: number;
  deslocamentoTerrestre: number;
  outros: number;
  subtotal: number;
  impostos: number;
  total: number;
}

export interface LinhaMemoria { item: string; calculo: string; resultado: string; }

export interface FontePreco { item: string; origem: string; url?: string | null; valor?: number | null; }

export interface UnidadeResultado {
  venda?: VendaUnidade | null;
  indice: number;
  entrada: UnidadeEntrada;
  classificacao: TipoLocalidade;
  codigoRegional: string;
  produtividadeUsada: number;
  precos: PrecosUnitarios;
  resultado: ResultadoUnidade;
  fontes: FontePreco[];
  observacoes: string[];
  transporteDescricao: string;
  memoria: LinhaMemoria[];
  polo?: string | null;
  atendidaPeloPolo?: boolean;
}

export interface CenarioResultado {
  modo: ModoCalculo;
  unidades: UnidadeResultado[];
  totais: ResultadoUnidade;
  venda?: VendaCenario | null;
}

export interface AlertaPrazo {
  unidade: string;
  tipo: TipoAlertaPrazo;
  diasNecessarios: number;
  tecnicos: number;
  tecnicosSugeridos: number;
  mensagem: string;
}

export interface AnalisePrazo {
  prazoDiasUteis?: number | null;
  dataInicio?: string | null;
  dataTerminoPrevista?: string | null;
  diasNecessarios: number;
  execucao: ModoExecucao;
  status: TipoAlertaPrazo;
  alertas: AlertaPrazo[];
}

export interface ItemComparativo {
  item: string;
  padrao: number;
  otimizado: number;
  diferenca: number;
  percentual?: number | null;
}

export interface ComparativoResultado {
  porCategoria: ItemComparativo[];
  porUnidade: ItemComparativo[];
  total: ItemComparativo;
}

export interface EstimativaResponse {
  id?: string | null;
  modo: ModoCalculo;
  cabecalho: CabecalhoEstimativa;
  prazo: AnalisePrazo;
  padrao?: CenarioResultado | null;
  otimizado?: CenarioResultado | null;
  comparativo?: ComparativoResultado | null;
  distribuicao?: DistribuicaoTecnicos | null;
  logistica?: LogisticaResultado | null;
  avisos: string[];
  calculadoEm: string;
}

export interface EstimativaResumo {
  id: string;
  titulo: string;
  modo: ModoCalculo;
  qtdeUnidades: number;
  totalPadrao?: number | null;
  totalOtimizado?: number | null;
  criadoEm: string;
}

export interface ParametrosGerais {
  basesSemHospedagem: string;
  raioSemHospedagemKm: number;
  raioProximidadeKm: number;
  tempoTrocaLocalHoras: number;
  jornadaHoras: number;
  custoTrocaLocal: number;
  salarioTecnico: number;
  fatorEncargos: number;
  diasUteisMes: number;
  impostosVenda: number;
  admComVenda: number;
  lucroVenda: number;
  custoMoDia?: number;
  id: number;
  produtividadePadrao: number;
  passageirosPorCarro: number;
  somaImpostos: boolean;
  aliquotaImpostos: number;
  fdsComoPlanilhaOriginal: boolean;
  usarPassagemAntecedencia: boolean;
  diasAntecedenciaPassagem: number;
  custoKmCarro: number;
  tarifaOnibusKm: number;
  cidadeOrigem: string;
  ufOrigem: string;
  fonteParametros: string;
  atualizadoEm: string;
}

export interface ParametroRegional {
  id: number;
  codigo: string;
  tipo: string;
  regiao: string;
  estado: string;
  uf: string;
  hospedagemDiariaDuplo: number;
  alimentacaoDiariaTecnico: number;
  locacaoCarroDiaria: number;
  locomocaoDiaria: number;
  locomocaoUnico: number;
  usaAereo: boolean;
  passagemAerea: number;
  passagemAereaAntecedencia: number;
  percentualOutros: number;
  trabalhaFimDeSemana: boolean;
}

export interface AlteracaoParametro { codigo: string; campo: string; anterior: string; novo: string; }

export interface ResultadoImportacao {
  arquivo: string;
  aba: string;
  regionais: number;
  novos: number;
  alteracoes: AlteracaoParametro[];
  gerais: ParametrosGerais;
  avisos: string[];
}

export interface ImportacaoPlanilha { id: number; arquivo: string; regionais: number; resumo: string; importadoEm: string; }

export interface InfoUf { uf: string; estado: string; capital: string; aeroporto: string; }

export interface EnderecoCep {
  cep: string;
  cidade: string;
  uf: string;
  bairro?: string;
  logradouro?: string;
  classificacao: TipoLocalidade;
}

export const MODOS: Record<ModoCalculo, { titulo: string; icone: string; descricao: string }> = {
  Padrao: {
    titulo: 'Cálculo padrão',
    icone: 'table_chart',
    descricao: 'Usa os parâmetros da planilha de vendas (aba "Config. Est. despesas").',
  },
  Otimizado: {
    titulo: 'Cálculo otimizado',
    icone: 'travel_explore',
    descricao: 'Pesquisa online o custo médio de passagens, hospedagem, refeição e locação na cidade de destino.',
  },
  Comparativo: {
    titulo: 'Comparativo',
    icone: 'compare_arrows',
    descricao: 'Faz os dois cálculos e mostra a diferença por categoria e por unidade.',
  },
};

export interface StatusChave {
  configurada: boolean;
  origem?: 'tela' | 'servidor' | null;
  final?: string | null;
  atualizadaEm?: string | null;
}

export const TRANSPORTES: { valor: MeioTransporte; nome: string; icone: string; dica: string }[] = [
  { valor: 'Planilha', nome: 'Automático', icone: 'auto_mode', dica: 'Regra da planilha: avião + carro alugado se "Usa Aéreo" = S; senão, só carro alugado no local' },
  { valor: 'Aviao', nome: 'Avião', icone: 'flight', dica: 'Passagem aérea; sem carro alugado (locomoção local pela diária)' },
  { valor: 'AviaoCarro', nome: 'Avião + carro alugado', icone: 'connecting_airports', dica: 'Passagem aérea + carro alugado no destino' },
  { valor: 'CarroAlugado', nome: 'Carro alugado', icone: 'directions_car', dica: 'Carro alugado saindo da base: km ida+volta × custo/km' },
  { valor: 'Onibus', nome: 'Ônibus', icone: 'directions_bus', dica: 'Passagem rodoviária ida+volta; sem carro alugado' },
];
export const nomeTransporte = (t?: MeioTransporte | null) => TRANSPORTES.find(x => x.valor === (t ?? 'Planilha'))?.nome ?? 'Automático';
export const precisaDistancia = (t?: MeioTransporte | null) => t === 'CarroAlugado' || t === 'Onibus';

export interface LinhaRejeitada { linha: number; motivo: string; conteudo: string; }
export interface CorrecaoAplicada { linha: number; campo: string; de: string; para: string; }
export interface ResultadoImportacaoUnidades {
  unidades: UnidadeEntrada[];
  linhasOrigem: number[];
  rejeitadas: LinhaRejeitada[];
  correcoes: CorrecaoAplicada[];
  colunasDetectadas: Record<string, string>;
  cabecalhoDetectado: boolean;
  linhasLidas: number;
  ignoradasSemQuantidade: number;
  cepsEncontrados: number;
  cepsNaoEncontrados: number;
}
export interface ColunaOrigem { indice: number; nome: string; exemplos: string[]; }
export interface CampoDestino { id: string; nome: string; obrigatorio: boolean; dica: string; }
export interface AnaliseImportacao {
  linhas: string[][];
  cabecalhoDetectado: boolean;
  colunas: ColunaOrigem[];
  campos: CampoDestino[];
  mapaSugerido: Record<string, number>;
}
export interface InterpretarUnidadesRequest {
  linhas: string[][];
  mapa: Record<string, number>;
  temCabecalho: boolean;
  tecnicosPadrao: number | null;
  semCidade: TipoLocalidade;
  buscarCep: boolean;
}

export interface MembroPolo { indice: number; descricao: string; cidade: string; uf: string; itens: number; km: number; }
export interface PoloResultado { nome: string; sede: MembroPolo; satelites: MembroPolo[]; itens: number; tecnicos: number; diasTrabalho: number; }
export interface ParadaRota { ordem: number; indice: number; descricao: string; cidade: string; uf: string; kmTrecho: number; }
export interface RotaResultado { origem: string; paradas: ParadaRota[]; kmVolta: number; totalKm: number; kmSemRota: number; aplicadaNoCusto: boolean; }
export interface LogisticaResultado {
  raioKm: number; polos: PoloResultado[]; rota?: RotaResultado | null;
  pesquisasReaproveitadas: number; cidadesSemCoordenada: number; observacoes: string[];
}

/** Técnicos usados no cálculo da unidade (sede de polo: a equipe do polo; satélite: 0). */
export function tecnicosDaUnidade(u: { entrada: { qtdeTecnicos: number }; resultado: { tecnicos?: number }; atendidaPeloPolo?: boolean }): number {
  return u.resultado.tecnicos || u.atendidaPeloPolo ? (u.resultado.tecnicos ?? 0) : u.entrada.qtdeTecnicos;
}
