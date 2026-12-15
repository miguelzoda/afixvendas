import { Component, inject, input, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatTabsModule } from '@angular/material/tabs';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ExportacaoService } from '../core/exportacao.service';
import { mensagemErro } from '../core/api.service';
import { EstimativaResponse, MODOS } from '../core/models';
import { ResultadoCenario } from './resultado-cenario';
import { AnalisePrazoView } from './analise-prazo';
import { Comparativo } from './comparativo';
import { PrecoVenda } from './preco-venda';
import { Equipe } from './equipe';
import { LogisticaView } from './logistica';
import { Cotacoes } from './cotacoes';

@Component({
  selector: 'app-resultado-estimativa',
  imports: [MatCardModule, MatTabsModule, MatIconModule, MatButtonModule, CurrencyPipe, DatePipe, ResultadoCenario, AnalisePrazoView, Comparativo, PrecoVenda, Equipe, LogisticaView, Cotacoes],
  template: `
    @let r = resultado();
    <div class="exportar nao-imprimir">
      <span class="muted">Exportar resultado:</span>
      <button mat-flat-button (click)="exportar('pdf')" [disabled]="!!gerando()">
        <mat-icon>picture_as_pdf</mat-icon> {{ gerando() === 'pdf' ? 'Gerando…' : 'PDF (paisagem)' }}
      </button>
      <button mat-stroked-button (click)="exportar('excel')" [disabled]="!!gerando()">
        <mat-icon>table_view</mat-icon> {{ gerando() === 'excel' ? 'Gerando…' : 'Excel' }}
      </button>
    </div>
    @for (a of r.avisos; track $index) {
      <div class="alerta aviso"><mat-icon>warning</mat-icon><span>{{ a }}</span></div>
    }

    <mat-card appearance="outlined">
      <mat-card-header><mat-card-title>Prazo e equipe</mat-card-title></mat-card-header>
      <mat-card-content><app-analise-prazo [prazo]="r.prazo" /></mat-card-content>
    </mat-card>

    @for (c of [r.otimizado, r.padrao]; track $index) {
      @if (c?.venda; as v) {
        <mat-card appearance="outlined">
          <mat-card-header><mat-card-title>Mão de obra e preço de venda — {{ modos[c!.modo].titulo }}</mat-card-title></mat-card-header>
          <mat-card-content><app-preco-venda [venda]="v" /></mat-card-content>
        </mat-card>
      }
    }

    @if (r.distribuicao; as d) {
      <mat-card appearance="outlined">
        <mat-card-header><mat-card-title>Equipe e distribuição por local</mat-card-title></mat-card-header>
        <mat-card-content><app-equipe [distribuicao]="d" /></mat-card-content>
      </mat-card>
    }

    @if (r.logistica; as lg) {
      @if (lg.polos.length || lg.rota) {
        <mat-card appearance="outlined">
          <mat-card-header><mat-card-title>Logística — polos e rota</mat-card-title></mat-card-header>
          <mat-card-content><app-logistica [logistica]="lg" /></mat-card-content>
        </mat-card>
      }
    }

    @if (r.comparativo) {
      <mat-card appearance="outlined">
        <mat-card-header><mat-card-title>Comparativo</mat-card-title></mat-card-header>
        <mat-card-content><app-comparativo [comparativo]="r.comparativo" /></mat-card-content>
      </mat-card>
    }

    @if (r.padrao && r.otimizado) {
      <mat-card appearance="outlined">
        <mat-tab-group>
          <mat-tab label="Padrão — {{ r.padrao.totais.total | currency: 'BRL' }}">
            <div class="aba"><app-resultado-cenario [cenario]="r.padrao" /></div>
          </mat-tab>
          <mat-tab label="Otimizado — {{ r.otimizado.totais.total | currency: 'BRL' }}">
            <div class="aba"><app-resultado-cenario [cenario]="r.otimizado" /></div>
          </mat-tab>
        </mat-tab-group>
      </mat-card>
    } @else {
      @let c = r.padrao ?? r.otimizado;
      @if (c) {
        <mat-card appearance="outlined">
          <mat-card-header>
            <mat-card-title>{{ modos[c.modo].titulo }} — total {{ c.totais.total | currency: 'BRL' }}</mat-card-title>
          </mat-card-header>
          <mat-card-content><app-resultado-cenario [cenario]="c" /></mat-card-content>
        </mat-card>
      }
    }
    @if (r.otimizado) {
      <mat-card appearance="outlined">
        <mat-card-header><mat-card-title>Cotações pesquisadas</mat-card-title></mat-card-header>
        <mat-card-content><app-cotacoes [cenario]="r.otimizado" /></mat-card-content>
      </mat-card>
    }
    <p class="muted rodape">Calculado em {{ r.calculadoEm | date: 'dd/MM/yyyy HH:mm' }}</p>
  `,
  styles: `
    .exportar { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; justify-content: flex-end; margin: 4px 0 12px; }
    .aba { padding: 12px; }
    .rodape { font-size: 12px; }
  `,
})
export class ResultadoEstimativa {
  resultado = input.required<EstimativaResponse>();
  modos = MODOS;
  gerando = signal<'pdf' | 'excel' | null>(null);
  private exportacao = inject(ExportacaoService);
  private snack = inject(MatSnackBar);

  async exportar(tipo: 'pdf' | 'excel') {
    this.gerando.set(tipo);
    try {
      if (tipo === 'pdf') await this.exportacao.pdf(this.resultado());
      else await this.exportacao.excel(this.resultado());
    } catch (e) {
      this.snack.open('Não foi possível exportar: ' + mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.gerando.set(null);
    }
  }
}
