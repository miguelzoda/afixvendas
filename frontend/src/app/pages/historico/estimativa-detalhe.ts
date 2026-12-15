import { Component, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ApiService, mensagemErro } from '../../core/api.service';
import { EstimativaResponse, MODOS } from '../../core/models';
import { ResultadoEstimativa } from '../../shared/resultado-estimativa';

@Component({
  selector: 'app-estimativa-detalhe',
  imports: [RouterLink, MatButtonModule, MatIconModule, ResultadoEstimativa],
  template: `
    @if (erro()) {
      <div class="alerta erro"><mat-icon>error</mat-icon><span>{{ erro() }}</span></div>
    }
    @if (est(); as e) {
      <div class="topo">
        <div>
          <h1>{{ e.cabecalho.titulo || 'Estimativa' }}</h1>
          <p class="muted">{{ modos[e.modo].titulo }}</p>
        </div>
        <div class="nao-imprimir">
          <a mat-stroked-button [routerLink]="['/calculo', e.modo]" [queryParams]="{ de: id() }"><mat-icon>edit</mat-icon> Reabrir / recalcular</a>
        </div>
      </div>
      <app-resultado-estimativa [resultado]="e" />
    }
  `,
  styles: `.topo { display: flex; justify-content: space-between; align-items: flex-end; flex-wrap: wrap; gap: 12px; margin-bottom: 12px; }
           .topo p { margin: 0; }`,
})
export class EstimativaDetalhe implements OnInit {
  private api = inject(ApiService);
  id = input.required<string>();
  modos = MODOS;
  est = signal<EstimativaResponse | null>(null);
  erro = signal<string | null>(null);

  ngOnInit() {
    this.api.obter(this.id()).subscribe({ next: e => this.est.set(e), error: e => this.erro.set(mensagemErro(e)) });
  }
}
