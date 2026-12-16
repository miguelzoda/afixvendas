export interface LinhaMemoria {
  item: string;
  calculo: string;
  resultado: string;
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
