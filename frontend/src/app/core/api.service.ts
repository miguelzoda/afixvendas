import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { ParametroRegional } from './models';

const API = '/api/v1';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  regionais() {
    return this.http.get<ParametroRegional[]>(`${API}/parametros/regionais`);
  }

  salvarRegional(r: ParametroRegional) {
    return this.http.put<ParametroRegional>(`${API}/parametros/regionais/${r.id}`, r);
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
