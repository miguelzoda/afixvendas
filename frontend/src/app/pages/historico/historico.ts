import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ApiService } from '../../core/api.service';
import { EstimativaResumo, MODOS } from '../../core/models';
import { ServicosService } from '../../core/servicos.service';
import { OrcamentoServicoResumoDto } from '../../core/servicos.models';

@Component({
  selector: 'app-historico',
  imports: [
    FormsModule, RouterLink, CurrencyPipe, DatePipe,
    MatCardModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatTooltipModule,
  ],
  template: `
    <h1>Orçamentos · Serviços (Ativo Imobilizado)</h1>
    <mat-card appearance="outlined">
      <mat-card-content class="tabela-rolagem">
        @if (servicos().length) {
          <table class="dados">
            <thead>
              <tr>
                <th>Atualizado</th>
                <th>Título / Cliente</th>
                <th>Rev.</th>
                <th>Setor</th>
                <th>Status</th>
                <th class="num">Total Proposta</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (s of servicos(); track s.id) {
                <tr>
                  <td>{{ s.atualizadoEm | date: 'dd/MM/yyyy HH:mm' }}</td>
                  <td><a [routerLink]="['/servicos', s.id]">{{ s.titulo }}</a></td>
                  <td>Rev. {{ s.revisao }}</td>
                  <td>{{ s.setorNome }}</td>
                  <td>
                    <span class="badge-st" [class.ok]="s.status === 'Aprovado'" [class.pend]="s.status === 'AguardandoAprovacao'">
                      {{ s.status }}
                    </span>
                  </td>
                  <td class="num"><strong>{{ s.totalProposta | currency: 'BRL' }}</strong></td>
                  <td>
                    <a mat-icon-button [routerLink]="['/servicos', s.id]" matTooltip="Abrir orçamento"><mat-icon>open_in_new</mat-icon></a>
                    <button mat-icon-button type="button" (click)="duplicarServico(s)" matTooltip="Duplicar revisão"><mat-icon>content_copy</mat-icon></button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p class="muted">Nenhum orçamento de Serviços salvo ainda.</p>
        }
      </mat-card-content>
    </mat-card>

    <h2 style="margin-top: 28px;">Histórico de estimativas de Viagem (CPMS)</h2>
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
          <p class="muted">Nenhuma estimativa de viagem salva ainda.</p>
        }
      </mat-card-content>
    </mat-card>
  `,
  styles: [`
    .busca { width: min(420px, 100%); }
    .badge-st { padding: 2px 8px; border-radius: 999px; font-size: 12px; background: var(--surface-sunken, #e9edf2); }
    .badge-st.ok { background: #dff5e3; color: #0f5223; }
    .badge-st.pend { background: #fff4d6; color: #5c4300; }
  `],
})
export class Historico implements OnInit {
  private readonly api = inject(ApiService);
  private readonly servicosSvc = inject(ServicosService);
  private readonly router = inject(Router);

  modos = MODOS;
  busca = '';
  itens = signal<EstimativaResumo[]>([]);
  servicos = signal<OrcamentoServicoResumoDto[]>([]);

  ngOnInit() {
    this.carregar();
    void this.carregarServicos();
  }

  carregar() {
    this.api.listar(this.busca.trim() || undefined).subscribe(i => this.itens.set(i));
  }

  async carregarServicos(): Promise<void> {
    try {
      this.servicos.set(await this.servicosSvc.listarOrcamentos());
    } catch {
      this.servicos.set([]);
    }
  }

  async duplicarServico(s: OrcamentoServicoResumoDto): Promise<void> {
    const nova = await this.servicosSvc.duplicarRevisao(s.id);
    void this.router.navigate(['/servicos', nova.resumo.id]);
  }

  excluir(e: EstimativaResumo) {
    if (!confirm(`Excluir a estimativa "${e.titulo}"?`)) return;
    this.api.excluir(e.id).subscribe(() => this.carregar());
  }
}
