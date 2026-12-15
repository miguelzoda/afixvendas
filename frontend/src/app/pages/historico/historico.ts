import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ApiService } from '../../core/api.service';
import { EstimativaResumo, MODOS } from '../../core/models';

@Component({
  selector: 'app-historico',
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe, MatCardModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatTooltipModule],
  template: `
    <h1>Histórico de estimativas</h1>
    <mat-form-field class="busca">
      <mat-label>Buscar por título</mat-label>
      <input matInput [(ngModel)]="busca" (keyup.enter)="carregar()" />
      <button matSuffix mat-icon-button (click)="carregar()"><mat-icon>search</mat-icon></button>
    </mat-form-field>

    <mat-card appearance="outlined">
      <mat-card-content class="tabela-rolagem">
        @if (itens().length) {
          <table class="dados">
            <thead>
              <tr><th>Data</th><th>Título</th><th>Tipo</th><th class="num">Unidades</th>
                <th class="num">Total padrão</th><th class="num">Total otimizado</th><th></th></tr>
            </thead>
            <tbody>
              @for (e of itens(); track e.id) {
                <tr>
                  <td>{{ e.criadoEm | date: 'dd/MM/yyyy HH:mm' }}</td>
                  <td><a [routerLink]="['/estimativa', e.id]">{{ e.titulo }}</a></td>
                  <td>{{ modos[e.modo].titulo }}</td>
                  <td class="num">{{ e.qtdeUnidades }}</td>
                  <td class="num">{{ e.totalPadrao != null ? (e.totalPadrao | currency: 'BRL') : '—' }}</td>
                  <td class="num">{{ e.totalOtimizado != null ? (e.totalOtimizado | currency: 'BRL') : '—' }}</td>
                  <td>
                    <a mat-icon-button [routerLink]="['/calculo', e.modo]" [queryParams]="{ de: e.id }" matTooltip="Reabrir para editar/recalcular">
                      <mat-icon>edit</mat-icon></a>
                    <button mat-icon-button (click)="excluir(e)" matTooltip="Excluir"><mat-icon>delete</mat-icon></button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p class="muted">Nenhuma estimativa salva ainda. Calcule uma estimativa e clique em "Salvar estimativa".</p>
        }
      </mat-card-content>
    </mat-card>
  `,
  styles: `.busca { width: min(420px, 100%); }`,
})
export class Historico implements OnInit {
  private api = inject(ApiService);
  modos = MODOS;
  busca = '';
  itens = signal<EstimativaResumo[]>([]);

  ngOnInit() { this.carregar(); }

  carregar() {
    this.api.listar(this.busca.trim() || undefined).subscribe(i => this.itens.set(i));
  }

  excluir(e: EstimativaResumo) {
    if (!confirm(`Excluir a estimativa "${e.titulo}"?`)) return;
    this.api.excluir(e.id).subscribe(() => this.carregar());
  }
}
