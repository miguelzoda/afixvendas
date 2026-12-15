import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import {
  EnderecoCep, EstimativaRequest, EstimativaResponse, EstimativaResumo, ImportacaoPlanilha, InfoUf,
  ParametroRegional, ParametrosGerais, ResultadoImportacao, ResultadoImportacaoUnidades, AnaliseImportacao, DistribuicaoTecnicos, InterpretarUnidadesRequest, StatusChave,
} from './models';

const API = '/api/v1';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);
  private ufs$?: Observable<InfoUf[]>;
  private municipios = new Map<string, Observable<string[]>>();

  distribuir(req: EstimativaRequest) {
    return this.http.post<DistribuicaoTecnicos>(`${API}/estimativas/distribuir`, req);
  }
  calcular(req: EstimativaRequest) {
    return this.http.post<EstimativaResponse>(`${API}/estimativas/calcular`, req);
  }
  salvar(req: EstimativaRequest) {
    return this.http.post<EstimativaResponse>(`${API}/estimativas`, req);
  }
  listar(busca?: string) {
    return this.http.get<EstimativaResumo[]>(`${API}/estimativas`, { params: busca ? { busca } : {} });
  }
  obter(id: string) {
    return this.http.get<EstimativaResponse>(`${API}/estimativas/${id}`);
  }
  entrada(id: string) {
    return this.http.get<EstimativaRequest>(`${API}/estimativas/${id}/entrada`);
  }
  excluir(id: string) {
    return this.http.delete<void>(`${API}/estimativas/${id}`);
  }

  gerais() {
    return this.http.get<ParametrosGerais>(`${API}/parametros/gerais`);
  }
  salvarGerais(g: ParametrosGerais) {
    return this.http.put<ParametrosGerais>(`${API}/parametros/gerais`, g);
  }
  regionais() {
    return this.http.get<ParametroRegional[]>(`${API}/parametros/regionais`);
  }
  salvarRegional(r: ParametroRegional) {
    return this.http.put<ParametroRegional>(`${API}/parametros/regionais/${r.id}`, r);
  }
  importar(arquivo: File, aplicar: boolean) {
    const fd = new FormData();
    fd.append('arquivo', arquivo, arquivo.name);
    return this.http.post<ResultadoImportacao>(`${API}/parametros/importar`, fd, { params: { aplicar } });
  }
  importacoes() {
    return this.http.get<ImportacaoPlanilha[]>(`${API}/parametros/importacoes`);
  }
  status() {
    return this.http.get<{ pesquisaOnline: boolean }>(`${API}/parametros/status`);
  }

  analisarUnidadesTexto(texto: string) {
    return this.http.post<AnaliseImportacao>(`${API}/unidades/importar/analisar/texto`, { texto });
  }
  analisarUnidadesArquivo(arquivo: File) {
    const fd = new FormData();
    fd.append('arquivo', arquivo, arquivo.name);
    return this.http.post<AnaliseImportacao>(`${API}/unidades/importar/analisar/arquivo`, fd);
  }
  interpretarUnidades(req: InterpretarUnidadesRequest) {
    return this.http.post<ResultadoImportacaoUnidades>(`${API}/unidades/importar/interpretar`, req);
  }
  importarUnidadesTexto(texto: string) {
    return this.http.post<ResultadoImportacaoUnidades>(`${API}/unidades/importar/texto`, { texto });
  }
  importarUnidadesArquivo(arquivo: File) {
    const fd = new FormData();
    fd.append('arquivo', arquivo, arquivo.name);
    return this.http.post<ResultadoImportacaoUnidades>(`${API}/unidades/importar/arquivo`, fd);
  }
  readonly urlModeloUnidades = `${API}/unidades/modelo`;

  statusChave() {
    return this.http.get<StatusChave>(`${API}/parametros/pesquisa-online`);
  }
  salvarChave(chave: string) {
    return this.http.put<StatusChave>(`${API}/parametros/pesquisa-online`, { chave });
  }
  removerChave() {
    return this.http.delete<StatusChave>(`${API}/parametros/pesquisa-online`);
  }

  ufs() {
    return (this.ufs$ ??= this.http.get<InfoUf[]>(`${API}/localidades/ufs`).pipe(shareReplay(1)));
  }
  municipiosDe(uf: string) {
    if (!this.municipios.has(uf))
      this.municipios.set(uf, this.http.get<string[]>(`${API}/localidades/ufs/${uf}/municipios`).pipe(shareReplay(1)));
    return this.municipios.get(uf)!;
  }
  cep(cep: string) {
    return this.http.get<EnderecoCep>(`${API}/localidades/cep/${encodeURIComponent(cep)}`);
  }
}

export function mensagemErro(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    const corpo = e.error;
    if (corpo?.detalhes?.length) return `${corpo.erro}: ${corpo.detalhes.join(' ')}`;
    if (corpo?.erro) return corpo.erro;
    if (corpo?.errors) return Object.values(corpo.errors).flat().join(' ');
    if (e.status === 0) return 'Servidor indisponível.';
    return `Erro ${e.status}`;
  }
  return String(e);
}
