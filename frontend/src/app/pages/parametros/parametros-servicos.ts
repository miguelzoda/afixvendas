import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ApiService, mensagemErro } from '../../core/api.service';
import { ParametroRegional } from '../../core/models';
import { ServicosService } from '../../core/servicos.service';
import { ViagemV2Service } from '../../core/viagem-v2.service';
import { ParametrosViagemV2Dto } from '../../core/viagem-v2.models';
import {
  CargoMdoDto,
  ItemCatalogoCivilDto,
  ItemCatalogoPlacaDto,
  MatrizSetorPorteDto,
  ParametrosComerciaisServicosDto,
  SETORES_AFIXCODE,
} from '../../core/servicos.models';

@Component({
  selector: 'app-parametros-servicos',
  imports: [
    FormsModule,
    DecimalPipe,
    MatCardModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
  ],
  template: `
    @if (msg()) {
      <div class="alerta ok"><mat-icon>check_circle</mat-icon><span>{{ msg() }}</span></div>
    }
    @if (erro()) {
      <div class="alerta erro"><mat-icon>error</mat-icon><span>{{ erro() }}</span></div>
    }

    <mat-button-toggle-group [value]="secao()" (change)="secao.set($event.value)" class="subnav" aria-label="Seções de Serviços">
      <mat-button-toggle value="comercial">Comercial &amp; Pisos</mat-button-toggle>
      <mat-button-toggle value="cargos">Cargos MDO</mat-button-toggle>
      <mat-button-toggle value="matriz">Matriz Setor/Porte</mat-button-toggle>
      <mat-button-toggle value="placas">Placas (Montador) &amp; Civil</mat-button-toggle>
      <mat-button-toggle value="viagem">Viagem &amp; Tabela Regional</mat-button-toggle>
    </mat-button-toggle-group>

    @if (secao() === 'comercial') {
      @if (comercial(); as c) {
        <mat-card appearance="outlined" class="card-pad">
          <div class="section-header">
            <div>
              <h2>Impostos, ADM &amp; Pisos</h2>
              <p class="muted">Parâmetros de formação de preço e pisos mínimos por escopo.</p>
            </div>
            <button mat-flat-button color="primary" type="button" class="btn-primario" (click)="salvarComercial()">
              <mat-icon>save</mat-icon> Salvar Comercial
            </button>
          </div>

          <div class="g12">
            <mat-form-field appearance="outline" class="c-3"><mat-label>ADM / COM (fração)</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.admComPercentual" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Imp. PATRIMÔNIO</mat-label><input matInput type="number" step="0.0001" [(ngModel)]="c.impostoPatrimonio" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Imp. SOL. ADM.</mat-label><input matInput type="number" step="0.0001" [(ngModel)]="c.impostoSolAdm" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Teto Denominador V1</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.tetoDenominadorV1" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Piso INV (R$)</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoInv" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Piso CTB (R$)</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoCtb" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Piso INV+CTB (R$)</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoInvCtb" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Piso AVAL (R$)</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoAval" /></mat-form-field>
          </div>

          <h3>Presets de Margem</h3>
          <div class="g12">
            <mat-form-field appearance="outline" class="c-3"><mat-label>Emergencial</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemDesespero" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Mínimo</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemMinimo" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Padrão</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemPadrao" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-3"><mat-label>Desejável</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemDesejavel" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-4"><mat-label>Alta</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemAlta" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-4"><mat-label>Excelente</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemExcelente" /></mat-form-field>
            <mat-form-field appearance="outline" class="c-4"><mat-label>Top</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemTop" /></mat-form-field>
          </div>

          <h3>Fator de Porte &amp; Equipe</h3>
          <div class="form-grid">
            <mat-form-field appearance="outline"><mat-label>Fator Porte &le; 1.000</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.fatorPorteAte1000" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Fator Porte &le; 3.000</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.fatorPorteAte3000" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Fator Porte &gt; 3.000</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.fatorPorteAcima3000" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Auxiliares / Supervisor</mat-label><input matInput type="number" step="1" [(ngModel)]="c.auxiliaresPorSupervisor" /></mat-form-field>
          </div>
        </mat-card>
      }
    }

    @if (secao() === 'cargos') {
      <mat-card appearance="outlined" class="card-pad">
        <div class="section-header">
          <div>
            <h2>Cargos e Encargos de Mão de Obra</h2>
            <p class="muted">Salário mensal e encargos utilizados na composição de horas das equipes.</p>
          </div>
        </div>
        <div class="tabela-rolagem">
          <table class="dados">
            <thead>
              <tr>
                <th>Cargo</th>
                <th>Grupo</th>
                <th class="num">Salário R$</th>
                <th class="num">Encargos (fração)</th>
                <th class="num">Custo/h</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (cargo of cargos(); track cargo.id) {
                <tr>
                  <td><strong>{{ cargo.nome }}</strong></td>
                  <td><span class="pill pill-neutro">{{ cargo.grupo }}</span></td>
                  <td class="num"><input class="inp num" type="number" step="10" [(ngModel)]="cargo.salarioMensal" /></td>
                  <td class="num"><input class="inp num" type="number" step="0.01" [(ngModel)]="cargo.percentualEncargos" /></td>
                  <td class="num">R$ {{ cargo.custoHora | number:'1.2-2' }}</td>
                  <td class="direita">
                    <button mat-stroked-button type="button" (click)="salvarCargo(cargo)">Salvar</button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>
    }

    @if (secao() === 'matriz') {
      <mat-card appearance="outlined" class="card-pad">
        <div class="section-header">
          <div>
            <h2>Matriz de Produtividade por Setor e Porte</h2>
            <p class="muted">Capacidade diária de atendimento e horas de saneamento por faixa de itens.</p>
          </div>
        </div>
        <div class="form-grid" style="max-width: 420px;">
          <mat-form-field appearance="outline">
            <mat-label>Filtrar Setor</mat-label>
            <mat-select [ngModel]="setorFiltro()" (ngModelChange)="setorFiltro.set($event)">
              @for (s of setores; track s.id) {
                <mat-option [value]="s.id">{{ s.id }} - {{ s.nome }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        </div>
        <div class="tabela-rolagem">
          <table class="dados">
            <thead>
              <tr>
                <th>Faixa</th>
                <th class="num">Físico/d</th>
                <th class="num">Contábil/d</th>
                <th class="num">Aval/d</th>
                <th class="num">Saneam (h)</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (m of matrizesFiltradas(); track m.id) {
                <tr>
                  <td>{{ m.faixaDescricao }}</td>
                  <td class="num"><input class="inp num" type="number" [(ngModel)]="m.prodFisico" /></td>
                  <td class="num"><input class="inp num" type="number" [(ngModel)]="m.prodContabil" /></td>
                  <td class="num"><input class="inp num" type="number" [(ngModel)]="m.prodAvaliacao" /></td>
                  <td class="num"><input class="inp num" type="number" [(ngModel)]="m.horasSaneamento" /></td>
                  <td class="direita"><button mat-stroked-button type="button" (click)="salvarMatriz(m)">Salvar</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>
    }

    @if (secao() === 'placas') {
      <mat-card appearance="outlined" class="card-pad">
        <div class="section-header">
          <div>
            <h2>Parâmetros Base de Placas &amp; Insumos (Montador)</h2>
            <p class="muted">Itens base (padrão AfixPrice D30) utilizados pelo Montador de Placas na montagem do orçamento.</p>
          </div>
          <div class="btn-group">
            <button mat-stroked-button type="button" (click)="toggleNovoInsumo()">
              <mat-icon>{{ adicionandoPlaca() ? 'close' : 'add' }}</mat-icon>
              {{ adicionandoPlaca() ? 'Cancelar' : 'Novo Insumo Base' }}
            </button>
            <button mat-stroked-button type="button" (click)="restaurarPadroesPlacas()" [disabled]="ocupadoPlacas()">
              <mat-icon>restart_alt</mat-icon> Restaurar Padrões Oficiais
            </button>
          </div>
        </div>

        @if (adicionandoPlaca()) {
          <div class="novo-insumo-box">
            <div class="form-grid-compact">
              <mat-form-field appearance="outline">
                <mat-label>Nome / Descrição</mat-label>
                <input matInput [(ngModel)]="novaPlaca.nome" placeholder="Ex.: Plaqueta Patrimonial Alumínio" />
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Unidade</mat-label>
                <input matInput [(ngModel)]="novaPlaca.unidade" placeholder="un" />
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Custo Direto (R$)</mat-label>
                <input matInput type="number" min="0" step="0.01" [(ngModel)]="novaPlaca.precoMinimo" />
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Preço Sugerido (R$)</mat-label>
                <input matInput type="number" min="0" step="0.01" [(ngModel)]="novaPlaca.precoSugerido" />
              </mat-form-field>
            </div>
            <div class="novo-insumo-rodape">
              @let prev = calcularMargem(novaPlaca.precoMinimo, novaPlaca.precoSugerido);
              <span class="pill" [class]="prev.classe">Margem: {{ prev.texto }}</span>
              <button
                mat-flat-button
                type="button"
                class="btn-primario"
                (click)="criarPlacaBase()"
                [disabled]="ocupadoPlacas() || !novaPlaca.nome.trim()"
              >
                <mat-icon>save</mat-icon> Adicionar Insumo Base
              </button>
            </div>
          </div>
        }

        <div class="tabela-rolagem">
          <table class="dados">
            <thead>
              <tr>
                <th>Nome / Descrição</th>
                <th>Unidade</th>
                <th class="num">Custo Direto (R$)</th>
                <th class="num">Preço Sugerido (R$)</th>
                <th>Margem / Markup</th>
                <th class="direita">Ações</th>
              </tr>
            </thead>
            <tbody>
              @for (p of placas(); track p.id) {
                @let m = calcularMargem(p.precoMinimo, p.precoSugerido);
                <tr>
                  <td>
                    <input class="inp inp-nome" type="text" [(ngModel)]="p.nome" aria-label="Nome do insumo" />
                  </td>
                  <td>
                    <input class="inp inp-un" type="text" [(ngModel)]="p.unidade" aria-label="Unidade" />
                  </td>
                  <td class="num">
                    <input class="inp num" type="number" min="0" step="0.01" [(ngModel)]="p.precoMinimo" aria-label="Custo direto" />
                  </td>
                  <td class="num">
                    <input class="inp num" type="number" min="0" step="0.01" [(ngModel)]="p.precoSugerido" aria-label="Preço sugerido" />
                  </td>
                  <td>
                    <span class="pill" [class]="m.classe">{{ m.texto }}</span>
                  </td>
                  <td class="direita acoes-cell">
                    <button mat-stroked-button type="button" (click)="salvarPlaca(p)" [disabled]="ocupadoPlacas()">Salvar</button>
                    <button
                      mat-icon-button
                      color="warn"
                      type="button"
                      (click)="excluirPlaca(p)"
                      [disabled]="ocupadoPlacas()"
                      matTooltip="Excluir insumo base"
                      aria-label="Excluir insumo base"
                    >
                      <mat-icon>delete</mat-icon>
                    </button>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="6" class="muted">Nenhum insumo base configurado. Clique em "Restaurar Padrões Oficiais".</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>

      <mat-card appearance="outlined" class="card-pad">
        <div class="section-header">
          <div>
            <h2>Tabela Civil (Imóveis)</h2>
            <p class="muted">Valores base para avaliação de imóveis por escopo de laudo.</p>
          </div>
        </div>
        <div class="tabela-rolagem">
          <table class="dados">
            <thead>
              <tr>
                <th>Imóvel</th>
                <th class="num">Completa R$</th>
                <th class="num">Somente VU R$</th>
                <th class="num">Seguros R$</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (cv of civil(); track cv.id) {
                <tr>
                  <td>{{ cv.nome }}</td>
                  <td class="num"><input class="inp num" type="number" step="50" [(ngModel)]="cv.valorCompleta" /></td>
                  <td class="num"><input class="inp num" type="number" step="50" [(ngModel)]="cv.valorSomenteVu" /></td>
                  <td class="num"><input class="inp num" type="number" step="50" [(ngModel)]="cv.valorSeguros" /></td>
                  <td class="direita"><button mat-stroked-button type="button" (click)="salvarCivil(cv)">Salvar</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>
    }

    @if (secao() === 'viagem') {
      @if (viagem(); as v) {
        <mat-card appearance="outlined" class="card-pad">
          <div class="section-header">
            <div>
              <h2>Regras Oficiais de Viagem (AfixVendas)</h2>
              <p class="muted">Parâmetros operacionais da calculadora V2 de deslocamento, alimentação e polos.</p>
            </div>
            <button mat-flat-button color="primary" type="button" class="btn-primario" (click)="salvarViagem()">
              <mat-icon>save</mat-icon> Salvar Viagem
            </button>
          </div>
          <div class="form-grid">
            <mat-form-field appearance="outline"><mat-label>Base Cidade</mat-label><input matInput [(ngModel)]="v.baseCidade" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Base UF</mat-label><input matInput [(ngModel)]="v.baseUf" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Passageiros / Carro</mat-label><input matInput type="number" [(ngModel)]="v.passageirosPorCarro" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Raio Bate-Volta (km)</mat-label><input matInput type="number" [(ngModel)]="v.raioBateVoltaKm" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Raio Carro Base (km)</mat-label><input matInput type="number" [(ngModel)]="v.raioCarroBaseKm" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Raio Polos (km)</mat-label><input matInput type="number" [(ngModel)]="v.raioPoloKm" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Alim. Bate-Volta (R$)</mat-label><input matInput type="number" [(ngModel)]="v.alimentacaoBateVolta" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Alim. Pernoite (R$)</mat-label><input matInput type="number" [(ngModel)]="v.alimentacaoPernoite" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Taxa Única Km (Comb+Pedágio)</mat-label><input matInput type="number" step="0.05" [(ngModel)]="v.custoKmTaxaUnica" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Locomoção s/ Carro (R$/d)</mat-label><input matInput type="number" [(ngModel)]="v.locomocaoDiariaSemCarro" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>% Outros (fração)</mat-label><input matInput type="number" step="0.01" [(ngModel)]="v.percentualOutros" /></mat-form-field>
          </div>
        </mat-card>
      }

      <mat-card appearance="outlined" class="card-pad">
        <div class="section-header">
          <div>
            <h2>Custos por UF / Classificação</h2>
            <p class="muted">Valores regionais de hospedagem, locação de carro e passagens aéreas lidos pela calculadora de viagem.</p>
          </div>
          <div class="btn-group">
            <mat-form-field appearance="outline" class="filtro-uf">
              <mat-label>Filtrar UF ou região</mat-label>
              <input matInput [ngModel]="filtroRegional()" (ngModelChange)="filtroRegional.set($event)" placeholder="Ex.: SP, Capital, Sul" />
              @if (filtroRegional()) {
                <button matSuffix mat-icon-button type="button" (click)="filtroRegional.set('')" aria-label="Limpar filtro">
                  <mat-icon>close</mat-icon>
                </button>
              }
            </mat-form-field>
          </div>
        </div>

        <div class="regionais tabela-rolagem">
          <table class="dados">
            <thead>
              <tr>
                <th>Classificação</th>
                <th>Região</th>
                <th class="num">Hospedagem (duplo)</th>
                <th class="num">Alimentação/téc.</th>
                <th class="num">Locação carro</th>
                <th class="num">Locom. diária</th>
                <th class="num">Locom. único</th>
                <th>Usa aéreo</th>
                <th class="num">Passagem</th>
                <th class="num">Passagem antecip.</th>
                <th class="num">% Outros</th>
                <th>Conta FDS</th>
              </tr>
            </thead>
            <tbody>
              @for (r of regionaisFiltradas(); track r.id) {
                <tr [class.alterado]="alteradosRegionais().has(r.id)">
                  <td><strong>{{ r.codigo }}</strong></td>
                  <td>{{ r.regiao }}</td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.hospedagemDiariaDuplo" (ngModelChange)="editarRegional(r, 'hospedagemDiariaDuplo', +$event)" /></td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.alimentacaoDiariaTecnico" (ngModelChange)="editarRegional(r, 'alimentacaoDiariaTecnico', +$event)" /></td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.locacaoCarroDiaria" (ngModelChange)="editarRegional(r, 'locacaoCarroDiaria', +$event)" /></td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.locomocaoDiaria" (ngModelChange)="editarRegional(r, 'locomocaoDiaria', +$event)" /></td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.locomocaoUnico" (ngModelChange)="editarRegional(r, 'locomocaoUnico', +$event)" /></td>
                  <td><mat-checkbox [checked]="r.usaAereo" (change)="editarRegional(r, 'usaAereo', $event.checked)" /></td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.passagemAerea" (ngModelChange)="editarRegional(r, 'passagemAerea', +$event)" /></td>
                  <td class="num"><input class="inp num" type="number" [ngModel]="r.passagemAereaAntecedencia" (ngModelChange)="editarRegional(r, 'passagemAereaAntecedencia', +$event)" /></td>
                  <td class="num"><input class="inp num" type="number" step="0.1" [ngModel]="pct(r.percentualOutros)" (ngModelChange)="editarRegional(r, 'percentualOutros', (+$event || 0) / 100)" /></td>
                  <td><mat-checkbox [checked]="r.trabalhaFimDeSemana" (change)="editarRegional(r, 'trabalhaFimDeSemana', $event.checked)" /></td>
                </tr>
              } @empty {
                <tr><td colspan="12" class="muted">Nenhuma classificação regional encontrada.</td></tr>
              }
            </tbody>
          </table>
        </div>

        <div class="acoes-rodape">
          <button mat-flat-button type="button" class="btn-primario" [disabled]="!alteradosRegionais().size || salvandoRegionais()" (click)="salvarRegionais()">
            <mat-icon>save</mat-icon> Salvar alterações ({{ alteradosRegionais().size }})
          </button>
          <button mat-stroked-button type="button" [disabled]="!alteradosRegionais().size || salvandoRegionais()" (click)="carregarRegionais()">
            Descartar
          </button>
        </div>
      </mat-card>
    }
  `,
  styles: [`
    .subnav { margin: 4px 0 14px; flex-wrap: wrap; }
    .card-pad { padding: 18px !important; margin-bottom: 14px; }
    .inp {
      width: 84px;
      padding: 6px 8px;
      border-radius: 6px;
      border: 1px solid var(--border-default, #b7c0ce);
      background: var(--surface-card, #ffffff);
      color: var(--text-primary, #131b2e);
      font-size: 12.5px;
    }
    .inp-nome { width: 100%; min-width: 360px; }
    .inp-un { width: 58px; text-align: center; }
    .acoes-cell { display: flex; align-items: center; justify-content: flex-end; gap: 4px; }
    .novo-insumo-box {
      padding: 14px;
      margin-bottom: 14px;
      border-radius: var(--radius-md, 10px);
      background: var(--surface-app, #f5f7fa);
      border: 1px solid var(--border-subtle, #d6dce5);
    }
    .novo-insumo-rodape {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 12px;
      flex-wrap: wrap;
    }
    .filtro-uf { width: 240px; max-width: 100%; }
    .regionais { max-height: 520px; overflow: auto; }
    tr.alterado td { background: var(--state-warning-bg, #fdf3e1); }
    .acoes-rodape { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; margin-top: 14px; }
  `],
})
export class ParametrosServicosTab implements OnInit {
  private readonly svc = inject(ServicosService);
  private readonly viagemSvc = inject(ViagemV2Service);
  private readonly api = inject(ApiService);
  private readonly snack = inject(MatSnackBar);

