import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AtualizarProjetoCompraRequest,
  CriarLancamentoCompraRequest,
  CriarProjetoCompraRequest,
  DashboardComprasDto,
  HistoricoClienteComprasDto,
  ProjetoCompraDetalheDto,
  ProjetoCompraResumoDto,
  ResultadoSyncAppTecnicosDto,
  StatusAppDespesasDto,
  StatusProjetoCompra,
} from './compras.models';

@Injectable({ providedIn: 'root' })
export class ComprasService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/compras';

  listarProjetos(busca?: string, status?: StatusProjetoCompra | ''): Promise<ProjetoCompraResumoDto[]> {
    let params = new HttpParams();
    if (busca?.trim()) params = params.set('busca', busca.trim());
    if (status) params = params.set('status', status);
    return firstValueFrom(this.http.get<ProjetoCompraResumoDto[]>(`${this.base}/projetos`, { params }));
  }

  obterProjeto(id: string): Promise<ProjetoCompraDetalheDto> {
    return firstValueFrom(this.http.get<ProjetoCompraDetalheDto>(`${this.base}/projetos/${id}`));
  }

  criarProjeto(req: CriarProjetoCompraRequest): Promise<ProjetoCompraDetalheDto> {
    return firstValueFrom(this.http.post<ProjetoCompraDetalheDto>(`${this.base}/projetos`, req));
  }

  atualizarProjeto(id: string, req: AtualizarProjetoCompraRequest): Promise<ProjetoCompraDetalheDto> {
    return firstValueFrom(this.http.patch<ProjetoCompraDetalheDto>(`${this.base}/projetos/${id}`, req));
  }

  lancarDespesa(projetoId: string, req: CriarLancamentoCompraRequest): Promise<ProjetoCompraDetalheDto> {
    return firstValueFrom(this.http.post<ProjetoCompraDetalheDto>(`${this.base}/projetos/${projetoId}/lancamentos`, req));
  }

  excluirLancamento(projetoId: string, lancamentoId: string): Promise<ProjetoCompraDetalheDto> {
    return firstValueFrom(this.http.delete<ProjetoCompraDetalheDto>(`${this.base}/projetos/${projetoId}/lancamentos/${lancamentoId}`));
  }

  sincronizarApp(projetoId: string): Promise<ResultadoSyncAppTecnicosDto> {
    return firstValueFrom(this.http.post<ResultadoSyncAppTecnicosDto>(`${this.base}/projetos/${projetoId}/sincronizar-app`, {}));
  }

  statusAppDespesas(): Promise<StatusAppDespesasDto> {
    return firstValueFrom(this.http.get<StatusAppDespesasDto>(`${this.base}/app-despesas/status`));
  }

  testarAppDespesas(): Promise<{ ok: boolean; mensagem: string }> {
    return firstValueFrom(this.http.post<{ ok: boolean; mensagem: string }>(`${this.base}/app-despesas/testar`, {}));
  }

  obterDashboard(filtros?: {
    status?: StatusProjetoCompra | '';
    cliente?: string;
    meses?: number | null;
  }): Promise<DashboardComprasDto> {
    let params = new HttpParams();
    if (filtros?.status) params = params.set('status', filtros.status);
    if (filtros?.cliente?.trim()) params = params.set('cliente', filtros.cliente.trim());
    if (filtros?.meses && filtros.meses > 0) params = params.set('meses', String(filtros.meses));
    return firstValueFrom(this.http.get<DashboardComprasDto>(`${this.base}/dashboard`, { params }));
  }

  obterHistoricoCliente(projetoId: string): Promise<HistoricoClienteComprasDto> {
    return firstValueFrom(this.http.get<HistoricoClienteComprasDto>(`${this.base}/projetos/${projetoId}/historico-cliente`));
  }
}
