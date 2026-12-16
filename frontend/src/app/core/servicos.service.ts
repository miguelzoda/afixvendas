import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  CalculoServicosRequest,
  CalculoServicosResponse,
  CargoMdoDto,
  EmpresaCnpjDto,
  ItemCatalogoCivilDto,
  ItemCatalogoPlacaDto,
  MatrizSetorPorteDto,
  OrcamentoServicoDetalheDto,
  OrcamentoServicoResumoDto,
  ParametrosComerciaisServicosDto,
  SnapshotReferenciasServicosDto,
} from './servicos.models';

@Injectable({ providedIn: 'root' })
export class ServicosService {
  private readonly http = inject(HttpClient);

  consultarCnpj(cnpj: string): Promise<EmpresaCnpjDto> {
    const digitos = cnpj.replace(/\D/g, '');
    return firstValueFrom(this.http.get<EmpresaCnpjDto>(`/api/v1/servicos/cnpj/${digitos}`));
  }

  referencias(): Promise<SnapshotReferenciasServicosDto> {
    return firstValueFrom(this.http.get<SnapshotReferenciasServicosDto>('/api/v1/servicos/referencias'));
  }

  calcular(req: CalculoServicosRequest): Promise<CalculoServicosResponse> {
    return firstValueFrom(this.http.post<CalculoServicosResponse>('/api/v1/servicos/calcular', req));
  }

  listarOrcamentos(filtros?: { busca?: string; ano?: number | null; status?: string }): Promise<OrcamentoServicoResumoDto[]> {
    let params = new HttpParams();
    if (filtros?.busca?.trim()) params = params.set('busca', filtros.busca.trim());
    if (filtros?.ano && filtros.ano > 0) params = params.set('ano', String(filtros.ano));
    if (filtros?.status) params = params.set('status', filtros.status);
    return firstValueFrom(this.http.get<OrcamentoServicoResumoDto[]>('/api/v1/servicos/orcamentos', { params }));
  }

  obterOrcamento(id: string): Promise<OrcamentoServicoDetalheDto> {
    return firstValueFrom(this.http.get<OrcamentoServicoDetalheDto>(`/api/v1/servicos/orcamentos/${id}`));
  }

  salvarOrcamento(req: CalculoServicosRequest, id?: string | null): Promise<OrcamentoServicoDetalheDto> {
    const qs = id ? `?id=${encodeURIComponent(id)}` : '';
    return firstValueFrom(this.http.post<OrcamentoServicoDetalheDto>(`/api/v1/servicos/orcamentos${qs}`, req));
  }

  duplicarRevisao(id: string): Promise<OrcamentoServicoDetalheDto> {
    return firstValueFrom(this.http.post<OrcamentoServicoDetalheDto>(`/api/v1/servicos/orcamentos/${id}/duplicar`, {}));
  }

  solicitarAprovacao(id: string): Promise<OrcamentoServicoResumoDto> {
    return firstValueFrom(this.http.post<OrcamentoServicoResumoDto>(`/api/v1/servicos/orcamentos/${id}/solicitar-aprovacao`, {}));
  }

  aprovar(id: string): Promise<OrcamentoServicoResumoDto> {
    return firstValueFrom(this.http.post<OrcamentoServicoResumoDto>(`/api/v1/servicos/orcamentos/${id}/aprovar`, {}));
  }

  excluirOrcamento(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/v1/servicos/orcamentos/${id}`));
  }

  // ---- Parâmetros Admin ----
  atualizarComercial(dto: ParametrosComerciaisServicosDto): Promise<ParametrosComerciaisServicosDto> {
    return firstValueFrom(this.http.put<ParametrosComerciaisServicosDto>('/api/v1/parametros/servicos/comercial', dto));
  }

  atualizarCargo(id: number, dto: CargoMdoDto): Promise<CargoMdoDto> {
    return firstValueFrom(this.http.put<CargoMdoDto>(`/api/v1/parametros/servicos/cargos/${id}`, dto));
  }

  atualizarMatriz(id: number, dto: MatrizSetorPorteDto): Promise<MatrizSetorPorteDto> {
    return firstValueFrom(this.http.put<MatrizSetorPorteDto>(`/api/v1/parametros/servicos/matriz/${id}`, dto));
  }

  criarPlaca(dto: ItemCatalogoPlacaDto): Promise<ItemCatalogoPlacaDto> {
    return firstValueFrom(this.http.post<ItemCatalogoPlacaDto>('/api/v1/parametros/servicos/placas', dto));
  }

  atualizarPlaca(id: number, dto: ItemCatalogoPlacaDto): Promise<ItemCatalogoPlacaDto> {
    return firstValueFrom(this.http.put<ItemCatalogoPlacaDto>(`/api/v1/parametros/servicos/placas/${id}`, dto));
  }

  excluirPlaca(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/v1/parametros/servicos/placas/${id}`));
  }

  restaurarPadroesPlacas(): Promise<ItemCatalogoPlacaDto[]> {
    return firstValueFrom(this.http.post<ItemCatalogoPlacaDto[]>('/api/v1/parametros/servicos/placas/restaurar-padroes', {}));
  }

  criarCivil(dto: ItemCatalogoCivilDto): Promise<ItemCatalogoCivilDto> {
    return firstValueFrom(this.http.post<ItemCatalogoCivilDto>('/api/v1/parametros/servicos/civil', dto));
  }

  atualizarCivil(id: number, dto: ItemCatalogoCivilDto): Promise<ItemCatalogoCivilDto> {
    return firstValueFrom(this.http.put<ItemCatalogoCivilDto>(`/api/v1/parametros/servicos/civil/${id}`, dto));
  }
}
