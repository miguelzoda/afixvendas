import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ApiService, mensagemErro } from '../../core/api.service';
import { ImportacaoPlanilha, InfoUf, ParametroRegional, ParametrosGerais, ResultadoImportacao, StatusChave } from '../../core/models';
import { ParametrosServicosTab } from './parametros-servicos';
import { ParametrosIntegracoesTab } from './parametros-integracoes';

@Component({
  selector: 'app-parametros',
  imports: [
    FormsModule, RouterLink, DatePipe, CurrencyPipe, DecimalPipe, MatCardModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule,
    MatSelectModule, MatSlideToggleModule, MatCheckboxModule, MatProgressBarModule, MatTabsModule, ParametrosServicosTab, ParametrosIntegracoesTab,
  ],
  templateUrl: './parametros.html',
  styles: `
    .upload { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; }
    .arquivo { font-weight: 500; }
    .previa { margin-top: 12px; max-height: 320px; overflow: auto; }
    .toggles { display: flex; flex-direction: column; gap: 10px; margin: 8px 0 16px; }
    .regionais { max-height: 600px; overflow: auto; }
    .regionais input[type='number'] { width: 90px; padding: 4px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 4px;
      background: var(--mat-sys-surface); color: inherit; font: inherit; text-align: right; }
    tr.alterado td { background: #fff4d6; }
    .acoes-linha { display: flex; gap: 8px; }
    .atalho-ia { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
    .atalho-ia span { flex: 1; min-width: 240px; }
  `,
})
export class Parametros implements OnInit {
  private api = inject(ApiService);
  private snack = inject(MatSnackBar);

  gerais = signal<ParametrosGerais | null>(null);
  regionais = signal<ParametroRegional[]>([]);
  importacoes = signal<ImportacaoPlanilha[]>([]);
  ufs = signal<InfoUf[]>([]);
  chave = signal<StatusChave | null>(null);
  novaChave = '';
  testandoChave = signal(false);
  erroChave = signal<string | null>(null);
  alterados = signal(new Set<number>());

  arquivo = signal<File | null>(null);
  previa = signal<ResultadoImportacao | null>(null);
  ocupado = signal(false);
  erro = signal<string | null>(null);

  ngOnInit() {
    this.carregar();
    this.api.ufs().subscribe(u => this.ufs.set(u));
    this.api.statusChave().subscribe({ next: s => this.chave.set(s), error: () => {} });
  }

  carregar() {
    this.api.gerais().subscribe(g => this.gerais.set(g));
    this.api.regionais().subscribe(r => { this.regionais.set(r); this.alterados.set(new Set()); });
    this.api.importacoes().subscribe(i => this.importacoes.set(i));
  }

  // ---------- Importação ----------
  escolher(ev: Event) {
    const f = (ev.target as HTMLInputElement).files?.[0] ?? null;
    this.arquivo.set(f);
    this.previa.set(null);
    this.erro.set(null);
    if (f) this.importar(false);
  }

  importar(aplicar: boolean) {
    const f = this.arquivo();
    if (!f) return;
    this.ocupado.set(true);
    this.api.importar(f, aplicar).subscribe({
      next: r => {
        this.ocupado.set(false);
        if (aplicar) {
          this.snack.open(`Parâmetros atualizados (${r.alteracoes.length} alteração(ões)).`, 'OK', { duration: 4000 });
          this.previa.set(null);
          this.arquivo.set(null);
          this.carregar();
        } else this.previa.set(r);
      },
      error: e => { this.ocupado.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  // ---------- Pesquisa online ----------
  salvarChave() {
    if (!this.novaChave.trim()) return;
    this.erroChave.set(null);
    this.testandoChave.set(true);
    this.api.salvarChave(this.novaChave).subscribe({
      next: s => {
        this.chave.set(s);
        this.novaChave = '';
        this.testandoChave.set(false);
        this.snack.open('Chave válida e salva. A pesquisa online já está ativa.', 'OK', { duration: 5000 });
      },
      error: e => { this.testandoChave.set(false); this.erroChave.set(mensagemErro(e)); },
    });
  }

  removerChave() {
    if (!confirm('Remover a chave da pesquisa online?')) return;
    this.api.removerChave().subscribe(s => this.chave.set(s));
  }

  // ---------- Gerais ----------
  salvarGerais() {
    const g = this.gerais();
    if (!g) return;
    this.api.salvarGerais(g).subscribe({
      next: n => { this.gerais.set(n); this.snack.open('Parâmetros gerais salvos.', 'OK', { duration: 3000 }); },
      error: e => this.erro.set(mensagemErro(e)),
    });
  }

  patchGerais(p: Partial<ParametrosGerais>) {
    this.gerais.update(g => (g ? { ...g, ...p } : g));
  }

  // ---------- Regionais ----------
  editar(r: ParametroRegional, campo: keyof ParametroRegional, valor: unknown) {
    this.regionais.update(rs => rs.map(x => (x.id === r.id ? { ...x, [campo]: valor } : x)));
    this.alterados.update(s => new Set(s).add(r.id));
  }

  salvarRegionais() {
    const ids = this.alterados();
    const pendentes = this.regionais().filter(r => ids.has(r.id));
    let restantes = pendentes.length;
    pendentes.forEach(r => this.api.salvarRegional(r).subscribe({
      next: () => {
        if (--restantes === 0) { this.alterados.set(new Set()); this.snack.open('Tabela regional salva.', 'OK', { duration: 3000 }); }
      },
      error: e => this.erro.set(mensagemErro(e)),
    }));
  }

  pct(v: number) { return Math.round(v * 1000) / 10; }
}
