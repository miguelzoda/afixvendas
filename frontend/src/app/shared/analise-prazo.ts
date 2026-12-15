import { Component, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { AnalisePrazo } from '../core/models';

@Component({
  selector: 'app-analise-prazo',
  imports: [MatIconModule, DatePipe],
  template: `
    @let p = prazo();
    <div class="resumo">
      <div><span class="muted">Início</span><strong>{{ p.dataInicio | date: 'dd/MM/yyyy' }}</strong></div>
      <div>
        <span class="muted">Dias úteis necessários ({{ p.execucao === 'Paralela' ? 'unidades em paralelo' : p.execucao === 'Mista' ? 'execução mista' : 'sequencial' }})</span>
        <strong>{{ p.diasNecessarios }}</strong>
      </div>
      <div>
        <span class="muted">Prazo do cliente</span>
        <strong>{{ p.prazoDiasUteis != null ? p.prazoDiasUteis + ' dias úteis' : 'não informado' }}</strong>
      </div>
      <div><span class="muted">Término previsto</span><strong>{{ p.dataTerminoPrevista | date: 'dd/MM/yyyy' }}</strong></div>
    </div>
    @switch (p.status) {
      @case ('Ok') {
        <div class="alerta ok"><mat-icon>check_circle</mat-icon> Equipe e produtividade compatíveis com o prazo.</div>
      }
      @case ('SemPrazo') {
        <div class="alerta info"><mat-icon>info</mat-icon> Prazo não informado — análise de compatibilidade não realizada.</div>
      }
    }
    @for (a of todos() ? p.alertas : p.alertas.slice(0, 8); track $index) {
      <div class="alerta" [class.erro]="a.tipo === 'Atraso'" [class.aviso]="a.tipo !== 'Atraso'">
        <mat-icon>{{ a.tipo === 'Atraso' ? 'schedule' : 'groups' }}</mat-icon>
        <span>{{ a.mensagem }}</span>
      </div>
    }
    @if (p.alertas.length > 8) {
      <button class="mais" (click)="todos.set(!todos())">{{ todos() ? 'Mostrar menos' : 'Ver todos os ' + p.alertas.length + ' avisos' }}</button>
    }
    @if (p.alertas.length) {
      <p class="muted nota">Os avisos não impedem o cálculo — os valores consideram a equipe informada.</p>
    }
  `,
  styles: `
    .resumo { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 12px; margin-bottom: 8px; }
    .resumo div { display: flex; flex-direction: column; gap: 2px; }
    .resumo span { font-size: 12px; }
    .resumo strong { font-size: 18px; }
    .nota { font-size: 12px; margin: 4px 0 0; }
    .mais { border: none; background: none; color: var(--mat-sys-primary); cursor: pointer; padding: 4px 0; font: inherit; }
  `,
})
export class AnalisePrazoView {
  prazo = input.required<AnalisePrazo>();
  todos = signal(false);
}
