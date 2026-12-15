import { Component, DestroyRef, OnInit, computed, effect, inject, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { catchError, of } from 'rxjs';
import { ApiService, mensagemErro } from '../../core/api.service';
import {
  AnaliseImportacao, ColunaOrigem, DistribuicaoTecnicos, ModoExecucao, ParametrosGerais,
  CabecalhoEstimativa, EstimativaRequest, EstimativaResponse, InfoUf, MODOS, MeioTransporte, ModoCalculo, TRANSPORTES,
  TipoLocalidade, UnidadeEntrada, precisaDistancia, ResultadoImportacaoUnidades, valoresDaUnidade, VALORES_UNIDADE,
} from '../../core/models';
import { ResultadoEstimativa } from '../../shared/resultado-estimativa';

interface Linha {
  descricao: string;
  cep: string;
  uf: string;
  cidade: string;
  qtdeItens: number | null;
  qtdeTecnicos: number | null;
  produtividade: number | null;
  qtdeLocais?: number | null;           // agências/lojas na cidade (deslocamento entre elas)
  classificacao: TipoLocalidade | null; // null = automático
  transporte: MeioTransporte;
  distanciaKm: number | null;        // null = calcular automaticamente
  diasViagem?: number | null;
  hospedagemDiaria?: number | null;
  alimentacaoDiaria?: number | null;
  locacaoCarroDiaria?: number | null;
  locomocaoDiaria?: number | null;
  passagemOnibusIdaVolta?: number | null;
}

const RASCUNHO = 'calculo-despesas:rascunho';

@Component({
  selector: 'app-calculo',
  imports: [
    DecimalPipe,
    FormsModule, RouterLink, MatCardModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule,
    MatButtonToggleModule, MatIconModule, MatAutocompleteModule, MatCheckboxModule, MatExpansionModule,
    MatProgressBarModule, MatTooltipModule, MatSnackBarModule, ResultadoEstimativa,
  ],
  templateUrl: './calculo.html',
  styleUrl: './calculo.scss',
})
export class Calculo implements OnInit {
  protected api = inject(ApiService);
  private router = inject(Router);
  private snack = inject(MatSnackBar);

  /** Rota /calculo/:modo e ?de=<id> para reabrir uma estimativa salva */
  modo = input<string>('Padrao');
  de = input<string>();

  modos = MODOS;
  transportes = TRANSPORTES;
  precisaDistancia = precisaDistancia;
  readonly camposValores: { chave: typeof VALORES_UNIDADE[number]; rotulo: string; dica: string; dias?: boolean }[] = [
    { chave: 'diasViagem', rotulo: 'Dias de viagem', dica: 'Dias fora do trabalho (ex.: ida no domingo = 1). Somam alimentação, carro e locomoção; hotel conta 1 noite a menos', dias: true },
    { chave: 'hospedagemDiaria', rotulo: 'Hotel (R$/quarto duplo)', dica: 'Diária por quarto duplo' },
    { chave: 'alimentacaoDiaria', rotulo: 'Alimentação (R$/téc./dia)', dica: 'Valor diário por técnico (todas as refeições)' },
    { chave: 'locacaoCarroDiaria', rotulo: 'Carro (R$/diária)', dica: 'Diária da locadora por carro' },
    { chave: 'locomocaoDiaria', rotulo: 'Locomoção (R$/dia)', dica: 'Locomoção local por dia (0 = sem)' },
    { chave: 'passagemOnibusIdaVolta', rotulo: 'Ônibus (R$/téc. ida+volta)', dica: 'Usado com transporte Ônibus' },
  ];
  alterarValor(i: number, chave: typeof VALORES_UNIDADE[number], v: number | string | null) {
    this.alterar(i, { [chave]: v === '' || v == null ? null : Number(v) });
  }
  temValores = (l: Linha) => Object.keys(valoresDaUnidade(l)).length > 0;
  /** Transporte do cabeçalho: aplicado a todas as unidades (cada uma pode trocar depois). */
  transporteGeral = signal<MeioTransporte | 'misto'>('Planilha');
  listaModos: ModoCalculo[] = ['Padrao', 'Otimizado', 'Comparativo'];
  rotulos: Record<ModoCalculo, string> = { Padrao: 'Padrão', Otimizado: 'Otimizado', Comparativo: 'Comparativo' };
  modoAtual = computed<ModoCalculo>(() => (this.listaModos.includes(this.modo() as ModoCalculo) ? (this.modo() as ModoCalculo) : 'Padrao'));
  usaPesquisa = computed(() => this.modoAtual() !== 'Padrao');

  ufs = toSignal(this.api.ufs().pipe(catchError(() => of([] as InfoUf[]))), { initialValue: [] as InfoUf[] });
  status = toSignal(this.api.status().pipe(catchError(() => of(null))));
  municipios = signal<Record<string, string[]>>({});

  // Cabeçalho
  cab = signal<CabecalhoEstimativa>({ execucao: 'Paralela', produtividadePadrao: null });
  tipoPrazo = signal<'dias' | 'data'>('dias');
  produtividadeSistema = signal(190);
  gerais = signal<ParametrosGerais | null>(null);
  pct(v?: number | null) { return v == null ? null : Math.round(v * 1000) / 10; }

  linhas = signal<Linha[]>([]);
  calculando = signal(false);
  salvando = signal(false);
  erro = signal<string | null>(null);
  resultado = signal<EstimativaResponse | null>(null);
  colarAberto = signal(false);
  textoColado = '';

  prodPadrao = computed(() => this.cab().produtividadePadrao || this.produtividadeSistema());

  /** Prévia do prazo calculada no navegador (o servidor refaz a análise no cálculo). */
  previaPrazo = computed(() => {
    const prod = this.prodPadrao();
    const c = this.cab();
    const prazo = this.tipoPrazo() === 'dias' ? c.prazoDias || null : this.diasUteisAte(c.dataInicio, c.prazoData);
    const dias = this.linhas().map(l =>
      l.qtdeItens && l.qtdeTecnicos ? Math.ceil(l.qtdeItens / l.qtdeTecnicos / (l.produtividade || prod)) : 0);
    const necessarios = c.execucao === 'Sequencial' ? dias.reduce((a, b) => a + b, 0) : dias.reduce((a, b) => Math.max(a, b), 0);
    const atrasadas: string[] = [];
    const sobra: string[] = [];
    if (prazo) {
      this.linhas().forEach((l, i) => {
        if (!l.qtdeItens || !l.qtdeTecnicos) return;
        const p = l.produtividade || prod;
        const minimo = Math.max(1, Math.ceil(l.qtdeItens / p / prazo));
        const nome = l.descricao || `Linha ${i + 1}`;
        if (c.execucao !== 'Paralela') return;
        if (dias[i] > prazo) atrasadas.push(`${nome} (${dias[i]} dias; precisa de ${minimo} técnicos)`);
        else if (l.qtdeTecnicos > minimo) sobra.push(`${nome} (${minimo} técnico(s) bastam)`);
      });
      if (c.execucao === 'Sequencial' && necessarios > prazo) atrasadas.push(`execução sequencial: ${necessarios} dias`);
    }
    return { prazo, dias, necessarios, atrasadas, sobra };
  });

  constructor() {
    // Rascunho local: não perder o preenchimento ao trocar de tela (gravado 0,6 s depois da última alteração)
    let espera: ReturnType<typeof setTimeout> | undefined;
    effect(() => {
      const dados = { cab: this.cab(), linhas: this.linhas(), tipoPrazo: this.tipoPrazo() };
      clearTimeout(espera);
      espera = setTimeout(() => {
        try { localStorage.setItem(RASCUNHO, JSON.stringify(dados)); } catch { /* armazenamento indisponível */ }
      }, 600);
    });
    inject(DestroyRef).onDestroy(() => { this.snack.dismiss(); clearTimeout(espera); });
  }

  ngOnInit() {
    this.api.gerais().subscribe({ next: g => { this.produtividadeSistema.set(g.produtividadePadrao); this.gerais.set(g); }, error: () => {} });

    const id = this.de();
    if (id) {
      this.api.entrada(id).subscribe({
        next: req => this.carregarRequest(req),
        error: e => this.erro.set(mensagemErro(e)),
      });
      return;
    }
    try {
      const r = JSON.parse(localStorage.getItem(RASCUNHO) ?? 'null');
      if (r?.linhas?.length) {
        this.cab.set(r.cab);
        this.linhas.set(r.linhas.map((l: Linha) => ({ ...l, transporte: l.transporte ?? 'Planilha', distanciaKm: l.distanciaKm ?? null })));
        this.tipoPrazo.set(r.tipoPrazo ?? 'dias');
        r.linhas.forEach((l: Linha) => l.uf && this.carregarMunicipios(l.uf));
        return;
      }
    } catch { /* rascunho inválido */ }
    this.linhas.set([this.novaLinha()]);
  }

  // ---------- Modo ----------
  trocarModo(m: ModoCalculo) {
    this.resultado.set(null);
    this.router.navigate(['/calculo', m]);
  }

  // ---------- Cabeçalho ----------
  atualizarCab(patch: Partial<CabecalhoEstimativa>) {
    this.cab.update(c => ({ ...c, ...patch }));
  }

  /** Ao mudar a produtividade padrão, atualiza as linhas que ainda usavam o valor anterior. */
  mudarProdutividadePadrao(valor: number | null) {
    const anterior = this.prodPadrao();
    this.atualizarCab({ produtividadePadrao: valor || null });
    const novo = this.prodPadrao();
    this.linhas.update(ls => ls.map(l => (l.produtividade == null || l.produtividade === anterior ? { ...l, produtividade: novo } : l)));
  }

  // ---------- Linhas ----------
  novaLinha(): Linha {
    return { descricao: '', cep: '', uf: '', cidade: '', qtdeItens: null, qtdeTecnicos: null, produtividade: this.prodPadrao(), classificacao: null,
      transporte: this.transporteGeral() === 'misto' ? 'Planilha' : (this.transporteGeral() as MeioTransporte), distanciaKm: null };
  }

  aplicarTransporteATodas(t: MeioTransporte) {
    this.transporteGeral.set(t);
    this.linhas.update(ls => ls.map(l => ({ ...l, transporte: t })));
  }

  alterarTransporte(i: number, t: MeioTransporte) {
    this.alterar(i, { transporte: t });
    const todos = new Set(this.linhas().map(l => l.transporte));
    this.transporteGeral.set(todos.size === 1 ? t : 'misto');
  }
  adicionar() {
    this.linhas.update(ls => [...ls, this.novaLinha()]);
    this.filtroUnidades.set('');
    this.irParaPagina(Number.MAX_SAFE_INTEGER);
  }

  // ---------- Paginação das unidades (com centenas de linhas a tela continua leve) ----------
  readonly tamanhosPagina = [10, 25, 50, 100];
  tamanhoPagina = signal(25);
  pagina = signal(0);
  filtroUnidades = signal('');
  private indicesFiltrados = computed(() => {
    const f = this.normalizar(this.filtroUnidades());
    const ls = this.linhas();
    const todos = ls.map((_, i) => i);
    return f ? todos.filter(i => this.normalizar(`${ls[i].descricao} ${ls[i].cidade} ${ls[i].uf}`).includes(f)) : todos;
  });
  totalFiltrado = computed(() => this.indicesFiltrados().length);
  totalPaginas = computed(() => Math.max(1, Math.ceil(this.totalFiltrado() / this.tamanhoPagina())));
  paginaAtual = computed(() => Math.min(this.pagina(), this.totalPaginas() - 1));
  linhasPagina = computed(() => {
    const ls = this.linhas();
    const ini = this.paginaAtual() * this.tamanhoPagina();
    return this.indicesFiltrados().slice(ini, ini + this.tamanhoPagina()).map(i => ({ i, l: ls[i] }));
  });
  irParaPagina(p: number) { this.pagina.set(Math.max(0, Math.min(p, this.totalPaginas() - 1))); }
  filtrar(t: string) { this.filtroUnidades.set(t); this.pagina.set(0); }
  trocarTamanho(t: number) { this.tamanhoPagina.set(t); this.pagina.set(0); }
  duplicar(i: number) {
    this.linhas.update(ls => [...ls.slice(0, i + 1), { ...ls[i], descricao: ls[i].descricao + ' (cópia)' }, ...ls.slice(i + 1)]);
  }
  remover(i: number) {
    this.linhas.update(ls => (ls.length > 1 ? ls.filter((_, j) => j !== i) : [this.novaLinha()]));
  }
  alterar(i: number, patch: Partial<Linha>) {
    this.linhas.update(ls => ls.map((l, j) => (j === i ? { ...l, ...patch } : l)));
  }
  mudarUf(i: number, uf: string) {
    this.alterar(i, { uf });
    this.carregarMunicipios(uf);
  }

  buscarCep(i: number) {
    const cep = this.linhas()[i].cep.replace(/\D/g, '');
    if (cep.length !== 8) return;
    this.api.cep(cep).subscribe({
      next: e => {
        this.alterar(i, { cep: e.cep, uf: e.uf, cidade: e.cidade });
        this.carregarMunicipios(e.uf);
      },
      error: () => this.snack.open('CEP não encontrado.', 'OK', { duration: 3000 }),
    });
  }

  carregarMunicipios(uf: string) {
    if (!uf || this.municipios()[uf]) return;
    this.api.municipiosDe(uf).subscribe({
      next: lista => this.municipios.update(m => ({ ...m, [uf]: lista })),
      error: () => {},
    });
  }

  sugestoes(l: Linha): string[] {
    const lista = this.municipios()[l.uf] ?? [];
    const termo = this.normalizar(l.cidade);
    if (!termo) return lista.slice(0, 50);
    return lista.filter(c => this.normalizar(c).includes(termo)).slice(0, 50);
  }

  classificacaoAuto(l: Linha): TipoLocalidade | null {
    if (!l.uf) return null;
    if (!l.cidade) return 'Capital';
    const info = this.ufs().find(u => u.uf === l.uf);
    if (!info) return null;
    return l.uf === 'DF' || this.normalizar(info.capital) === this.normalizar(l.cidade) ? 'Capital' : 'Interior';
  }

  // ---------- Importação de unidades (colar do Excel ou arquivo) ----------
  // Etapas: 1) colar/enviar → 2) De-para das colunas → 3) conferência das linhas → adicionar
  importando = signal(false);
  analise = signal<AnaliseImportacao | null>(null);
  mapa = signal<Record<string, number>>({});
  temCabecalho = signal(true);
  tecnicosPadrao = signal<number | null>(1);
  semCidade = signal<TipoLocalidade>('Capital');
  buscarCepMunicipio = signal(true);
  previa = signal<ResultadoImportacaoUnidades | null>(null);
  substituirAtuais = signal(true);
  faltandoObrigatorio = computed(() => {
    const a = this.analise();
    if (!a) return [];
    return a.campos.filter(c => c.obrigatorio && !(this.mapa()[c.id] >= 0)).map(c => c.nome);
  });

  verificarColagem() {
    if (!this.textoColado.trim()) return;
    this.importando.set(true);
    this.api.analisarUnidadesTexto(this.textoColado).subscribe({
      next: a => this.abrirDePara(a),
      error: e => { this.importando.set(false); this.snack.open(mensagemErro(e), 'OK', { duration: 6000 }); },
    });
  }

  importarArquivo(ev: Event) {
    const input = ev.target as HTMLInputElement;
    const f = input.files?.[0];
    input.value = '';
    if (!f) return;
    this.colarAberto.set(true);
    this.previa.set(null);
    this.importando.set(true);
    this.api.analisarUnidadesArquivo(f).subscribe({
      next: a => this.abrirDePara(a),
      error: e => { this.importando.set(false); this.snack.open(mensagemErro(e), 'OK', { duration: 6000 }); },
    });
  }

  private abrirDePara(a: AnaliseImportacao) {
    this.importando.set(false);
    if (!a.linhas.length) { this.snack.open('Nenhuma linha encontrada.', 'OK', { duration: 5000 }); return; }
    this.analise.set(a);
    this.temCabecalho.set(a.cabecalhoDetectado);
    // De-para já usado antes com o mesmo cabeçalho? reaproveita
    const salvo = this.lerDeParaSalvo(a);
    this.mapa.set(salvo ?? { ...a.mapaSugerido });
    this.previa.set(null);
  }

  colunaDe(campo: string) { return this.mapa()[campo] ?? -1; }
  definirColuna(campo: string, indice: number) {
    this.mapa.update(m => {
      const n = { ...m };
      // uma coluna alimenta um campo só
      for (const k of Object.keys(n)) if (n[k] === indice && indice >= 0) delete n[k];
      if (indice >= 0) n[campo] = indice; else delete n[campo];
      return n;
    });
  }
  exemplosDe(campo: string) {
    const a = this.analise();
    const i = this.colunaDe(campo);
    return a && i >= 0 ? a.colunas[i]?.exemplos.join(' · ') : '';
  }
  nomeColuna(c: ColunaOrigem) { return c.nome; }

  conferirLinhas() {
    const a = this.analise();
    if (!a || this.faltandoObrigatorio().length) return;
    this.importando.set(true);
    this.salvarDePara(a);
    this.api.interpretarUnidades({
      linhas: a.linhas, mapa: this.mapa(), temCabecalho: this.temCabecalho(),
      tecnicosPadrao: this.tecnicosPadrao() || null, semCidade: this.semCidade(), buscarCep: this.buscarCepMunicipio(),
    }).subscribe({
      next: r => { this.importando.set(false); this.previa.set(r); },
      error: e => { this.importando.set(false); this.snack.open(mensagemErro(e), 'OK', { duration: 6000 }); },
    });
  }

  private assinatura(a: AnaliseImportacao) {
    return 'deparaUnidades:' + (a.cabecalhoDetectado ? a.colunas.map(c => this.normalizar(c.nome)).join('|') : 'sem-cabecalho:' + a.colunas.length);
  }
  private lerDeParaSalvo(a: AnaliseImportacao): Record<string, number> | null {
    try {
      const m = JSON.parse(localStorage.getItem(this.assinatura(a)) ?? 'null');
      return m && Object.values(m).every(v => typeof v === 'number' && v < a.colunas.length) ? m : null;
    } catch { return null; }
  }
  private salvarDePara(a: AnaliseImportacao) {
    try { localStorage.setItem(this.assinatura(a), JSON.stringify(this.mapa())); } catch { /* sem armazenamento */ }
  }

  aplicarImportacao() {
    const r = this.previa();
    if (!r?.unidades.length) return;
    const novas: Linha[] = r.unidades.map(u => ({
      descricao: u.descricao, cep: u.cep ?? '', uf: u.uf, cidade: u.cidade, qtdeItens: u.qtdeItens,
      qtdeTecnicos: u.qtdeTecnicos, produtividade: u.produtividade ?? this.prodPadrao(), qtdeLocais: u.qtdeLocais ?? null, classificacao: u.classificacao ?? null,
      transporte: u.transporte ?? 'Planilha', distanciaKm: u.distanciaKm ?? null, ...valoresDaUnidade(u),
    }));
    const vazias = this.linhas().every(l => !l.descricao && !l.cidade && !l.qtdeItens);
    this.linhas.set(this.substituirAtuais() || vazias ? novas : [...this.linhas(), ...novas]);
    this.filtroUnidades.set('');
    this.pagina.set(0);
    [...new Set(novas.map(l => l.uf))].forEach(uf => this.carregarMunicipios(uf));
    this.snack.open(`${novas.length} unidade(s) adicionada(s)` + (r.rejeitadas.length ? ` · ${r.rejeitadas.length} linha(s) com problema não entraram` : ''), 'OK', { duration: 5000 });
    this.cancelarImportacao();
    this.resultado.set(null);
    this.erro.set(null);
  }

  cancelarImportacao() {
    this.previa.set(null);
    this.analise.set(null);
    this.textoColado = '';
    this.colarAberto.set(false);
  }

  colunasDetectadas(r: ResultadoImportacaoUnidades) {
    return Object.entries(r.colunasDetectadas).map(([k, v]) => `${k} ← ${v}`).join(' · ');
  }

  limpar() {
    this.linhas.set([this.novaLinha()]);
    this.cab.set({ execucao: 'Paralela', produtividadePadrao: null });
    this.resultado.set(null);
    this.erro.set(null);
  }

  // ---------- Distribuição dos técnicos (prazo máximo × total de técnicos) ----------
  distribuicao = signal<DistribuicaoTecnicos | null>(null);
  distribuindo = signal(false);
  private chaveDistribuicao = signal('');
  private chaveAtual = computed(() => JSON.stringify({
    c: this.cab(), t: this.tipoPrazo(), l: this.linhas().map(l => [l.qtdeItens, l.produtividade, l.descricao]),
  }));
  distribuicaoDesatualizada = computed(() => !!this.distribuicao() && this.chaveDistribuicao() !== this.chaveAtual());
  podeDistribuir = computed(() => {
    const c = this.cab();
    const temPrazo = this.tipoPrazo() === 'dias' ? !!c.prazoDias : !!c.prazoData;
    return (temPrazo || !!c.tecnicosDisponiveis) && this.linhas().some(l => l.qtdeItens);
  });

  sugerirDistribuicao() {
    if (!this.podeDistribuir()) return;
    const req = this.montarRequest();
    // técnicos atuais podem estar vazios: a sugestão é justamente para preenchê-los
    req.unidades = req.unidades.map(u => ({ ...u, qtdeTecnicos: u.qtdeTecnicos || 0 }));
    this.distribuindo.set(true);
    const chave = this.chaveAtual();
    this.api.distribuir(req).subscribe({
      next: d => { this.distribuindo.set(false); this.distribuicao.set(d); this.chaveDistribuicao.set(chave); },
      error: e => { this.distribuindo.set(false); this.snack.open(mensagemErro(e), 'OK', { duration: 6000 }); },
    });
  }

  distTodas = signal(false);
  linhaCidade = signal(-1);

  usarExecucao(e: ModoExecucao) {
    this.atualizarCab({ execucao: e });
    this.sugerirDistribuicao();
  }
  usarMelhorExecucao() {
    const d = this.distribuicao();
    const melhor = d?.comparacao.filter(c => c.dias != null).sort((a, b) => a.dias! - b.dias! || (a.execucao === 'Mista' ? -1 : 1))[0];
    if (melhor) this.usarExecucao(melhor.execucao);
  }
  resumir(itens: string[]) {
    return itens.length > 5 ? `${itens.slice(0, 5).join('; ')} e mais ${itens.length - 5}` : itens.join('; ');
  }

  aplicarDistribuicao(calcularDepois = false) {
    const d = this.distribuicao();
    if (!d) return;
    this.linhas.update(ls => ls.map((l, i) => {
      const s = d.linhas.find(x => x.indice === i);
      return s && s.tecnicosSugeridos > 0 ? { ...l, qtdeTecnicos: s.tecnicosSugeridos } : l;
    }));
    this.chaveDistribuicao.set(this.chaveAtual());
    this.snack.open('Técnicos sugeridos aplicados às unidades.', 'OK', { duration: 3000 });
    if (calcularDepois) this.calcular();
  }

  // ---------- Cálculo ----------
  montarRequest(): EstimativaRequest {
    const c = this.cab();
    const cabecalho: CabecalhoEstimativa = {
      ...c,
      prazoDias: this.tipoPrazo() === 'dias' ? c.prazoDias || null : null,
      prazoData: this.tipoPrazo() === 'data' ? c.prazoData || null : null,
      dataInicio: c.dataInicio || null,
    };
    if (!this.usaPesquisa()) {
      cabecalho.valorPassagemPadrao = cabecalho.valorHospedagemPadrao = cabecalho.valorLocacaoCarroPadrao = null;
    }
    const unidades: UnidadeEntrada[] = this.linhas().map(l => ({
      descricao: l.descricao.trim(),
      uf: l.uf,
      cidade: l.cidade.trim(),
      cep: l.cep || null,
      qtdeItens: l.qtdeItens ?? 0,
      qtdeTecnicos: l.qtdeTecnicos ?? 0,
      produtividade: l.produtividade || null,
      qtdeLocais: l.qtdeLocais && l.qtdeLocais > 1 ? l.qtdeLocais : null,
      classificacao: l.classificacao,
      transporte: l.transporte ?? 'Planilha',
      distanciaKm: precisaDistancia(l.transporte) && l.distanciaKm != null && String(l.distanciaKm) !== '' ? l.distanciaKm : null,
      ...valoresDaUnidade(l),
    }));
    return { modo: this.modoAtual(), cabecalho, unidades };
  }

  private calculo?: { unsubscribe(): void };
  /** Quantas cidades/regiões diferentes o cálculo otimizado vai pesquisar (aproximado: o servidor agrupa por região acima de 15). */
  pesquisasPrevistas = computed(() => {
    const ls = this.linhas().filter(l => l.uf);
    const cidades = new Set(ls.map(l => `${this.normalizar(l.cidade)}|${l.uf}`)).size;
    if (cidades <= 15) return cidades;
    return new Set(ls.map(l => `${l.uf}|${(l.classificacao ?? this.classificacaoAuto(l)) ?? ''}`)).size;
  });

  cancelarCalculo() {
    this.calculo?.unsubscribe();
    this.calculo = undefined;
    this.calculando.set(false);
    this.snack.open('Cálculo cancelado.', 'OK', { duration: 3000 });
  }

  calcular() {
    this.erro.set(null);
    this.calculando.set(true);
    this.calculo?.unsubscribe();
    this.calculo = this.api.calcular(this.montarRequest()).subscribe({
      next: r => {
        this.resultado.set(r);
        this.calculando.set(false);
        this.atualizarCab({ forcarNovaPesquisa: false });
        setTimeout(() => document.getElementById('resultado')?.scrollIntoView({ behavior: 'smooth' }));
      },
      error: e => {
        this.erro.set(mensagemErro(e));
        this.calculando.set(false);
      },
    });
  }

  salvar() {
    this.salvando.set(true);
    this.api.salvar(this.montarRequest()).subscribe({
      next: r => {
        this.salvando.set(false);
        this.resultado.set(r);
        this.snack.open('Estimativa salva no histórico.', 'Abrir', { duration: 5000 })
          .onAction().subscribe(() => this.router.navigate(['/estimativa', r.id]));
      },
      error: e => {
        this.salvando.set(false);
        this.erro.set(mensagemErro(e));
      },
    });
  }

  // ---------- util ----------
  private carregarRequest(req: EstimativaRequest) {
    const c = req.cabecalho;
    this.cab.set({ ...c, execucao: c.execucao ?? 'Paralela' });
    this.tipoPrazo.set(c.prazoData ? 'data' : 'dias');
    this.linhas.set(req.unidades.map(u => ({
      descricao: u.descricao, cep: u.cep ?? '', uf: u.uf, cidade: u.cidade, qtdeItens: u.qtdeItens,
      qtdeTecnicos: u.qtdeTecnicos, produtividade: u.produtividade ?? this.prodPadrao(), qtdeLocais: u.qtdeLocais ?? null, classificacao: u.classificacao ?? null,
      transporte: u.transporte ?? 'Planilha', distanciaKm: u.distanciaKm ?? null, ...valoresDaUnidade(u),
    })));
    req.unidades.forEach(u => this.carregarMunicipios(u.uf));
  }

  private diasUteisAte(inicio?: string | null, fim?: string | null): number | null {
    if (!fim) return null;
    const d = inicio ? new Date(inicio + 'T00:00') : this.proximoDiaUtil();
    const f = new Date(fim + 'T00:00');
    let n = 0;
    for (const x = new Date(d); x <= f; x.setDate(x.getDate() + 1)) if (x.getDay() % 6 !== 0) n++;
    return n;
  }
  private proximoDiaUtil() {
    const d = new Date();
    d.setHours(0, 0, 0, 0);
    d.setDate(d.getDate() + 1);
    while (d.getDay() % 6 === 0) d.setDate(d.getDate() + 1);
    return d;
  }
  normalizar(s?: string | null) {
    return (s ?? '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();
  }
}
