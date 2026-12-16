import { DecimalPipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ItemCatalogoPlacaDto, PlacaSelecionadaInput } from '../../core/servicos.models';

const CODIGOS_PLAQUETA = new Set([
  'plaq_alum',
  'plaq_inox',
  'etiq_void',
  'tag_rfid_metal',
  'tag_rfid_label',
]);

@Component({
  selector: 'app-montador-placas',
  imports: [FormsModule, DecimalPipe, MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <div class="montador-wrap">
      <div class="montador-topo">
        <div class="montador-titulo">
          <div class="montador-icone">
            <mat-icon>qr_code_2</mat-icon>
          </div>
          <div>
            <h3>Montador de Placas &amp; Insumos</h3>
            <p class="muted">
              Plaquetas metálicas, tags RFID, adesivos 3M VHB e itens personalizados com margem em tempo real.
            </p>
          </div>
        </div>

        <div class="montador-controles">
          <div class="btn-group">
            <button
              mat-stroked-button
              type="button"
              class="btn-sync"
              (click)="sincronizarComInventario()"
              matTooltip="Sincroniza plaquetas com o volume de Inventário Físico e calcula cola 3M VHB (1 tubo a cada 500 un)"
            >
              <mat-icon>bolt</mat-icon>
              Sincronizar c/ Inventário ({{ qtdInventario() | number }} un)
            </button>

            <button
              mat-stroked-button
              type="button"
              (click)="adicionarPersonalizado()"
              matTooltip="Adicionar placa ou etiqueta sob medida com descrição, unidade e custo próprios"
            >
              <mat-icon>tune</mat-icon>
              + Item Personalizado
            </button>
          </div>

          @if (materiaisDisponiveis().length > 0) {
            <div class="seletor-add">
              <select
                class="sel-material"
                aria-label="Selecionar material base de placa"
                [(ngModel)]="codigoSelecionado"
              >
                <option value="">Selecione um material base...</option>
                @for (mat of materiaisDisponiveis(); track mat.codigo) {
                  <option [value]="mat.codigo">
                    {{ mat.nome }} (sug. R$ {{ mat.precoSugerido | number:'1.2-2' }}/{{ mat.unidade }})
                  </option>
                }
              </select>
              <button
                mat-flat-button
                color="primary"
                type="button"
                class="btn-primario"
                (click)="adicionarPlacaBase()"
              >
                <mat-icon>add</mat-icon>
                Adicionar Placa
              </button>
            </div>
          }
        </div>
      </div>

      @if (placas().length === 0) {
        <div class="montador-vazio">
          <mat-icon>sell</mat-icon>
          <div>
            <strong>Nenhuma placa ou insumo configurado neste orçamento</strong>
            <p class="muted">
              Escolha um material base acima, clique em "+ Item Personalizado" ou use "Sincronizar c/ Inventário" para montar placas e adesivo automaticamente.
            </p>
          </div>
        </div>
      } @else {
        <div class="tabela-rolagem">
          <table class="dados montador-tabela">
            <thead>
              <tr>
                <th>Material</th>
                <th class="num">Unit. (R$)</th>
                <th>Margem</th>
                <th class="centro">Qtd.</th>
                <th class="num">Subtotal</th>
                <th class="centro col-acao"></th>
              </tr>
            </thead>
            <tbody>
              @for (pl of placas(); track $index) {
                @let cat = catalogoItem(pl);
                @let isCustom = ehCustom(pl, cat);
                @let precoUnit = precoEfetivo(pl, cat);
                @let custoUnit = custoEfetivo(pl, cat);
                @let abaixoCusto = custoUnit > 0 && precoUnit < custoUnit;
                @let margemPct = precoUnit > 0 && custoUnit > 0 ? ((precoUnit - custoUnit) / precoUnit) * 100 : 0;
                @let markupX = custoUnit > 0 ? precoUnit / custoUnit : 0;
                @let lotePequeno = ehPlaqueta(pl, cat) && pl.quantidade > 0 && pl.quantidade < 500;
                @let subtotal = pl.quantidade * precoUnit;

                <tr>
                  <td class="col-material">
                    @if (isCustom) {
                      <div class="custom-fields">
                        <input
                          class="inp-nome"
                          type="text"
                          placeholder="Descrição da placa / acabamento"
                          [ngModel]="pl.customNome ?? ''"
                          (ngModelChange)="atualizarCampo($index, 'customNome', $event)"
                        />
                        <div class="custom-sub">
                          <label class="sub-lbl">
                            Un.
                            <input
                              class="inp-un"
                              type="text"
                              placeholder="un"
                              [ngModel]="pl.customUnidade ?? 'un'"
                              (ngModelChange)="atualizarCampo($index, 'customUnidade', $event)"
                            />
                          </label>
                          <label class="sub-lbl">
                            Custo base R$
                            <input
                              class="inp-custo num"
                              type="number"
                              min="0"
                              step="0.01"
                              [ngModel]="pl.customCustoUnitario ?? 0"
                              (ngModelChange)="atualizarNumero($index, 'customCustoUnitario', $event)"
                            />
                          </label>
                        </div>
                      </div>
                    } @else {
                      <div class="item-info">
                        <strong>{{ cat?.nome ?? pl.codigo }}</strong>
                        <div class="item-badges">
                          <span class="badge-cod">{{ pl.codigo }}</span>
                          @if (lotePequeno) {
                            <span
                              class="pill pill-aviso"
                              matTooltip="Lotes inferiores a 500 unidades podem exigir taxa mínima de setup."
                            >
                              Lote &lt; 500 un
                            </span>
                          }
                        </div>
                      </div>
                    }
                  </td>

                  <td class="num col-preco">
                    <div class="preco-wrap">
                      <input
                        class="inp-preco num"
                        type="number"
                        min="0"
                        step="0.01"
                        [ngModel]="precoUnit"
                        (ngModelChange)="alterarPrecoUnitario($index, $event)"
                      />
                      @if (cat) {
                        <small class="muted ref-d30">Ref. R$ {{ cat.precoSugerido | number:'1.2-2' }}/{{ cat.unidade }}</small>
                      }
                      @if (abaixoCusto) {
                        <span class="pill pill-erro">Abaixo do custo base</span>
                      }
                    </div>
                  </td>

                  <td class="col-margem">
                    @if (custoUnit > 0) {
                      <span
                        class="pill"
                        [class.pill-erro]="abaixoCusto"
                        [class.pill-ok]="!abaixoCusto && margemPct >= 15"
                        [class.pill-info]="!abaixoCusto && margemPct < 15"
                      >
                        {{ margemPct | number:'1.1-1' }}% · {{ markupX | number:'1.2-2' }}x
                      </span>
                    } @else {
                      <span class="pill pill-neutro">Sem custo base</span>
                    }
                  </td>

                  <td class="col-qtd">
                    <div class="steppers">
                      <button type="button" class="step-btn step-500" (click)="ajustarQtd($index, -500)" title="-500">-500</button>
                      <button type="button" class="step-btn" (click)="ajustarQtd($index, -100)" title="-100">-100</button>
                      <input
                        class="inp-qtd num"
                        type="number"
                        min="0"
                        [ngModel]="pl.quantidade"
                        (ngModelChange)="definirQtd($index, $event)"
                      />
                      <button type="button" class="step-btn" (click)="ajustarQtd($index, 100)" title="+100">+100</button>
                      <button type="button" class="step-btn step-500" (click)="ajustarQtd($index, 500)" title="+500">+500</button>
                    </div>
                  </td>

                  <td class="num col-sub">
                    <strong>R$ {{ subtotal | number:'1.2-2' }}</strong>
                  </td>

                  <td class="centro col-acao">
                    <button
                      mat-icon-button
                      color="warn"
                      type="button"
                      class="btn-del-placa"
                      (click)="remover($index)"
                      aria-label="Remover item de placa"
                      matTooltip="Remover item"
                    >
                      <mat-icon>delete</mat-icon>
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>

        <div class="montador-rodape">
          <div class="rodape-metricas">
            <div class="metrica">
              <span>Total de Peças</span>
              <strong class="num">{{ resumo().totalPecas | number }} un</strong>
            </div>
            <div class="metrica">
              <span>Custo Base Total</span>
              <strong class="num">R$ {{ resumo().custoBaseTotal | number:'1.2-2' }}</strong>
            </div>
            <div class="metrica">
              <span>Margem Média</span>
              <strong class="num">{{ resumo().margemMediaPct | number:'1.1-1' }}%</strong>
            </div>
          </div>

          <div class="rodape-subtotal">
            <span>Subtotal Placas</span>
            <strong class="num">R$ {{ resumo().subtotalVenda | number:'1.2-2' }}</strong>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .montador-wrap {
      display: flex;
      flex-direction: column;
      gap: 20px;
    }
    .montador-topo {
      display: flex;
      flex-direction: column;
      align-items: stretch;
      gap: 14px;
    }
    .montador-titulo {
      display: flex;
      align-items: center;
      gap: 10px;
      h3 {
        margin: 0 0 2px;
        font-size: 0.96rem;
        font-weight: 700;
        color: var(--text-primary, #131b2e);
      }
    }
    .montador-icone {
      width: 34px;
      height: 34px;
      border-radius: 9px;
      background: var(--cyan-50, #eefcff);
      border: 1px solid var(--cyan-100, #d6f7ff);
      color: var(--navy-700, #002449);
      display: flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
    }
    .montador-controles {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: 12px 18px;
      align-items: center;
      width: 100%;
      padding-top: 12px;
      border-top: 1px solid rgba(15, 23, 42, 0.06);
    }
    .btn-sync {
      background: var(--cyan-50, #eefcff) !important;
      color: var(--navy-700, #002449) !important;
      border-color: var(--cyan-600, #0eaed4) !important;
    }
    .seletor-add {
      display: flex;
      flex-wrap: wrap;
      gap: 10px;
      align-items: center;
    }
    .sel-material {
      height: 34px;
      min-width: 240px;
      max-width: 340px;
      padding: 0 12px;
      border-radius: 9px;
      border: 1px solid rgba(15, 23, 42, 0.09);
      background: #f4f6fa;
      color: var(--text-primary, #131b2e);
      font-family: inherit;
      font-size: 0.82rem;
      transition: background-color 140ms ease, border-color 140ms ease, box-shadow 140ms ease;
      &:focus {
        outline: none;
        background: #ffffff;
        border-color: var(--navy-500, #0b3a66);
        box-shadow: 0 0 0 3px rgba(23, 211, 255, 0.22);
      }
    }
    .montador-vazio {
      display: flex;
      align-items: flex-start;
      gap: 12px;
      padding: 18px;
      border-radius: 10px;
      background: var(--surface-app, #f5f7fa);
      border: 1px dashed var(--border-default, #b7c0ce);
      mat-icon { color: var(--navy-500, #0b3a66); margin-top: 2px; flex-shrink: 0; }
      strong { display: block; margin-bottom: 3px; }
    }
    .montador-tabela {
      td {
        white-space: normal;
        vertical-align: middle;
      }
    }
    .item-info {
      display: flex;
      flex-direction: column;
      gap: 4px;
      strong { font-size: 0.85rem; color: var(--text-primary, #131b2e); }
    }
    .item-badges {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      align-items: center;
    }
    .badge-cod {
      font-family: var(--font-mono);
      font-size: 0.7rem;
      padding: 1px 6px;
      border-radius: 5px;
      background: var(--surface-sunken, #e9edf2);
      color: var(--text-secondary, #4c5770);
    }
    .custom-fields {
      display: flex;
      flex-direction: column;
      gap: 6px;
    }
    .custom-sub {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: center;
    }
    .sub-lbl {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      font-size: 0.72rem;
      color: var(--text-secondary, #4c5770);
    }
    .inp-nome, .inp-un, .inp-custo, .inp-preco, .inp-qtd {
      padding: 6px 9px;
      border-radius: 8px;
      border: 1px solid rgba(15, 23, 42, 0.09);
      background: #f4f6fa;
      color: var(--text-primary, #131b2e);
      font-family: inherit;
      font-size: 0.82rem;
      transition: background-color 140ms ease, border-color 140ms ease, box-shadow 140ms ease;
      &:focus {
        outline: none;
        background: #ffffff;
        border-color: var(--navy-500, #0b3a66);
        box-shadow: 0 0 0 3px rgba(23, 211, 255, 0.22);
      }
    }
    .inp-nome { width: 100%; min-width: 150px; }
    .inp-un { width: 48px; }
    .inp-custo { width: 72px; }
    .inp-preco { width: 68px; text-align: right; font-weight: 600; }
    .col-material { white-space: normal !important; min-width: 115px; }
    .montador-tabela th, .montador-tabela td { padding: 8px 5px !important; }
    .preco-wrap {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 3px;
    }
    .ref-d30 { font-size: 0.7rem; white-space: nowrap; }
    .col-margem {
      white-space: nowrap !important;
      .pill { padding: 2px 7px; font-size: 0.72rem; }
    }
    .steppers {
      display: inline-flex;
      align-items: center;
      gap: 2px;
    }
    .step-btn {
      height: 26px;
      padding: 0 4px;
      border-radius: 6px;
      border: 1px solid var(--border-default, #b7c0ce);
      background: #ffffff;
      color: var(--text-secondary, #4c5770);
      font-size: 0.68rem;
      font-weight: 600;
      cursor: pointer;
      &:hover {
        background: var(--surface-app, #f5f7fa);
        color: var(--navy-700, #002449);
      }
    }
    .inp-qtd {
      width: 60px;
      height: 26px;
      padding: 2px 4px;
      text-align: center;
      font-weight: 700;
      border-color: var(--navy-500, #0b3a66);
    }
    @media (max-width: 1360px) {
      .step-500 { display: none; }
      .col-material { min-width: 90px; }
    }
    .col-sub { white-space: nowrap !important; }
    .col-sub strong {
      font-size: 0.86rem;
      color: var(--navy-700, #002449);
      white-space: nowrap;
    }
    .col-acao {
      width: 34px;
      padding-left: 2px !important;
      padding-right: 2px !important;
    }
    .btn-del-placa {
      width: 30px !important;
      height: 30px !important;
      padding: 3px !important;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      mat-icon { font-size: 18px; width: 18px; height: 18px; }
    }
    .centro { text-align: center; }
    .montador-rodape {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 12px;
      padding: 12px 14px;
      border-radius: 10px;
      background: var(--surface-app, #f5f7fa);
      border: 1px solid var(--border-subtle, #d6dce5);
    }
    .rodape-metricas {
      display: flex;
      flex-wrap: wrap;
      gap: 18px;
      align-items: center;
    }
    .metrica {
      display: flex;
      flex-direction: column;
      gap: 1px;
      span { font-size: 0.72rem; color: var(--text-secondary, #4c5770); }
      strong { font-size: 0.88rem; color: var(--text-primary, #131b2e); }
    }
    .rodape-subtotal {
      display: flex;
      align-items: baseline;
      gap: 10px;
      span { font-size: 0.8rem; font-weight: 600; color: var(--text-secondary, #4c5770); }
      strong { font-size: 1.15rem; font-weight: 700; color: var(--navy-700, #002449); }
    }
  `],
})
export class MontadorPlacasComponent {
  readonly catalogo = input<ItemCatalogoPlacaDto[]>([]);
  readonly placas = input<PlacaSelecionadaInput[]>([]);
  readonly qtdInventario = input<number>(0);
  readonly placasChange = output<PlacaSelecionadaInput[]>();

  codigoSelecionado = '';

  readonly materiaisDisponiveis = computed(() => {
    const usadas = new Set(this.placas().map(p => p.codigo.toLowerCase()));
    return this.catalogo().filter(c => c.ativo && !usadas.has(c.codigo.toLowerCase()));
  });

  readonly resumo = computed(() => {
    let totalPecas = 0;
    let custoBaseTotal = 0;
    let subtotalVenda = 0;

    for (const pl of this.placas()) {
      const cat = this.catalogoItem(pl);
      const qtd = Math.max(0, Number(pl.quantidade) || 0);
      const unit = this.precoEfetivo(pl, cat);
      const custo = this.custoEfetivo(pl, cat);
      totalPecas += qtd;
      custoBaseTotal += qtd * custo;
      subtotalVenda += qtd * unit;
    }

    const margemMediaPct =
      subtotalVenda > 0 && custoBaseTotal > 0
        ? ((subtotalVenda - custoBaseTotal) / subtotalVenda) * 100
        : 0;

    return { totalPecas, custoBaseTotal, subtotalVenda, margemMediaPct };
  });

  catalogoItem(pl: PlacaSelecionadaInput): ItemCatalogoPlacaDto | undefined {
    const cod = (pl.codigo ?? '').toLowerCase();
    return this.catalogo().find(c => c.codigo.toLowerCase() === cod);
  }

  ehCustom(pl: PlacaSelecionadaInput, cat?: ItemCatalogoPlacaDto): boolean {
    return !cat && (!!pl.customNome || (pl.codigo ?? '').startsWith('livre_'));
  }

  ehPlaqueta(pl: PlacaSelecionadaInput, cat?: ItemCatalogoPlacaDto): boolean {
    const cod = (pl.codigo ?? '').toLowerCase();
    if (CODIGOS_PLAQUETA.has(cod)) return true;
    return cod !== 'cola_adesivo' && (cat?.qtdMinima ?? 0) >= 500;
  }

  precoEfetivo(pl: PlacaSelecionadaInput, cat?: ItemCatalogoPlacaDto): number {
    if (pl.valorUnitarioOverride != null) return Number(pl.valorUnitarioOverride) || 0;
    return cat?.precoSugerido ?? 0;
  }

  custoEfetivo(pl: PlacaSelecionadaInput, cat?: ItemCatalogoPlacaDto): number {
    if (cat) return cat.precoMinimo;
    return Number(pl.customCustoUnitario ?? 0) || 0;
  }

  adicionarPlacaBase(): void {
    const disponiveis = this.materiaisDisponiveis();
    const escolhido =
      disponiveis.find(m => m.codigo === this.codigoSelecionado) ?? disponiveis[0];
    if (!escolhido) return;

    const qtdInicial =
      escolhido.codigo === 'cola_adesivo'
        ? Math.max(1, Math.ceil((this.qtdInventario() || 500) / 500))
        : Math.max(escolhido.qtdMinima || 100, this.qtdInventario() || 0);

    const novo: PlacaSelecionadaInput = {
      codigo: escolhido.codigo,
      quantidade: qtdInicial,
      valorUnitarioOverride: null,
    };
    this.codigoSelecionado = '';
    this.placasChange.emit([...this.placas(), novo]);
  }

  adicionarPersonalizado(): void {
    const slug = `livre_${Date.now().toString(36)}`;
    const novo: PlacaSelecionadaInput = {
      codigo: slug,
      quantidade: Math.max(100, this.qtdInventario() || 0),
      valorUnitarioOverride: 1.0,
      customNome: 'Placa / Etiqueta Personalizada',
      customUnidade: 'un',
      customCustoUnitario: 0.5,
    };
    this.placasChange.emit([...this.placas(), novo]);
  }

  sincronizarComInventario(): void {
    const itensAlvo = this.qtdInventario() > 0 ? Math.floor(this.qtdInventario()) : 1000;
    const cat = this.catalogo();
    let lista = this.placas().map(p => ({ ...p }));

    const idxPlaca = lista.findIndex(p => CODIGOS_PLAQUETA.has(p.codigo.toLowerCase()));
    if (idxPlaca >= 0) {
      lista[idxPlaca] = { ...lista[idxPlaca], quantidade: itensAlvo };
    } else {
      const catPlaca =
        cat.find(c => c.codigo.toLowerCase() === 'plaq_alum') ??
        cat.find(c => c.ativo && c.codigo.toLowerCase() !== 'cola_adesivo');
      lista.push({
        codigo: catPlaca?.codigo ?? 'plaq_alum',
        quantidade: itensAlvo,
        valorUnitarioOverride: null,
      });
    }

    const tubosCola = Math.max(1, Math.ceil(itensAlvo / 500));
    const idxCola = lista.findIndex(p => p.codigo.toLowerCase() === 'cola_adesivo');
    if (idxCola >= 0) {
      lista[idxCola] = { ...lista[idxCola], quantidade: tubosCola };
    } else {
      const catCola = cat.find(c => c.codigo.toLowerCase() === 'cola_adesivo');
      if (catCola || cat.length === 0) {
        lista.push({
          codigo: catCola?.codigo ?? 'cola_adesivo',
          quantidade: tubosCola,
          valorUnitarioOverride: null,
        });
      }
    }

    this.placasChange.emit(lista);
  }

  alterarPrecoUnitario(idx: number, valor: number): void {
    const num = Math.max(0, Number(valor) || 0);
    const lista = this.placas().map((p, i) => {
      if (i !== idx) return p;
      const cat = this.catalogoItem(p);
      const override =
        cat && Math.abs(num - cat.precoSugerido) < 0.0001 ? null : Math.round(num * 100) / 100;
      return { ...p, valorUnitarioOverride: override };
    });
    this.placasChange.emit(lista);
  }

  ajustarQtd(idx: number, delta: number): void {
    const atual = this.placas()[idx]?.quantidade ?? 0;
    this.definirQtd(idx, atual + delta);
  }

  definirQtd(idx: number, valor: number): void {
    const qtd = Math.max(0, Math.floor(Number(valor) || 0));
    const lista = this.placas().map((p, i) => (i === idx ? { ...p, quantidade: qtd } : p));
    this.placasChange.emit(lista);
  }

  atualizarCampo(idx: number, campo: 'customNome' | 'customUnidade', valor: string): void {
    const lista = this.placas().map((p, i) => (i === idx ? { ...p, [campo]: valor } : p));
    this.placasChange.emit(lista);
  }

  atualizarNumero(idx: number, campo: 'customCustoUnitario', valor: number): void {
    const num = Math.max(0, Number(valor) || 0);
    const lista = this.placas().map((p, i) => (i === idx ? { ...p, [campo]: num } : p));
    this.placasChange.emit(lista);
  }

  remover(idx: number): void {
    this.placasChange.emit(this.placas().filter((_, i) => i !== idx));
  }
}