  readonly secao = signal<'comercial' | 'cargos' | 'matriz' | 'placas' | 'viagem'>('comercial');

  readonly setores = SETORES_AFIXCODE;
  readonly setorFiltro = signal(6);
  readonly comercial = signal<ParametrosComerciaisServicosDto | null>(null);
  readonly viagem = signal<ParametrosViagemV2Dto | null>(null);
  readonly cargos = signal<CargoMdoDto[]>([]);
  readonly matrizes = signal<MatrizSetorPorteDto[]>([]);
  readonly placas = signal<ItemCatalogoPlacaDto[]>([]);
  readonly civil = signal<ItemCatalogoCivilDto[]>([]);

  readonly regionais = signal<ParametroRegional[]>([]);
  readonly alteradosRegionais = signal(new Set<number>());
  readonly filtroRegional = signal('');
  readonly salvandoRegionais = signal(false);

  readonly adicionandoPlaca = signal(false);
  readonly ocupadoPlacas = signal(false);
  novaPlaca: ItemCatalogoPlacaDto = this.criarNovaPlacaPadrao();

  readonly msg = signal<string | null>(null);
  readonly erro = signal<string | null>(null);

  readonly matrizesFiltradas = computed(() =>
    this.matrizes().filter(m => m.setorId === this.setorFiltro()),
  );

