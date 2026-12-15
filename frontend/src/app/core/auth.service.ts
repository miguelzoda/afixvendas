import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

export type PerfilUsuario = 'Admin' | 'Comercial' | 'Compras';

export interface UsuarioResumo {
  id: string;
  nome: string;
  email: string;
  perfil: PerfilUsuario;
  ativo: boolean;
  criadoEm: string;
  ultimoAcessoEm?: string | null;
}

export interface LoginResponse {
  token: string;
  expiraEm: string;
  usuario: UsuarioResumo;
}

export interface CriarUsuarioRequest {
  nome: string;
  email: string;
  senha: string;
  perfil: PerfilUsuario;
}

export interface AtualizarUsuarioRequest {
  nome: string;
  perfil: PerfilUsuario;
  ativo: boolean;
  novaSenha?: string | null;
}

const TOKEN_KEY = 'afixvendas_token';
const USER_KEY = 'afixvendas_user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly _usuario = signal<UsuarioResumo | null>(this.lerUsuarioSalvo());
  private readonly _token = signal<string | null>(this.lerTokenSalvo());

  readonly usuario = this._usuario.asReadonly();
  readonly token = this._token.asReadonly();
  readonly estaAutenticado = computed(() => Boolean(this._token() && this._usuario()));
  readonly ehAdmin = computed(() => this._usuario()?.perfil === 'Admin');
  readonly ehComercial = computed(() => this._usuario()?.perfil === 'Comercial' || this._usuario()?.perfil === 'Admin');
  readonly ehCompras = computed(() => this._usuario()?.perfil === 'Compras' || this._usuario()?.perfil === 'Admin');

  async login(email: string, senha: string): Promise<UsuarioResumo> {
    const res = await firstValueFrom(
      this.http.post<LoginResponse>('/api/v1/auth/login', { email, senha }),
    );
    localStorage.setItem(TOKEN_KEY, res.token);
    localStorage.setItem(USER_KEY, JSON.stringify(res.usuario));
    this._token.set(res.token);
    this._usuario.set(res.usuario);
    return res.usuario;
  }

  logout(redirecionar = true): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this._token.set(null);
    this._usuario.set(null);
    if (redirecionar) {
      void this.router.navigate(['/login']);
    }
  }

  rotaInicial(): string {
    return this._usuario()?.perfil === 'Compras' ? '/compras' : '/';
  }

  listarUsuarios(): Promise<UsuarioResumo[]> {
    return firstValueFrom(this.http.get<UsuarioResumo[]>('/api/v1/auth/usuarios'));
  }

  criarUsuario(req: CriarUsuarioRequest): Promise<UsuarioResumo> {
    return firstValueFrom(this.http.post<UsuarioResumo>('/api/v1/auth/usuarios', req));
  }

  atualizarUsuario(id: string, req: AtualizarUsuarioRequest): Promise<UsuarioResumo> {
    return firstValueFrom(this.http.put<UsuarioResumo>(`/api/v1/auth/usuarios/${id}`, req));
  }

  private lerTokenSalvo(): string | null {
    return localStorage.getItem(TOKEN_KEY);
  }

  private lerUsuarioSalvo(): UsuarioResumo | null {
    const raw = localStorage.getItem(USER_KEY);
    if (!raw) return null;
    try {
      return JSON.parse(raw) as UsuarioResumo;
    } catch {
      return null;
    }
  }
}
