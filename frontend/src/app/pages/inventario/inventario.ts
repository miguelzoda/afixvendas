import { Component, OnInit, computed, effect, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { MatTabsModule } from '@angular/material/tabs';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { mensagemErro } from '../../core/api.service';
import { InventarioService } from '../../core/inventario.service';
import {
  InventarioEstoqueRequest, InventarioEstoqueResponse, InventarioResumo, PREMISSAS_PADRAO, PremissasInventario,
  TIPOS_LOCAL, VariavelResolvida, novoInventario,
} from '../../core/inventario.models';

const RASCUNHO = 'calculo-despesas:inventario-rascunho';

@Component({
  selector: 'app-inventario',
  imports: [
    FormsModule, CurrencyPipe, DatePipe, DecimalPipe, PercentPipe, MatTabsModule, MatCardModule, MatFormFieldModule,
    MatInputModule, MatButtonModule, MatButtonToggleModule, MatIconModule, MatExpansionModule, MatTooltipModule,
    MatProgressBarModule, MatSnackBarModule,
  ],
  templateUrl: './inventario.html',
  styleUrl: './inventario.scss',
})
export class Inventario implements OnInit {
  private api = inject(InventarioService);
  private route = inject(ActivatedRoute);
  private snack = inject(MatSnackBar);

  tiposLocal = TIPOS_LOCAL;
  aba = signal(0);
  req = signal<InventarioEstoqueRequest>(novoInventario());
  resultado = signal<InventarioEstoqueResponse | null>(null);
  erros = signal<string[]>([]);
  calculando = signal(false);
  /** Campo recalculado pelo sistema na última alteração (para destacar na tela). */
  recalculado = signal<VariavelResolvida | null>(null);
  idSalvo = signal<string | null>(null);
  salvos = signal<InventarioResumo[]>([]);
  buscandoCnpj = signal(false);
  gerando = signal<'pdf' | 'excel' | null>(null);

  somaMix = computed(() => {
    const r = this.req();
    return Math.round((+r.pctGrande + +r.pctPequeno + +r.pctPesagem) * 100) / 100;
  });
  cnpjValido = computed(() => this.validarCnpj(this.req().cliente.cnpj));
  totalGalpoes = computed(() => (this.req().locais || 0) * (this.req().galpoesPorLocal || 0));

  private timer?: ReturnType<typeof setTimeout>;
  private seq = 0;
  private iniciado = false;

  constructor() {
    effect(() => {
      const dados = { req: this.req(), id: this.idSalvo() };
      try { localStorage.setItem(RASCUNHO, JSON.stringify(dados)); } catch { /* sem armazenamento */ }
    });
  }

  ngOnInit() {
    this.carregarSalvos();
    this.route.queryParamMap.subscribe(params => {
      const id = params.get('id');
      if (id) {
        this.iniciado = true;
        if (id !== this.idSalvo() || !this.resultado()) {
          this.carregarPorId(id);
        }
        return;
      }
      if (!this.iniciado) {
        this.iniciado = true;
        try {
          const r = JSON.parse(localStorage.getItem(RASCUNHO) ?? 'null');
          if (r?.req) {
            this.req.set({ ...novoInventario(), ...r.req, premissas: { ...PREMISSAS_PADRAO, ...r.req.premissas } });
            this.idSalvo.set(r.id ?? null);
          }
        } catch { /* rascunho inválido */ }
        this.agendar();
      }
    });
  }

  private carregarPorId(id: string) {
    this.api.abrir(id).subscribe({
      next: r => {
        this.req.set({ ...novoInventario(), ...r, premissas: { ...PREMISSAS_PADRAO, ...r.premissas } });
        this.idSalvo.set(id);
        this.aba.set(3);
        this.agendar();
      },
      error: e => {
        this.snack.open('Não foi possível abrir o inventário salvo: ' + mensagemErro(e), 'OK', { duration: 4000 });
      },
    });
  }

  // ---------------- edição ----------------
  set(patch: Partial<InventarioEstoqueRequest>) {
    this.req.update(r => ({ ...r, ...patch }));
    this.agendar();
  }
  setCliente(patch: Partial<InventarioEstoqueRequest['cliente']>) {
    this.req.update(r => ({ ...r, cliente: { ...r.cliente, ...patch } }));
  }
  setCustos(patch: Partial<InventarioEstoqueRequest['custos']>) {
    this.req.update(r => ({ ...r, custos: { ...r.custos, ...patch } }));
    this.agendar();
  }
  setPremissa(patch: Partial<PremissasInventario>) {
    this.req.update(r => ({ ...r, premissas: { ...r.premissas, ...patch } }));
    this.agendar();
  }

  /** Dias fixados pelo usuário → o sistema recalcula os inventariantes. */
  mudarDias(v: number | null) {
    this.set({ dias: Math.max(1, Math.round(v || 1)), resolver: 'Inventariantes' });
  }
  /** Inventariantes fixados pelo usuário → o sistema recalcula os dias. */
  mudarInventariantes(v: number | null) {
    this.set({ inventariantes: Math.max(1, Math.round(v || 1)), resolver: 'Dias' });
  }

  /** Grande/pesagem alterados → "pequeno" completa o restante para fechar 100%. */
  mudarMix(campo: 'pctGrande' | 'pctPesagem' | 'pctPequeno', v: number | null) {
    const valor = Math.max(0, Math.min(100, Number(v) || 0));
    const r = { ...this.req(), [campo]: valor };
    if (campo !== 'pctPequeno') r.pctPequeno = Math.max(0, Math.round((100 - r.pctGrande - r.pctPesagem) * 100) / 100);
    this.req.set(r);
    this.agendar();
  }

  /** Percentual na tela (18) ↔ fração no cálculo (0,18). */
  pctTela(v: number) { return Math.round(v * 10000) / 100; }

  // ---------------- cálculo ao vivo ----------------
  agendar() {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.calcular(), 350);
  }

  calcular() {
    const r = this.req();
    if (!r.skus || r.skus <= 0 || r.tipo === 'Ativo') {
      this.resultado.set(null);
      this.erros.set(r.tipo === 'Ativo' ? ['A rotina de inventário de ativo ainda está em definição.'] : []);
      return;
    }
    const meu = ++this.seq;
    const resolver = r.resolver;
    this.calculando.set(true);
    this.api.calcular(r).subscribe({
      next: res => {
        if (meu !== this.seq) return;
        this.calculando.set(false);
        this.erros.set([]);
        this.resultado.set(res);
        const antes = this.req();
        const mudou = resolver === 'Inventariantes' ? antes.inventariantes !== res.inventariantes : antes.dias !== res.dias;
        this.req.update(x => ({ ...x, dias: res.dias, inventariantes: res.inventariantes }));
        if (mudou) {
          this.recalculado.set(resolver);
          setTimeout(() => this.recalculado.set(null), 1500);
        }
      },
      error: e => {
        if (meu !== this.seq) return;
        this.calculando.set(false);
        const corpo = (e as { error?: { detalhes?: string[] } }).error;
        this.erros.set(corpo?.detalhes?.length ? corpo.detalhes : [mensagemErro(e)]);
      },
    });
  }

  // ---------------- cliente ----------------
  buscarCnpj() {
    const c = this.req().cliente.cnpj ?? '';
    if (!this.validarCnpj(c)) { this.snack.open('CNPJ inválido.', 'OK', { duration: 3000 }); return; }
    this.buscandoCnpj.set(true);
    this.api.cnpj(c).subscribe({
      next: emp => {
        this.buscandoCnpj.set(false);
        const atual = this.req().cliente;
        this.setCliente({
          cnpj: emp.cnpj,
          nome: atual.nome || emp.nomeFantasia || emp.razaoSocial,
          contatoTelefone: atual.contatoTelefone || emp.telefone || null,
          contatoEmail: atual.contatoEmail || emp.email || null,
        });
        this.snack.open(`${emp.razaoSocial}${emp.cidade ? ` — ${emp.cidade}/${emp.uf}` : ''}${emp.situacao ? ` (${emp.situacao})` : ''}`, 'OK', { duration: 6000 });
      },
      error: e => { this.buscandoCnpj.set(false); this.snack.open(mensagemErro(e), 'OK', { duration: 4000 }); },
    });
  }

  formatarCnpj(v: string) {
    const d = (v ?? '').replace(/\D/g, '').slice(0, 14);
    const f = d.replace(/^(\d{2})(\d)/, '$1.$2').replace(/^(\d{2})\.(\d{3})(\d)/, '$1.$2.$3')
      .replace(/\.(\d{3})(\d)/, '.$1/$2').replace(/(\d{4})(\d)/, '$1-$2');
    this.setCliente({ cnpj: f });
  }

  validarCnpj(v?: string | null) {
    const d = (v ?? '').replace(/\D/g, '');
    if (d.length !== 14 || /^(\d)\1+$/.test(d)) return false;
    const dv = (s: string, pesos: number[]) => { const r = [...s].reduce((a, ch, i) => a + +ch * pesos[i], 0) % 11; return r < 2 ? 0 : 11 - r; };
    return dv(d.slice(0, 12), [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]) === +d[12] && dv(d.slice(0, 13), [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]) === +d[13];
  }

  // ---------------- salvar / abrir ----------------
  carregarSalvos() {
    this.api.listar().subscribe({ next: s => this.salvos.set(s), error: () => {} });
  }
  salvar() {
    this.api.salvar(this.req(), this.idSalvo()).subscribe({
      next: ({ resultado, id }) => {
        this.resultado.set(resultado);
        this.idSalvo.set(id);
        this.carregarSalvos();
        this.snack.open('Projeto de inventário salvo.', 'OK', { duration: 3000 });
      },
      error: e => this.snack.open(mensagemErro(e), 'OK', { duration: 5000 }),
    });
  }
  abrir(s: InventarioResumo) {
    this.api.abrir(s.id).subscribe(r => {
      this.req.set({ ...novoInventario(), ...r, premissas: { ...PREMISSAS_PADRAO, ...r.premissas } });
      this.idSalvo.set(s.id);
      this.aba.set(3);
      this.agendar();
    });
  }
  excluir(s: InventarioResumo) {
    if (!confirm(`Excluir o projeto "${s.titulo}"?`)) return;
    this.api.excluir(s.id).subscribe(() => {
      if (this.idSalvo() === s.id) this.idSalvo.set(null);
      this.carregarSalvos();
    });
  }
  novo() {
    if (!confirm('Começar um novo projeto? Os dados não salvos serão descartados.')) return;
    this.req.set(novoInventario());
    this.idSalvo.set(null);
    this.resultado.set(null);
    this.aba.set(0);
  }

  // ---------------- relatório ----------------
  async exportar(tipo: 'pdf' | 'excel') {
    const r = this.resultado();
    if (!r) return;
    this.gerando.set(tipo);
    try {
      if (tipo === 'pdf') await this.api.pdf(r);
      else await this.api.excel(r);
    } catch (e) {
      this.snack.open('Não foi possível gerar o relatório: ' + mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.gerando.set(null);
    }
  }

  /** E-mail pronto para pedir a análise do Glauco (local de risco). */
  linkAnaliseGlauco() {
    const r = this.resultado();
    const e = this.req();
    const brl = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
    const assunto = `Análise de risco — inventário ${e.cliente.nome || e.titulo || ''}`.trim();
    const corpo = [
      'Glauco, preciso da sua análise para um inventário em local de risco:', '',
      `Cliente: ${e.cliente.nome || '-'} ${e.cliente.cnpj ? '(' + e.cliente.cnpj + ')' : ''}`,
      `Contato: ${e.cliente.contatoNome || '-'} ${e.cliente.contatoTelefone || ''} ${e.cliente.contatoEmail || ''}`,
      `Estoque: ${e.skus} SKUs, ${e.itens} itens, ${e.locais} local(is) × ${e.galpoesPorLocal} galpão(ões)`,
      `Mix: pequeno ${e.pctPequeno}%, grande ${e.pctGrande}%, pesagem ${e.pctPesagem}%`,
      r ? `Estimativa: ${r.inventariantes} inventariantes / ${r.totalPessoas} pessoas, ${r.dias} dia(s), custo ${brl(r.custoTotal)}, valor ao cliente ${brl(r.precoCliente)}` : '',
      '', 'Obrigado!',
    ].join('\n');
    return `mailto:?subject=${encodeURIComponent(assunto)}&body=${encodeURIComponent(corpo)}`;
  }
}
