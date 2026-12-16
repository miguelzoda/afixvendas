import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  ConfigurarCrmRequest,
  CrmEmpresaDto,
  CrmNegocioDto,
  CrmPublicarPropostaRequest,
  CrmPublicarPropostaResponse,
  CrmReferenciasPropostaDto,
  ResultadoTesteCrmDto,
  StatusCrmConfigDto,
  StatusCrmPublicoDto,
} from './crm.models';

@Injectable({ providedIn: 'root' })
export class CrmService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/crm';

  obterConfig(): Promise<StatusCrmConfigDto> {
    return firstValueFrom(this.http.get<StatusCrmConfigDto>(`${this.base}/config`));
  }

  salvarConfig(req: ConfigurarCrmRequest): Promise<StatusCrmConfigDto> {
    return firstValueFrom(this.http.put<StatusCrmConfigDto>(`${this.base}/config`, req));
  }

  removerToken(): Promise<StatusCrmConfigDto> {
    return firstValueFrom(this.http.delete<StatusCrmConfigDto>(`${this.base}/token`));
  }

  testarConexao(): Promise<ResultadoTesteCrmDto> {
    return firstValueFrom(this.http.post<ResultadoTesteCrmDto>(`${this.base}/testar`, {}));
  }

  statusPublico(): Promise<StatusCrmPublicoDto> {
    return firstValueFrom(this.http.get<StatusCrmPublicoDto>(`${this.base}/status`));
  }

  buscarEmpresas(busca?: string): Promise<CrmEmpresaDto[]> {
    let params = new HttpParams();
    if (busca?.trim()) params = params.set('busca', busca.trim());
    return firstValueFrom(this.http.get<CrmEmpresaDto[]>(`${this.base}/empresas`, { params }));
  }

  listarNegocios(companyId?: string): Promise<CrmNegocioDto[]> {
    let params = new HttpParams();
    if (companyId?.trim()) params = params.set('companyId', companyId.trim());
    return firstValueFrom(this.http.get<CrmNegocioDto[]>(`${this.base}/negocios`, { params }));
  }

  obterReferencias(buscaCatalogo?: string): Promise<CrmReferenciasPropostaDto> {
    let params = new HttpParams();
    if (buscaCatalogo?.trim()) params = params.set('buscaCatalogo', buscaCatalogo.trim());
    return firstValueFrom(this.http.get<CrmReferenciasPropostaDto>(`${this.base}/referencias`, { params }));
  }

  publicarProposta(dealId: string, req: CrmPublicarPropostaRequest): Promise<CrmPublicarPropostaResponse> {
    return firstValueFrom(this.http.post<CrmPublicarPropostaResponse>(`${this.base}/negocios/${encodeURIComponent(dealId)}/propostas`, req));
  }
}
