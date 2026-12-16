import { CategoriaCompra } from './compras.models';

export type StatusAlocacaoLogistica = 'Planejado' | 'EmCampo' | 'Concluido' | 'Cancelado';
export type StatusRequisicaoLogistica = 'Pendente' | 'EnviadaCompras' | 'Comprada' | 'Cancelada';

export interface SalvarTecnicoLogisticaRequest {
  nome: string;
  cargo: string;
  especialidade: string;
  baseCidade: string;
  baseUf: string;
  ativo: boolean;
  custoDiarioEstimado: number;
  observacoes?: string | null;
}

export interface TecnicoCapacidadeDto {
  id: string;
  nome: string;
  cargo: string;
  especialidade: string;
  baseCidade: string;
  baseUf: string;
  ativo: boolean;
  custoDiarioEstimado: number;
  observacoes?: string | null;
  situacaoHoje: string;
  projetoAtual?: string | null;
  cidadeAtual?: string | null;
  atividadeAtual?: string | null;
  proximoProjeto?: string | null;
  proximoInicio?: string | null;
  diasAlocadosProximos30d: number;
  ocupacaoProximos30dPct: number;
}

export interface MembroAlocacaoDto {
  tecnicoId: string;
  nome: string;
  cargo: string;
}

export interface AlocacaoLogisticaDto {
  id: string;
  projetoCompraId?: string | null;
  codigoProjeto?: string | null;
  tituloProjeto: string;
  clienteNome: string;
  atividade: string;
  cidade: string;
  uf: string;
  lat?: number | null;
  lon?: number | null;
  dataInicio: string;
  dataFim: string;
  status: StatusAlocacaoLogistica;
  observacoes?: string | null;
  membros: MembroAlocacaoDto[];
  requisicoesPendentes: number;
}

export interface SalvarAlocacaoLogisticaRequest {
  tituloProjeto: string;
  clienteNome: string;
  codigoProjeto?: string | null;
  atividade: string;
  cidade: string;
  uf: string;
  dataInicio: string;
  dataFim: string;
  status: StatusAlocacaoLogistica;
  observacoes?: string | null;
  projetoCompraId?: string | null;
  tecnicosIds: string[];
}

export interface MoverAlocacaoLogisticaRequest {
  dataInicio?: string | null;
  dataFim?: string | null;
  status?: StatusAlocacaoLogistica | null;
  tecnicosIds?: string[] | null;
}

export interface CriarRequisicaoLogisticaRequest {
  alocacaoLogisticaId: string;
  categoria: CategoriaCompra;
  descricao: string;
  quantidade: number;
  valorEstimado: number;
  dataNecessidade: string;
  observacao?: string | null;
}

export interface RequisicaoCompraLogisticaDto {
  id: string;
  alocacaoLogisticaId: string;
  tituloProjeto: string;
  clienteNome: string;
  cidadeUf: string;
  projetoCompraId?: string | null;
  lancamentoCompraId?: string | null;
  categoria: CategoriaCompra;
  categoriaRotulo: string;
  descricao: string;
  quantidade: number;
  valorEstimado: number;
  dataNecessidade: string;
  status: StatusRequisicaoLogistica;
  observacao?: string | null;
  criadoPor: string;
  criadoEm: string;
}

export interface CapacidadeSemanalDto {
  semanaRotulo: string;
  inicioSemana: string;
  fimSemana: string;
  tecnicosAlocados: number;
  capacidadeTotal: number;
  ocupacaoPct: number;
  ehPresente: boolean;
  ehPassado: boolean;
}

export interface PinoMapaLogisticaDto {
  alocacaoId: string;
  tituloProjeto: string;
  clienteNome: string;
  atividade: string;
  cidadeUf: string;
  lat: number;
  lon: number;
  status: StatusAlocacaoLogistica;
  dataInicio: string;
  dataFim: string;
  tecnicos: string[];
}

export interface ConflitoAgendaDto {
  tecnicoId: string;
  tecnicoNome: string;
  alocacaoAId: string;
  projetoA: string;
  alocacaoBId: string;
  projetoB: string;
  inicioConflito: string;
  fimConflito: string;
}

export interface AtividadeResumoDto {
  atividade: string;
  projetos: number;
  diasEquipe: number;
}

export interface UfResumoDto {
  uf: string;
  projetos: number;
  tecnicosAlocados: number;
}

export interface DashboardLogisticaDto {
  totalTecnicosAtivos: number;
  tecnicosEmCampoHoje: number;
  tecnicosDisponiveisHoje: number;
  taxaOcupacaoAtualPct: number;
  taxaOcupacaoFutura30dPct: number;
  projetosEmCampoHoje: number;
  projetosPlanejadosFuturo: number;
  projetosConcluidos: number;
  requisicoesPendentesCompras: number;
  valorPendenteCompras: number;
  conflitosCount: number;
  capacidadeSemanal: CapacidadeSemanalDto[];
  porAtividade: AtividadeResumoDto[];
  porUf: UfResumoDto[];
  pinosMapa: PinoMapaLogisticaDto[];
  conflitos: ConflitoAgendaDto[];
}

export interface VendaDisponivelLogisticaDto {
  origem: 'Orcamento' | 'Compras' | string;
  orcamentoServicoId?: string | null;
  projetoCompraId?: string | null;
  titulo: string;
  clienteNome: string;
  clienteCnpj?: string | null;
  codigoProjeto?: string | null;
  status: string;
  anoReferencia: number;
  unidadesViagem: number;
  totalProposta: number;
  totalViagem: number;
  jaImportadaLogistica: boolean;
  atualizadoEm: string;
}

export interface ImportarVendaLogisticaRequest {
  orcamentoServicoId?: string | null;
  projetoCompraId?: string | null;
  dataInicioPrevista?: string | null;
  modoSequencial?: boolean;
}

export interface ResultadoImportacaoVendaLogisticaDto {
  alocacoesCriadas: number;
  mensagem: string;
  alocacoes: AlocacaoLogisticaDto[];
}