  readonly regionaisFiltradas = computed(() => {
    const termo = this.filtroRegional().trim().toLowerCase();
    if (!termo) return this.regionais();
    return this.regionais().filter(r =>
      `${r.codigo} ${r.regiao} ${r.estado} ${r.uf}`.toLowerCase().includes(termo),
    );
  });

  async ngOnInit(): Promise<void> {
    await Promise.all([this.carregar(), this.carregarRegionaisPromise()]);
  }

  async carregar(): Promise<void> {
    try {
      const [refs, v] = await Promise.all([this.svc.referencias(), this.viagemSvc.obterParametros()]);
      this.comercial.set(refs.comercial);
      this.cargos.set(refs.cargos);
      this.matrizes.set(refs.matrizes);
      this.placas.set(refs.placas);
      this.civil.set(refs.civil);
      this.viagem.set(v);
    } catch {
      this.erro.set('Erro ao carregar parâmetros de Serviços.');
    }
  }

  carregarRegionais(): void {
    void this.carregarRegionaisPromise();
  }

  private carregarRegionaisPromise(): Promise<void> {
    return new Promise(resolve => {
      this.api.regionais().subscribe({
        next: r => {
          this.regionais.set(r);
          this.alteradosRegionais.set(new Set());
          resolve();
        },
        error: () => {
          this.erro.set('Erro ao carregar tabela regional de viagem.');
          resolve();
        },
      });
    });
  }

