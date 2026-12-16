import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTooltipModule } from '@angular/material/tooltip';
import { AuthService, PerfilUsuario, UsuarioResumo } from '../../core/auth.service';

@Component({
  selector: 'app-usuarios',
  imports: [
    FormsModule, DatePipe,
    MatCardModule, MatFormFieldModule, MatInputModule, MatSelectModule,
    MatButtonModule, MatIconModule, MatSlideToggleModule, MatTooltipModule,
  ],
  template: `
    <div class="page-header">
      <div>
        <div class="page-eyebrow">Administração · Acessos</div>
        <div class="page-title-row">
          <h1>Usuários e Perfis</h1>
        </div>
        <p class="page-sub">Controle de acesso por perfil (Admin, Comercial e Compras).</p>
      </div>
    </div>

    @if (mensagem()) {
      <div class="alerta ok"><mat-icon>check_circle</mat-icon><span>{{ mensagem() }}</span></div>
    }
    @if (erro()) {
      <div class="alerta erro"><mat-icon>error</mat-icon><span>{{ erro() }}</span></div>
    }

    <mat-card appearance="outlined" class="card-pad">
      <h2>Novo usuário</h2>
      <form (ngSubmit)="criar()">
        <div class="g12" style="align-items: center;">
          <mat-form-field appearance="outline" class="c-3">
            <mat-label>Nome</mat-label>
            <input matInput name="nome" [(ngModel)]="novoNome" required />
          </mat-form-field>
          <mat-form-field appearance="outline" class="c-3">
            <mat-label>Usuário ou e-mail</mat-label>
            <input matInput type="text" name="email" [(ngModel)]="novoEmail" required />
          </mat-form-field>
          <mat-form-field appearance="outline" class="c-2">
            <mat-label>Senha (mín. 8)</mat-label>
            <input matInput [type]="mostrarSenha() ? 'text' : 'password'" name="senha" [(ngModel)]="novaSenha" required />
            <button matSuffix mat-icon-button type="button" (click)="mostrarSenha.set(!mostrarSenha())" aria-label="Mostrar ou ocultar senha">
              <mat-icon>{{ mostrarSenha() ? 'visibility_off' : 'visibility' }}</mat-icon>
            </button>
          </mat-form-field>
          <mat-form-field appearance="outline" class="c-2">
            <mat-label>Perfil</mat-label>
            <mat-select name="perfil" [(ngModel)]="novoPerfil">
              <mat-option value="Comercial">Comercial</mat-option>
              <mat-option value="Compras">Compras</mat-option>
              <mat-option value="Admin">Admin</mat-option>
            </mat-select>
          </mat-form-field>
          <div class="c-2">
            <button mat-flat-button color="primary" type="submit" class="btn-primario w-full" [disabled]="salvando()">
              <mat-icon>person_add</mat-icon> Criar
            </button>
          </div>
        </div>
      </form>
    </mat-card>

    <mat-card appearance="outlined" class="card-pad">
      <h2>Cadastrados</h2>
      <div class="tabela-rolagem">
        <table class="dados">
          <thead>
            <tr>
              <th>Nome</th>
              <th>Usuário / E-mail</th>
              <th>Perfil</th>
              <th>Ativo</th>
              <th>Último acesso</th>
            </tr>
          </thead>
          <tbody>
            @for (u of usuarios(); track u.id) {
              <tr>
                <td>{{ u.nome }}</td>
                <td class="mono">{{ u.email }}</td>
                <td>
                  <mat-form-field appearance="outline" class="select-tabela">
                    <mat-select
                      [ngModel]="u.perfil"
                      (ngModelChange)="alterarPerfil(u, $event)"
                      [disabled]="ehProprioUsuario(u)"
                      [matTooltip]="ehProprioUsuario(u) ? 'Você não pode alterar seu próprio perfil' : ''"
                    >
                      <mat-option value="Comercial">Comercial</mat-option>
                      <mat-option value="Compras">Compras</mat-option>
                      <mat-option value="Admin">Admin</mat-option>
                    </mat-select>
                  </mat-form-field>
                </td>
                <td>
                  <mat-slide-toggle
                    [checked]="u.ativo"
                    (change)="alternarAtivo(u, $event.checked)"
                    [disabled]="ehProprioUsuario(u)"
                    [matTooltip]="ehProprioUsuario(u) ? 'Você não pode desativar sua própria conta' : ''"
                  ></mat-slide-toggle>
                </td>
                <td>{{ u.ultimoAcessoEm ? (u.ultimoAcessoEm | date:'dd/MM/yyyy HH:mm') : '—' }}</td>
              </tr>
            } @empty {
              <tr><td colspan="5" class="muted">Nenhum usuário cadastrado.</td></tr>
            }
          </tbody>
        </table>
      </div>
    </mat-card>
  `,
  styles: [`
    .card-pad { padding: 18px !important; margin-bottom: 14px; }
    .select-tabela { width: 155px; margin: 2px 0; }
  `],
})
export class UsuariosPage implements OnInit {
  private readonly auth = inject(AuthService);

  readonly usuarios = signal<UsuarioResumo[]>([]);
  readonly salvando = signal(false);
  readonly mostrarSenha = signal(false);
  readonly mensagem = signal<string | null>(null);
  readonly erro = signal<string | null>(null);

  novoNome = '';
  novoEmail = '';
  novaSenha = '';
  novoPerfil: PerfilUsuario = 'Comercial';

  async ngOnInit(): Promise<void> {
    await this.carregar();
  }

  async carregar(): Promise<void> {
    try {
      this.usuarios.set(await this.auth.listarUsuarios());
    } catch {
      this.erro.set('Falha ao carregar usuários.');
    }
  }

  async criar(): Promise<void> {
    this.erro.set(null);
    this.mensagem.set(null);
    this.salvando.set(true);
    try {
      await this.auth.criarUsuario({
        nome: this.novoNome,
        email: this.novoEmail,
        senha: this.novaSenha,
        perfil: this.novoPerfil,
      });
      this.novoNome = '';
      this.novoEmail = '';
      this.novaSenha = '';
      this.mensagem.set('Usuário criado com sucesso.');
      await this.carregar();
    } catch (e: unknown) {
      const msg = e instanceof HttpErrorResponse ? (e.error as { erro?: string } | null)?.erro : null;
      this.erro.set(msg ?? 'Erro ao criar usuário.');
    } finally {
      this.salvando.set(false);
    }
  }

  async alterarPerfil(u: UsuarioResumo, perfil: PerfilUsuario): Promise<void> {
    await this.atualizar(u, perfil, u.ativo);
  }

  async alternarAtivo(u: UsuarioResumo, ativo: boolean): Promise<void> {
    await this.atualizar(u, u.perfil, ativo);
  }

  ehProprioUsuario(u: UsuarioResumo): boolean {
    const atual = this.auth.usuario()?.email?.toLowerCase();
    return !!atual && u.email.toLowerCase() === atual;
  }

  private async atualizar(u: UsuarioResumo, perfil: PerfilUsuario, ativo: boolean): Promise<void> {
    this.erro.set(null);
    this.mensagem.set(null);
    try {
      await this.auth.atualizarUsuario(u.id, { nome: u.nome, perfil, ativo });
      this.mensagem.set(`Usuário ${u.nome} atualizado.`);
      await this.carregar();
    } catch {
      this.erro.set('Erro ao atualizar usuário.');
      await this.carregar();
    }
  }
}
