import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule],
  template: `
    <div class="login-wrap">
      <mat-card class="login-card">
        <div class="login-marca">
          <span class="ponto" aria-hidden="true"></span>
          <span>AFIXCODE</span>
        </div>
        <h1>AfixVendas</h1>
        <p class="muted subtitulo">Entre com seu usuário corporativo.</p>

        @if (erro()) {
          <div class="alerta erro" role="alert">
            <mat-icon>error</mat-icon>
            <span>{{ erro() }}</span>
          </div>
        }

        <form (ngSubmit)="entrar()" class="login-form">
          <mat-form-field appearance="outline">
            <mat-label>Usuário ou e-mail</mat-label>
            <input matInput type="text" name="email" [(ngModel)]="email" required autocomplete="username" autofocus />
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Senha</mat-label>
            <input matInput [type]="mostrarSenha() ? 'text' : 'password'" name="senha" [(ngModel)]="senha" required autocomplete="current-password" />
            <button mat-icon-button matSuffix type="button" (click)="mostrarSenha.set(!mostrarSenha())" aria-label="Alternar visibilidade da senha">
              <mat-icon>{{ mostrarSenha() ? 'visibility_off' : 'visibility' }}</mat-icon>
            </button>
          </mat-form-field>

          <button mat-flat-button color="primary" type="submit" class="btn-entrar" [disabled]="carregando()">
            {{ carregando() ? 'Entrando...' : 'Entrar' }}
          </button>
        </form>
      </mat-card>
    </div>
  `,
  styles: [`
    .login-wrap {
      min-height: 100dvh;
      box-sizing: border-box;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 16px;
      background: var(--surface-app, #f5f7fa);
    }
    .login-card {
      width: 100%;
      max-width: 390px;
      padding: 24px 24px;
    }
    .login-marca {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      font-size: 0.75rem;
      font-weight: 700;
      letter-spacing: 0.1em;
      color: var(--navy-500, #0b3a66);
      margin-bottom: 10px;
    }
    .ponto {
      width: 10px;
      height: 10px;
      border-radius: 3px;
      background: var(--accent-primary, #17d3ff);
    }
    .subtitulo {
      margin: 0 0 14px;
      font-size: 0.9rem;
    }
    .login-form {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .btn-entrar {
      width: 100%;
      margin-top: 6px;
      background: var(--navy-700, #002449) !important;
      color: #ffffff !important;
    }
  `],
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  email = '';
  senha = '';
  readonly carregando = signal(false);
  readonly mostrarSenha = signal(false);
  readonly erro = signal<string | null>(null);

  async entrar(): Promise<void> {
    this.erro.set(null);
    this.carregando.set(true);
    try {
      await this.auth.login(this.email, this.senha);
      await this.router.navigateByUrl(this.auth.rotaInicial());
    } catch (e: unknown) {
      if (e instanceof HttpErrorResponse) {
        const body = e.error as { erro?: string } | null;
        this.erro.set(body?.erro ?? 'Não foi possível entrar. Verifique e-mail e senha.');
      } else {
        this.erro.set('Erro inesperado ao autenticar.');
      }
    } finally {
      this.carregando.set(false);
    }
  }
}