  async salvarComercial(): Promise<void> {
    const c = this.comercial();
    if (!c) return;
    this.msg.set(null);
    this.erro.set(null);
    try {
      const ok = await this.svc.atualizarComercial(c);
      this.comercial.set(ok);
      this.msg.set('Parâmetros comerciais atualizados.');
      this.snack.open('Parâmetros comerciais atualizados.', 'OK', { duration: 2500 });
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async salvarCargo(cargo: CargoMdoDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarCargo(cargo.id, cargo);
      this.cargos.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Cargo "${atualizado.nome}" atualizado.`);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async salvarMatriz(m: MatrizSetorPorteDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarMatriz(m.id, m);
      this.matrizes.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Faixa "${atualizado.faixaDescricao}" atualizada.`);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  toggleNovoInsumo(): void {
    const abrir = !this.adicionandoPlaca();
    if (abrir) {
      this.novaPlaca = this.criarNovaPlacaPadrao();
    }
    this.adicionandoPlaca.set(abrir);
  }

  async criarPlacaBase(): Promise<void> {
    if (!this.novaPlaca.nome.trim()) return;
    this.msg.set(null);
    this.erro.set(null);
    this.ocupadoPlacas.set(true);
    try {
      const criado = await this.svc.criarPlaca({
        ...this.novaPlaca,
        codigo: '',
        nome: this.novaPlaca.nome.trim(),
        fornecedor: 'Afixcode',
        unidade: this.novaPlaca.unidade.trim() || 'un',
        qtdMinima: 500,
        precoMinimo: Number(this.novaPlaca.precoMinimo) || 0,
        precoSugerido: Number(this.novaPlaca.precoSugerido) || 0,
        ativo: true,
      });
      this.placas.update(list => [...list, criado]);
      this.adicionandoPlaca.set(false);
      this.novaPlaca = this.criarNovaPlacaPadrao();
      this.msg.set(`Insumo base "${criado.nome}" adicionado ao Montador.`);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.ocupadoPlacas.set(false);
    }
  }

  async salvarPlaca(p: ItemCatalogoPlacaDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    this.ocupadoPlacas.set(true);
    try {
      const atualizado = await this.svc.atualizarPlaca(p.id, {
        ...p,
        nome: p.nome.trim(),
        unidade: p.unidade.trim() || 'un',
        precoMinimo: Number(p.precoMinimo) || 0,
        precoSugerido: Number(p.precoSugerido) || 0,
      });
      this.placas.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Insumo "${atualizado.nome}" atualizado.`);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.ocupadoPlacas.set(false);
    }
  }

  async excluirPlaca(p: ItemCatalogoPlacaDto): Promise<void> {
    if (!confirm(`Excluir o insumo base "${p.nome}"?`)) return;
    this.msg.set(null);
    this.erro.set(null);
    this.ocupadoPlacas.set(true);
    try {
      await this.svc.excluirPlaca(p.id);
      this.placas.update(list => list.filter(x => x.id !== p.id));
      this.msg.set(`Insumo "${p.nome}" excluído.`);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.ocupadoPlacas.set(false);
    }
  }

  async restaurarPadroesPlacas(): Promise<void> {
    if (!confirm('Restaurar os 6 insumos base oficiais (padrão AfixPrice D30) com custos e preços sugeridos de fábrica?')) return;
    this.msg.set(null);
    this.erro.set(null);
    this.ocupadoPlacas.set(true);
    try {
      const lista = await this.svc.restaurarPadroesPlacas();
      this.placas.set(lista.filter(p => p.ativo));
      this.msg.set('Padrões oficiais do Montador restaurados.');
      this.snack.open('Padrões oficiais restaurados.', 'OK', { duration: 3000 });
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.ocupadoPlacas.set(false);
    }
  }

  calcularMargem(custoRaw: number, vendaRaw: number): { texto: string; classe: string } {
    const custo = Number(custoRaw) || 0;
    const venda = Number(vendaRaw) || 0;
    const diff = venda - custo;
    const margemPct = venda > 0 ? (diff / venda) * 100 : 0;
    const markup = custo > 0 ? venda / custo : 0;
    const sinal = diff >= 0 ? '+' : '-';
    const diffFmt = Math.abs(diff).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const pctFmt = margemPct.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
    const mkFmt = markup.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const texto = `${sinal}R$ ${diffFmt} (${pctFmt}%) · ${mkFmt}x`;
    const classe = diff > 0.001 ? 'pill-ok' : diff < -0.001 ? 'pill-erro' : 'pill-aviso';
    return { texto, classe };
  }

  async salvarCivil(cv: ItemCatalogoCivilDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarCivil(cv.id, cv);
      this.civil.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Imóvel "${atualizado.nome}" atualizado.`);
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  async salvarViagem(): Promise<void> {
    const v = this.viagem();
    if (!v) return;
    this.msg.set(null);
    this.erro.set(null);
    try {
      const ok = await this.viagemSvc.atualizarParametros(v);
      this.viagem.set(ok);
      this.msg.set('Regras de viagem atualizadas.');
      this.snack.open('Regras de viagem atualizadas.', 'OK', { duration: 2500 });
    } catch (e: unknown) {
      this.erro.set(mensagemErro(e));
    }
  }

  editarRegional(r: ParametroRegional, campo: keyof ParametroRegional, valor: unknown): void {
    this.regionais.update(rs => rs.map(x => (x.id === r.id ? { ...x, [campo]: valor } : x)));
    this.alteradosRegionais.update(s => new Set(s).add(r.id));
  }

  salvarRegionais(): void {
    const ids = this.alteradosRegionais();
    const pendentes = this.regionais().filter(r => ids.has(r.id));
    if (!pendentes.length) return;
    this.msg.set(null);
    this.erro.set(null);
    this.salvandoRegionais.set(true);
    let restantes = pendentes.length;
    let falhou = false;
    pendentes.forEach(r =>
      this.api.salvarRegional(r).subscribe({
        next: () => {
          if (--restantes === 0) {
            this.salvandoRegionais.set(false);
            if (!falhou) {
              this.alteradosRegionais.set(new Set());
              this.msg.set('Tabela regional salva.');
              this.snack.open('Tabela regional salva.', 'OK', { duration: 3000 });
            }
          }
        },
        error: e => {
          falhou = true;
          this.erro.set(mensagemErro(e));
          if (--restantes === 0) {
            this.salvandoRegionais.set(false);
          }
        },
      }),
    );
  }

  pct(v: number): number {
    return Math.round((Number(v) || 0) * 1000) / 10;
  }

  private criarNovaPlacaPadrao(): ItemCatalogoPlacaDto {
    return {
      id: 0,
      codigo: '',
      nome: '',
      fornecedor: 'Afixcode',
      unidade: 'un',
      qtdMinima: 500,
      precoMinimo: 0.5,
      precoSugerido: 0.75,
      ativo: true,
    };
  }
}
