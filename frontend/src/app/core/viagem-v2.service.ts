import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  CalculoViagemV2Request,
  CalculoViagemV2Response,
  MunicipioBuscaDto,
  ParametrosViagemV2Dto,
  UnidadeViagemV2Input,
} from './viagem-v2.models';

export interface ResultadoImportacaoViagemDto {
  unidades: UnidadeViagemV2Input[];
  totalItens: number;
  linhasLidas: number;
  ignoradasSemQuantidade: number;
  rejeitadas: { linha: number; motivo: string; conteudo: string }[];
  correcoes: { linha: number; campo: string; de: string; para: string }[];
}

@Injectable({ providedIn: 'root' })
export class ViagemV2Service {
  private readonly http = inject(HttpClient);

  buscarMunicipios(termo: string, uf?: string): Promise<MunicipioBuscaDto[]> {
    let params = new HttpParams().set('termo', termo).set('limite', '15');
    if (uf) params = params.set('uf', uf);
    return firstValueFrom(this.http.get<MunicipioBuscaDto[]>('/api/v1/localidades/buscar', { params }));
  }

  obterParametros(): Promise<ParametrosViagemV2Dto> {
    return firstValueFrom(this.http.get<ParametrosViagemV2Dto>('/api/v1/viagem/parametros'));
  }

  atualizarParametros(dto: ParametrosViagemV2Dto): Promise<ParametrosViagemV2Dto> {
    return firstValueFrom(this.http.put<ParametrosViagemV2Dto>('/api/v1/viagem/parametros', dto));
  }

  calcular(req: CalculoViagemV2Request): Promise<CalculoViagemV2Response> {
    return firstValueFrom(this.http.post<CalculoViagemV2Response>('/api/v1/viagem/calcular', req));
  }

  exportarExcel(req: CalculoViagemV2Request): Promise<Blob> {
    return firstValueFrom(
      this.http.post('/api/v1/viagem/exportar/excel', req, { responseType: 'blob' }),
    );
  }

  importarPlanilha(arquivo: File): Promise<ResultadoImportacaoViagemDto> {
    const form = new FormData();
    form.append('arquivo', arquivo);
    return firstValueFrom(this.http.post<ResultadoImportacaoViagemDto>('/api/v1/viagem/importar-planilha', form));
  }

  baixarModeloImportacao(): Promise<Blob> {
    return firstValueFrom(
      this.http.get('/api/v1/viagem/importar-modelo', { responseType: 'blob' }),
    );
  }
}
