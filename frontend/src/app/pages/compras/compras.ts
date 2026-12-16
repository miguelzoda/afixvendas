import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/api.service';
import { ComprasService } from '../../core/compras.service';
import {
  CategoriaCompra,
  CriarLancamentoCompraRequest,
  CriarProjetoCompraRequest,
  OrigemLancamentoCompra,
  ProjetoCompraDetalheDto,
  ProjetoCompraResumoDto,
  StatusProjetoCompra,
} from '../../core/compras.models';

@Component({
  selector: 'app-compras',
  imports: [
    FormsModule,
    DatePipe,
    DecimalPipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressBarModule,
    MatTooltipModule,
  ],
  templateUrl: './compras.html',
  styleUrl: './compras.scss',
})
export class ComprasPage implements OnInit {
  private readonly svc = inject(ComprasService);
  readonly auth = inject(AuthService);

  readonly projetos = signal<ProjetoCompraResumoDto[]>([]);
  readonly detalhe = signal<ProjetoCompraDetalheDto | null>(null);
  readonly carregando = signal(false);
  readonly salvando = signal(false);
  readonly sincronizando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);

  busca = '';
  filtroStatus: StatusProjetoCompra | '' = '';
  filtroCategoria: CategoriaCompra | '' = '';
  filtroOrigem: OrigemLancamentoCompra | '' = '';

  exibirNovoProjeto = signal(false);
  novoProjeto: CriarProjetoCompraRequest = this.criarProjetoPadrao();

  codigoProjetoEdit = '';
  statusEdit: StatusProjetoCompra = 'Aberto';

  lancamento: CriarLancamentoCompraRequest = this.criarLancamentoPadrao();

  readonly estouroPrevisto = computed(() => {
    const det = this.detalhe();
    if (!det) return null;
    const caixa = det.caixinhas.find(c => c.categoria === this.lancamento.categoria);
    if (!caixa || (this.lancamento.valor || 0) <= 0) return null;
    const apos = caixa.realizadoTotal + this.lancamento.valor;
    if (apos <= caixa.orcado) return null;
    return {
      rotulo: caixa.rotulo,
      orcado: caixa.orcado,
      apos,
      excesso: apos - caixa.orcado,
    };
  });

  readonly lancamentosFiltrados = computed(() => {
    const det = this.detalhe();
    if (!det) return [];
    return det.lancamentos.filter(l => {
      if (this.filtroCategoria && l.categoria !== this.filtroCategoria) return false;
      if (this.filtroOrigem && l.origem !== this.filtroOrigem) return false;
      return true;
    });
  });

  ngOnInit(): void {
    void this.carregarProjetos();
  }

  async carregarProjetos(selecionarId?: string): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const lista = await this.svc.listarProjetos(this.busca, this.filtroStatus);
      this.projetos.set(lista);
      const alvo = selecionarId ?? this.detalhe()?.resumo.id ?? lista[0]?.id;
      if (alvo && lista.some(p => p.id === alvo)) {
        await this.selecionarProjeto(alvo);
      } else if (lista.length === 0) {
        this.detalhe.set(null);
      }
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  async selecionarProjeto(id: string): Promise<void> {
    this.erro.set(null);
    try {
      const det = await this.svc.obterProjeto(id);
      this.detalhe.set(det);
      this.codigoProjetoEdit = det.resumo.codigoProjeto ?? '';
      this.statusEdit = det.resumo.status;
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async criarNovoProjeto(): Promise<void> {
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const criado = await this.svc.criarProjeto(this.novoProjeto);
      this.novoProjeto = this.criarProjetoPadrao();
      this.exibirNovoProjeto.set(false);
      this.feedback.set(`Projeto "${criado.resumo.titulo}" criado com caixinhas congeladas.`);
      await this.carregarProjetos(criado.resumo.id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async salvarCabecalhoProjeto(): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const att = await this.svc.atualizarProjeto(id, {
        codigoProjeto: this.codigoProjetoEdit,
        status: this.statusEdit,
      });
      this.detalhe.set(att);
      this.feedback.set('Dados do projeto atualizados.');
      await this.carregarProjetos(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async lancarRapido(): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.salvando.set(true);
    try {
      const att = await this.svc.lancarDespesa(id, this.lancamento);
      this.detalhe.set(att);
      this.lancamento = this.criarLancamentoPadrao(this.lancamento.categoria);
      this.feedback.set('Despesa lançada na caixinha.');
      await this.carregarProjetos(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  async excluirLancamento(lancamentoId: string): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id || !confirm('Excluir este lançamento?')) return;
    this.erro.set(null);
    try {
      const att = await this.svc.excluirLancamento(id, lancamentoId);
      this.detalhe.set(att);
      await this.carregarProjetos(id);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async sincronizarApp(): Promise<void> {
    const id = this.detalhe()?.resumo.id;
    if (!id) return;
    this.erro.set(null);
    this.feedback.set(null);
    this.sincronizando.set(true);
    try {
      const res = await this.svc.sincronizarApp(id);
      if (res.projeto) this.detalhe.set(res.projeto);
      if (res.conectado) {
        this.feedback.set(res.mensagem);
        await this.carregarProjetos(id);
      } else {
        this.erro.set(res.mensagem);
      }
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.sincronizando.set(false);
    }
  }

  private criarProjetoPadrao(): CriarProjetoCompraRequest {
    return {
      titulo: '',
      clienteNome: '',
      clienteCnpj: '',
      codigoProjeto: '',
      budgetAereo: 0,
      budgetHospedagem: 0,
      budgetVeiculoCombustivel: 0,
      budgetAlimentacao: 0,
      budgetPlacasInsumos: 0,
      budgetOutros: 0,
    };
  }

  private criarLancamentoPadrao(cat: CategoriaCompra = 'Hospedagem'): CriarLancamentoCompraRequest {
    return {
      categoria: cat,
      dataDespesa: new Date().toISOString().slice(0, 10),
      descricao: '',
      fornecedor: '',
      valor: 0,
      numeroNfOuRecibo: '',
      justificativaEstouro: '',
    };
  }
}
