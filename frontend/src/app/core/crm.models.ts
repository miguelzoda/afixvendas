export interface StatusCrmConfigDto {
  configurada: boolean;
  baseUrl: string;
  ambiente: 'teste' | 'producao';
  finalToken?: string | null;
  atualizadaEm?: string | null;
}

export interface StatusCrmPublicoDto {
  configurada: boolean;
  ambiente: 'teste' | 'producao';
}

export interface ConfigurarCrmRequest {
  baseUrl?: string | null;
  token?: string | null;
  ambiente?: 'teste' | 'producao' | null;
}

export interface ResultadoTesteCrmDto {
  ok: boolean;
  ambiente: string;
  mensagem: string;
  latenciaMs: number;
}

export interface CrmEmpresaDto {
  id: string;
  nome: string;
  cnpj?: string | null;
  cidade?: string | null;
  uf?: string | null;
}

export interface CrmNegocioDto {
  id: string;
  titulo: string;
  status?: string | null;
  companyId?: string | null;
  empresaNome?: string | null;
  valor?: number | null;
  etapa?: string | null;
}

export interface CrmOpcaoSimplesDto {
  id: string;
  nome: string;
  precoPadrao?: number | null;
  unidade?: string | null;
}

export interface CrmReferenciasPropostaDto {
  modelos: CrmOpcaoSimplesDto[];
  formasPagamento: CrmOpcaoSimplesDto[];
  catalogo: CrmOpcaoSimplesDto[];
}

export interface CrmItemPropostaInput {
  catalogItemId: string;
  quantity: number;
  discountPercent: number;
  unitPrice: number;
  durationMonths?: number | null;
}

export interface CrmPublicarPropostaRequest {
  modelId?: string | null;
  paymentFormId?: string | null;
  validityDays: number;
  notes?: string | null;
  gerarLinkPublico: boolean;
  registrarNotaResumo: boolean;
  orcamentoServicoId?: string | null;
  items: CrmItemPropostaInput[];
}

export interface CrmPublicarPropostaResponse {
  proposalId: string;
  linkPublico?: string | null;
  ambiente: string;
  mensagem: string;
}
