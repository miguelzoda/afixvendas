import { Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { catchError, of } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { MODOS, ModoCalculo } from '../../core/models';

@Component({
  selector: 'app-inicio',
  imports: [RouterLink, MatCardModule, MatIconModule, MatButtonModule, DatePipe],
  template: `
    <section class="boas-vindas">
      <h1>Como deseja calcular as despesas?</h1>
      <p class="muted">Escolha o tipo de cálculo. Você pode trocar a qualquer momento sem perder os dados preenchidos.</p>
    </section>

    <div class="opcoes">
      @for (m of modos; track m) {
        <a class="opcao" [routerLink]="['/calculo', m]" [class.destaque]="m === 'Comparativo'">
          <mat-icon>{{ info[m].icone }}</mat-icon>
          <h2>{{ info[m].titulo }}</h2>
          <p>{{ info[m].descricao }}</p>
          @if (m !== 'Padrao' && status()?.pesquisaOnline === false) {
            <span class="selo">Pesquisa online não ativa — cadastre a chave na tela IA</span>
          }
          <span class="ir">Começar <mat-icon>arrow_forward</mat-icon></span>
        </a>
      }
    </div>

    <h2 class="rotinas">Outras rotinas</h2>
    <a class="opcao rotina" routerLink="/inventario">
      <mat-icon>inventory_2</mat-icon>
      <div>
        <h2>Inventário de estoque</h2>
        <p>Dimensiona inventariantes, dias e custo pelo número de SKUs, tipo de item e tipo de local, e calcula o valor a repassar ao cliente.</p>
      </div>
      <span class="ir">Abrir <mat-icon>arrow_forward</mat-icon></span>
    </a>

    @if (gerais(); as g) {
      <mat-card appearance="outlined" class="fonte">
        <mat-card-content>
          <mat-icon>description</mat-icon>
          <div>
            Parâmetros atuais: <strong>{{ g.fonteParametros }}</strong>
            <span class="muted"> · atualizados em {{ g.atualizadoEm | date: 'dd/MM/yyyy HH:mm' }}
              · produtividade padrão {{ g.produtividadePadrao }} itens/dia/técnico</span>
          </div>
          <a mat-stroked-button routerLink="/parametros"><mat-icon>upload_file</mat-icon> Importar planilha</a>
        </mat-card-content>
      </mat-card>
    }
  `,
  styles: `
    .boas-vindas { margin: 8px 0 20px; }
    .opcoes { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 16px; }
    .opcao { display: flex; flex-direction: column; gap: 8px; padding: 24px; border-radius: 16px; text-decoration: none; color: inherit;
      background: var(--mat-sys-surface-container-low); border: 1px solid var(--mat-sys-outline-variant);
      transition: transform .15s, box-shadow .15s, border-color .15s; }
    .opcao:hover, .opcao:focus-visible { transform: translateY(-2px); box-shadow: 0 6px 20px rgb(0 0 0 / .08); border-color: var(--mat-sys-primary); }
    .opcao > mat-icon { font-size: 40px; width: 40px; height: 40px; color: var(--mat-sys-primary); }
    .opcao h2 { margin: 4px 0 0; }
    .opcao p { margin: 0; flex: 1; color: var(--mat-sys-on-surface-variant); }
    .opcao.destaque { background: var(--mat-sys-primary-container); }
    .selo { font-size: 12px; padding: 4px 8px; border-radius: 6px; background: #fff4d6; color: #5c4300; align-self: flex-start; }
    .ir { display: flex; align-items: center; gap: 4px; font-weight: 500; color: var(--mat-sys-primary); }
    .rotinas { margin: 28px 0 12px; }
    .opcao.rotina { flex-direction: row; align-items: center; gap: 16px; }
    .opcao.rotina div { flex: 1; }
    .fonte { margin-top: 24px; }
    .fonte mat-card-content { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
    .fonte mat-card-content > div { flex: 1; min-width: 240px; }
  `,
})
export class Inicio {
  private api = inject(ApiService);
  modos: ModoCalculo[] = ['Padrao', 'Otimizado', 'Comparativo'];
  info = MODOS;
  status = toSignal(this.api.status().pipe(catchError(() => of(null))));
  gerais = toSignal(this.api.gerais().pipe(catchError(() => of(null))));
}
