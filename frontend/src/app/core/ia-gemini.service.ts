import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  ConfigurarGeminiRequest,
  CotarViagemIaRequest,
  CotarViagemIaResponse,
  EscopoExtraidoIaResponse,
  PainelGeminiDto,
  ResultadoTesteGeminiDto,
  StatusGeminiDto,
} from './ia-gemini.models';

@Injectable({ providedIn: 'root' })
export class IaGeminiService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/ia';

  painelGemini(): Promise<PainelGeminiDto> {
    return firstValueFrom(this.http.get<PainelGeminiDto>(`${this.base}/gemini`));
  }

  configurarGemini(req: ConfigurarGeminiRequest): Promise<StatusGeminiDto> {
    return firstValueFrom(this.http.put<StatusGeminiDto>(`${this.base}/gemini/config`, req));
  }

  removerChaveGemini(): Promise<StatusGeminiDto> {
    return firstValueFrom(this.http.delete<StatusGeminiDto>(`${this.base}/gemini/chave`));
  }

  testarGemini(): Promise<ResultadoTesteGeminiDto> {
    return firstValueFrom(this.http.post<ResultadoTesteGeminiDto>(`${this.base}/gemini/testar`, {}));
  }

  cotarViagem(req: CotarViagemIaRequest): Promise<CotarViagemIaResponse> {
    return firstValueFrom(this.http.post<CotarViagemIaResponse>(`${this.base}/cotar-viagem`, req));
  }

  extrairEscopo(textoBruto: string): Promise<EscopoExtraidoIaResponse> {
    return firstValueFrom(this.http.post<EscopoExtraidoIaResponse>(`${this.base}/extrair-escopo`, { textoBruto }));
  }
}
