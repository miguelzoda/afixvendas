import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AlocacaoLogisticaDto,
  CriarRequisicaoLogisticaRequest,
  DashboardLogisticaDto,
  ImportarVendaLogisticaRequest,
  MoverAlocacaoLogisticaRequest,
  RequisicaoCompraLogisticaDto,
  ResultadoImportacaoVendaLogisticaDto,
  SalvarAlocacaoLogisticaRequest,
  SalvarTecnicoLogisticaRequest,
  StatusAlocacaoLogistica,
  StatusRequisicaoLogistica,
  TecnicoCapacidadeDto,
  VendaDisponivelLogisticaDto,
} from './logistica.models';

@Injectable({ providedIn: 'root' })
export class LogisticaService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/logistica';

  obterDashboard(filtros?: {
    horizonteDias?: number;
    uf?: string;
    status?: StatusAlocacaoLogistica | '';
  }): Promise<DashboardLogisticaDto> {
    let params = new HttpParams();
    if (filtros?.horizonteDias) params = params.set('horizonteDias', String(filtros.horizonteDias));
    if (filtros?.uf?.trim()) params = params.set('uf', filtros.uf.trim().toUpperCase());
    if (filtros?.status) params = params.set('status', filtros.status);
    return firstValueFrom(this.http.get<DashboardLogisticaDto>(`${this.base}/dashboard`, { params }));
  }

  listarEquipe(): Promise<TecnicoCapacidadeDto[]> {
    return firstValueFrom(this.http.get<TecnicoCapacidadeDto[]>(`${this.base}/equipe`));
  }

  criarTecnico(req: SalvarTecnicoLogisticaRequest): Promise<TecnicoCapacidadeDto> {
    return firstValueFrom(this.http.post<TecnicoCapacidadeDto>(`${this.base}/equipe`, req));
  }

  atualizarTecnico(id: string, req: SalvarTecnicoLogisticaRequest): Promise<TecnicoCapacidadeDto> {
    return firstValueFrom(this.http.put<TecnicoCapacidadeDto>(`${this.base}/equipe/${id}`, req));
  }

  excluirTecnico(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/equipe/${id}`));
  }

  listarAlocacoes(filtros?: {
    status?: StatusAlocacaoLogistica | '';
    busca?: string;
  }): Promise<AlocacaoLogisticaDto[]> {
    let params = new HttpParams();
    if (filtros?.status) params = params.set('status', filtros.status);
    if (filtros?.busca?.trim()) params = params.set('busca', filtros.busca.trim());
    return firstValueFrom(this.http.get<AlocacaoLogisticaDto[]>(`${this.base}/alocacoes`, { params }));
  }

  criarAlocacao(req: SalvarAlocacaoLogisticaRequest): Promise<AlocacaoLogisticaDto> {
    return firstValueFrom(this.http.post<AlocacaoLogisticaDto>(`${this.base}/alocacoes`, req));
  }

  atualizarAlocacao(id: string, req: SalvarAlocacaoLogisticaRequest): Promise<AlocacaoLogisticaDto> {
    return firstValueFrom(this.http.put<AlocacaoLogisticaDto>(`${this.base}/alocacoes/${id}`, req));
  }

  moverAlocacao(id: string, req: MoverAlocacaoLogisticaRequest): Promise<AlocacaoLogisticaDto> {
    return firstValueFrom(this.http.patch<AlocacaoLogisticaDto>(`${this.base}/alocacoes/${id}/mover`, req));
  }

  excluirAlocacao(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/alocacoes/${id}`));
  }

  listarRequisicoes(filtros?: {
    status?: StatusRequisicaoLogistica | '';
    alocacaoId?: string;
  }): Promise<RequisicaoCompraLogisticaDto[]> {
    let params = new HttpParams();
    if (filtros?.status) params = params.set('status', filtros.status);
    if (filtros?.alocacaoId) params = params.set('alocacaoId', filtros.alocacaoId);
    return firstValueFrom(this.http.get<RequisicaoCompraLogisticaDto[]>(`${this.base}/requisicoes`, { params }));
  }

  criarRequisicao(req: CriarRequisicaoLogisticaRequest): Promise<RequisicaoCompraLogisticaDto> {
    return firstValueFrom(this.http.post<RequisicaoCompraLogisticaDto>(`${this.base}/requisicoes`, req));
  }

  enviarParaCompras(id: string): Promise<RequisicaoCompraLogisticaDto> {
    return firstValueFrom(this.http.post<RequisicaoCompraLogisticaDto>(`${this.base}/requisicoes/${id}/enviar-compras`, {}));
  }

  atualizarStatusRequisicao(
    id: string,
    status: StatusRequisicaoLogistica,
    lancamentoCompraId?: string | null,
  ): Promise<RequisicaoCompraLogisticaDto> {
    return firstValueFrom(
      this.http.patch<RequisicaoCompraLogisticaDto>(`${this.base}/requisicoes/${id}/status`, {
        status,
        lancamentoCompraId: lancamentoCompraId ?? null,
      }),
    );
  }

  excluirRequisicao(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/requisicoes/${id}`));
  }

  listarVendasDisponiveis(): Promise<VendaDisponivelLogisticaDto[]> {
    return firstValueFrom(this.http.get<VendaDisponivelLogisticaDto[]>(`${this.base}/vendas-disponiveis`));
  }

  importarVenda(req: ImportarVendaLogisticaRequest): Promise<ResultadoImportacaoVendaLogisticaDto> {
    return firstValueFrom(this.http.post<ResultadoImportacaoVendaLogisticaDto>(`${this.base}/importar-venda`, req));
  }
}
