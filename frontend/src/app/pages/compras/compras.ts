import { Component } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';

@Component({
  selector: 'app-compras',
  imports: [MatCardModule, MatIconModule],
  template: `
    <h1>Central de Compras</h1>
    <p class="muted">Controle de budget por caixinha (Aéreo, Hospedagem, Veículo, Alimentação, Placas e Outros).</p>

    <mat-card class="card-pad">
      <div class="alerta info">
        <mat-icon>construction</mat-icon>
        <span>Módulo de Compras planejado para a <strong>Fase 4</strong>: caixinhas de budget congeladas por venda fechada, lançamento rápido e integração de leitura com o app AFIX Despesas.</span>
      </div>
    </mat-card>
  `,
  styles: [`.card-pad { padding: 20px; }`],
})
export class ComprasPage {}
