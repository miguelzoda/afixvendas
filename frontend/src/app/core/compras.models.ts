export type CategoriaCompra =
  | 'Aereo'
  | 'Hospedagem'
  | 'VeiculoCombustivel'
  | 'Alimentacao'
  | 'PlacasInsumos'
  | 'Outros';

export type StatusProjetoCompra = 'Aberto' | 'EmExecucao' | 'Encerrado';
export type OrigemLancamentoCompra = 'Compras' | 'AppTecnicos';

export interface CaixinhaBudgetDto {
  categoria: CategoriaCompra;
  rotulo: string;
  orcado: number;
  realizadoCompras: number;
  realizadoAppTecnicos: number;
  realizadoTotal: number;
  saldo: number;
  percentualConsumido: number;
  semaforo: 'Verde' | 'Amarelo' | 'Vermelho';
}

export interface LancamentoCompraDto {
  id: string;
  categoria: CategoriaCompra;
  categoriaRotulo: string;
  dataDespesa: string;
  descricao: string;
  fornecedor?: string | null;
  valor: number;
  numeroNfOuRecibo?: string | null;
  observacao?: string | null;
  justificativaEstouro?: string | null;
  origem: OrigemLancamentoCompra;
  idExterno?: string | null;
  lancadoPor: string;
  criadoEm: string;
}

export interface ProjetoCompraResumoDto {
  id: string;
  orcamentoServicoId?: string | null;
  codigoProjeto?: string | null;
  crmDealId?: string | null;
  titulo: string;
  clienteNome: string;
  clienteCnpj?: string | null;
  status: StatusProjetoCompra;
  totalOrcado: number;
  totalRealizado: number;
  saldoGlobal: number;
  percentualConsumido: number;
  quantidadeLancamentos: number;
  atualizadoEm: string;
}

export interface ProjetoCompraDetalheDto {
  resumo: ProjetoCompraResumoDto;
  caixinhas: CaixinhaBudgetDto[];
  lancamentos: LancamentoCompraDto[];
}

export interface CriarProjetoCompraRequest {
  titulo: string;
  clienteNome: string;
  clienteCnpj?: string | null;
  codigoProjeto?: string | null;
  orcamentoServicoId?: string | null;
  crmDealId?: string | null;
  budgetAereo: number;
  budgetHospedagem: number;
  budgetVeiculoCombustivel: number;
  budgetAlimentacao: number;
  budgetPlacasInsumos: number;
  budgetOutros: number;
}

export interface AtualizarProjetoCompraRequest {
  codigoProjeto?: string | null;
  status?: StatusProjetoCompra | null;
  budgetAereo?: number | null;
  budgetHospedagem?: number | null;
  budgetVeiculoCombustivel?: number | null;
  budgetAlimentacao?: number | null;
  budgetPlacasInsumos?: number | null;
  budgetOutros?: number | null;
}

export interface CriarLancamentoCompraRequest {
  categoria: CategoriaCompra;
  dataDespesa: string;
  descricao: string;
  fornecedor?: string | null;
  valor: number;
  numeroNfOuRecibo?: string | null;
  observacao?: string | null;
  justificativaEstouro?: string | null;
}

export interface ResultadoSyncAppTecnicosDto {
  conectado: boolean;
  importados: number;
  atualizados: number;
  ignorados: number;
  mensagem: string;
  projeto?: ProjetoCompraDetalheDto | null;
}

export interface StatusAppDespesasDto {
  configurada: boolean;
  origem: string;
}
