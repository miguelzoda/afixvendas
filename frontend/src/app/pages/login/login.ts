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
        <header class="login-header">
          <div class="login-marca">
            <span class="ponto" aria-hidden="true"></span>
            <span>AFIXCODE</span>
          </div>
          <h1>AfixVendas</h1>
          <p class="subtitulo">Acesso corporativo ao sistema comercial</p>
        </header>

        <div class="login-body">
          @if (erro()) {
            <div class="alerta erro" role="alert">
              <mat-icon>error</mat-icon>
              <span>{{ erro() }}</span>
            </div>
          }

          <form (ngSubmit)="entrar()" class="login-form">
            <mat-form-field appearance="outline" class="w-full">
              <mat-label>Usuário ou e-mail</mat-label>
              <input matInput type="text" name="email" [(ngModel)]="email" required autocomplete="username" autofocus />
            </mat-form-field>

            <mat-form-field appearance="outline" class="w-full">
              <mat-label>Senha</mat-label>
              <input matInput [type]="mostrarSenha() ? 'text' : 'password'" name="senha" [(ngModel)]="senha" required autocomplete="current-password" />
              <button mat-icon-button matSuffix type="button" (click)="mostrarSenha.set(!mostrarSenha())" aria-label="Alternar visibilidade da senha">
                <mat-icon>{{ mostrarSenha() ? 'visibility_off' : 'visibility' }}</mat-icon>
              </button>
            </mat-form-field>

            <button mat-flat-button color="primary" type="submit" class="btn-entrar btn-primario" [disabled]="carregando()">
              {{ carregando() ? 'Entrando...' : 'Entrar' }}
            </button>
          </form>
        </div>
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
      padding: 24px 16px;
      background: var(--surface-app, #f5f7fa);
    }
    .login-card {
      width: 100%;
      max-width: 400px;
      padding: 0 !important;
      overflow: hidden;
      border-radius: var(--radius-lg, 16px) !important;
      border: 1px solid var(--border-subtle, #d6dce5);
      box-shadow: var(--shadow-md) !important;
    }
    .login-header {
      background: var(--navy-700, #002449);
      color: var(--text-on-navy, #ffffff);
      padding: 22px 24px 18px;
      border-bottom: 1px solid var(--border-on-navy, rgba(255, 255, 255, 0.14));
    }
    .login-header h1 {
      color: var(--text-on-navy, #ffffff);
      font-size: 1.45rem;
      margin: 0 0 4px;
    }
    .login-marca {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      font-size: 0.7rem;
      font-weight: 700;
      letter-spacing: 0.1em;
      color: var(--text-on-navy-secondary, rgba(255, 255, 255, 0.72));
      margin-bottom: 10px;
    }
    .ponto {
      width: 10px;
      height: 10px;
      border-radius: 3px;
      background: var(--cyan-500, #17d3ff);
    }
    .subtitulo {
      margin: 0;
      font-size: 0.84rem;
      color: var(--text-on-navy-secondary, rgba(255, 255, 255, 0.72));
    }
    .login-body {
      padding: 22px 24px 24px;
      background: var(--surface-card, #ffffff);
    }
    .login-form {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }
    .btn-entrar {
      width: 100%;
      height: 40px !important;
      margin-top: 4px;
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
        this.erro.set(body?.erro ?? 'Não foi possível entrar. Verifique usuário e senha.');
      } else {
        this.erro.set('Erro inesperado ao autenticar.');
      }
    } finally {
      this.carregando.set(false);
    }
  }
}
