import { LinhaMemoria } from './models';

export type TipoInventario = 'Estoque' | 'Ativo';
export type TipoLocalInventario = 'Simples' | 'Complexo' | 'Desorganizado' | 'Risco';
export type VariavelResolvida = 'Inventariantes' | 'Dias';
export type BaseCusto = 'Hora' | 'Dia';

export interface ClienteInventario {
  nome?: string | null;
  cnpj?: string | null;
  contatoNome?: string | null;
  contatoEmail?: string | null;
  contatoTelefone?: string | null;
}

export interface PremissasInventario {
  fatorGrande: number;
  fatorPesagem: number;
  contagens: number;
  pctDivergencia: number;
  fatorTerceira: number;
  horasPagas: number;
  horasEfetivas: number;
  contadoresPorLider: number;
  contingencia: number;
  impostos: number;
  margem: number;
}

export interface CustosInventario {
  base: BaseCusto;
  inventariante: number;
  lider?: number | null;
  coordenador?: number | null;
  analista?: number | null;
}

export interface InventarioEstoqueRequest {
  titulo?: string | null;
  cliente: ClienteInventario;
  tipo: TipoInventario;
  skus: number;
  itens: number;
  locais: number;
  galpoesPorLocal: number;
  pctGrande: number;
  pctPequeno: number;
  pctPesagem: number;
  tipoLocal: TipoLocalInventario;
  produtividadeSku: number;
  dias: number;
  inventariantes: number;
  resolver: VariavelResolvida;
  custos: CustosInventario;
  premissas: PremissasInventario;
}

export interface EtapaContagem { nome: string; skus: number; produtividade: number; horasHomem: number; }
export interface DiaCronograma { dia: number; etapas: string[]; horasHomem: number; capacidade: number; }
export interface FuncaoEquipe { funcao: string; quantidade: number; custoUnitario: number; baseUnitario: string; custoTotal: number; }

export interface InventarioEstoqueResponse {
  entrada: InventarioEstoqueRequest;
  produtividadeEfetiva: number;
  pecasPorSku: number;
  etapas: EtapaContagem[];
  horasHomemProdutivas: number;
  dias: number;
  inventariantes: number;
  lideres: number;
  coordenadores: number;
  analistas: number;
  totalPessoas: number;
  horasHomemPagas: number;
  ocupacaoEquipe: number;
  cronograma: DiaCronograma[];
  equipe: FuncaoEquipe[];
  custoMaoDeObra: number;
  pctAcrescimoLocal: number;
  acrescimoLocal: number;
  contingenciaValor: number;
  custoTotal: number;
  margemValor: number;
  impostosValor: number;
  precoCliente: number;
  precoPorSku: number;
  precoPorItem: number;
  precoPorDia: number;
  pendenteAnaliseGlauco: boolean;
  avisos: string[];
  memoria: LinhaMemoria[];
  calculadoEm: string;
}

export interface InventarioResumo {
  id: string;
  titulo: string;
  cliente: string;
  skus: number;
  dias: number;
  inventariantes: number;
  precoCliente: number;
  pendenteAnalise: boolean;
  criadoEm: string;
}

export interface EmpresaCnpj {
  cnpj: string;
  razaoSocial: string;
  nomeFantasia?: string | null;
  cidade?: string | null;
  uf?: string | null;
  telefone?: string | null;
  email?: string | null;
  situacao?: string | null;
}

export const TIPOS_LOCAL: { valor: TipoLocalInventario; nome: string; icone: string; dica: string }[] = [
  { valor: 'Simples', nome: 'Simples', icone: 'check_circle', dica: 'Endereçado e organizado — sem acréscimo' },
  { valor: 'Complexo', nome: 'Complexo (+20%)', icone: 'account_tree', dica: 'Muitos endereços, níveis altos ou difícil acesso — +20% no custo' },
  { valor: 'Desorganizado', nome: 'Desorganizado (+35%)', icone: 'warning', dica: 'Itens misturados, sem endereçamento — +35% no custo' },
  { valor: 'Risco', nome: 'De risco', icone: 'gpp_maybe', dica: 'Área de risco — o valor precisa da análise do Glauco' },
];

export const PREMISSAS_PADRAO: PremissasInventario = {
  fatorGrande: 0.6, fatorPesagem: 0.4, contagens: 3, pctDivergencia: 0.1, fatorTerceira: 0.5,
  horasPagas: 8, horasEfetivas: 6.5, contadoresPorLider: 9, contingencia: 0, impostos: 0.18, margem: 0.2,
};

export function novoInventario(): InventarioEstoqueRequest {
  return {
    titulo: '', cliente: {}, tipo: 'Estoque', skus: 0, itens: 0, locais: 1, galpoesPorLocal: 1,
    pctGrande: 0, pctPequeno: 100, pctPesagem: 0, tipoLocal: 'Simples', produtividadeSku: 80,
    dias: 3, inventariantes: 1, resolver: 'Inventariantes',
    custos: { base: 'Hora', inventariante: 160 }, premissas: { ...PREMISSAS_PADRAO },
  };
}
