import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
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
    MatButtonModule,
    MatIconModule,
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
      <mat-button-toggle value="placas">Placas &amp; Civil</mat-button-toggle>
      <mat-button-toggle value="viagem">Viagem V2</mat-button-toggle>
    </mat-button-toggle-group>

    @if (secao() === 'comercial') {
      @if (comercial(); as c) {
        <mat-card class="card-pad">
          <div class="topo-sec">
            <h2>Impostos, ADM &amp; Pisos</h2>
            <button mat-flat-button color="primary" type="button" class="btn-primario" (click)="salvarComercial()">
              <mat-icon>save</mat-icon> Salvar Comercial
            </button>
          </div>
          <div class="linha">
            <mat-form-field class="w-sm"><mat-label>ADM/COM</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.admComPercentual" /></mat-form-field>
            <mat-form-field class="w-sm"><mat-label>Imp. PATRIMÔNIO</mat-label><input matInput type="number" step="0.0001" [(ngModel)]="c.impostoPatrimonio" /></mat-form-field>
            <mat-form-field class="w-sm"><mat-label>Imp. SOL. ADM.</mat-label><input matInput type="number" step="0.0001" [(ngModel)]="c.impostoSolAdm" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Teto V1</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.tetoDenominadorV1" /></mat-form-field>
          </div>
          <div class="linha">
            <mat-form-field class="w-xs"><mat-label>Piso INV</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoInv" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Piso CTB</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoCtb" /></mat-form-field>
            <mat-form-field class="w-sm"><mat-label>Piso INV+CTB</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoInvCtb" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Piso AVAL</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.pisoAval" /></mat-form-field>
          </div>
          <h3>Presets de Margem &amp; Fator de Porte</h3>
          <div class="linha">
            <mat-form-field class="w-xs"><mat-label>Emergencial</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemDesespero" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Mínimo</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemMinimo" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Padrão</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemPadrao" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Desejável</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemDesejavel" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Alta</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemAlta" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Excelente</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemExcelente" /></mat-form-field>
            <mat-form-field class="w-xs"><mat-label>Top</mat-label><input matInput type="number" step="0.01" [(ngModel)]="c.margemTop" /></mat-form-field>
          </div>
          <div class="linha">
            <mat-form-field class="w-sm"><mat-label>Porte &le; 1.000</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.fatorPorteAte1000" /></mat-form-field>
            <mat-form-field class="w-sm"><mat-label>Porte &le; 3.000</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.fatorPorteAte3000" /></mat-form-field>
            <mat-form-field class="w-sm"><mat-label>Porte &gt; 3.000</mat-label><input matInput type="number" step="0.05" [(ngModel)]="c.fatorPorteAcima3000" /></mat-form-field>
            <mat-form-field class="w-sm"><mat-label>Aux./Sup.</mat-label><input matInput type="number" step="1" [(ngModel)]="c.auxiliaresPorSupervisor" /></mat-form-field>
          </div>
        </mat-card>
      }
    }

    @if (secao() === 'cargos') {
      <mat-card class="card-pad">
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
                  <td>{{ cargo.nome }}</td>
                  <td>{{ cargo.grupo }}</td>
                  <td class="num"><input class="inp num" type="number" step="10" [(ngModel)]="cargo.salarioMensal" /></td>
                  <td class="num"><input class="inp num" type="number" step="0.01" [(ngModel)]="cargo.percentualEncargos" /></td>
                  <td class="num">R$ {{ cargo.custoHora | number:'1.2-2' }}</td>
                  <td>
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
      <mat-card class="card-pad">
        <div class="linha">
          <mat-form-field appearance="outline" class="w-lg">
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
                  <td><button mat-stroked-button type="button" (click)="salvarMatriz(m)">Salvar</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>
    }

    @if (secao() === 'placas') {
      <mat-card class="card-pad">
        <h2>Catálogo de Placas / Etiquetas</h2>
        <div class="tabela-rolagem">
          <table class="dados">
            <thead>
              <tr>
                <th>Item</th>
                <th>Fornecedor</th>
                <th class="num">Mínimo R$</th>
                <th class="num">Sugerido R$</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (p of placas(); track p.id) {
                <tr>
                  <td>{{ p.nome }}</td>
                  <td>{{ p.fornecedor }}</td>
                  <td class="num"><input class="inp num" type="number" step="0.01" [(ngModel)]="p.precoMinimo" /></td>
                  <td class="num"><input class="inp num" type="number" step="0.01" [(ngModel)]="p.precoSugerido" /></td>
                  <td><button mat-stroked-button type="button" (click)="salvarPlaca(p)">Salvar</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>

      <mat-card class="card-pad">
        <h2>Tabela Civil (Imóveis)</h2>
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
                  <td><button mat-stroked-button type="button" (click)="salvarCivil(cv)">Salvar</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </mat-card>
    }

    @if (secao() === 'viagem') {
      @if (viagem(); as v) {
        <mat-card class="card-pad">
          <div class="topo-sec">
            <h2>Regras Oficiais de Viagem (AfixVendas)</h2>
            <button mat-flat-button color="primary" type="button" class="btn-primario" (click)="salvarViagem()">
              <mat-icon>save</mat-icon> Salvar Viagem
            </button>
          </div>
          <div class="linha">
            <mat-form-field appearance="outline" class="w-md"><mat-label>Base Cidade</mat-label><input matInput [(ngModel)]="v.baseCidade" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-xs"><mat-label>Base UF</mat-label><input matInput [(ngModel)]="v.baseUf" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-xs"><mat-label>Pax / Carro</mat-label><input matInput type="number" [(ngModel)]="v.passageirosPorCarro" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-sm"><mat-label>Raio Bate-Volta (km)</mat-label><input matInput type="number" [(ngModel)]="v.raioBateVoltaKm" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-sm"><mat-label>Raio Carro Base (km)</mat-label><input matInput type="number" [(ngModel)]="v.raioCarroBaseKm" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-sm"><mat-label>Raio Polos (km)</mat-label><input matInput type="number" [(ngModel)]="v.raioPoloKm" /></mat-form-field>
          </div>
          <div class="linha">
            <mat-form-field appearance="outline" class="w-sm"><mat-label>Alim. Bate-Volta (R$)</mat-label><input matInput type="number" [(ngModel)]="v.alimentacaoBateVolta" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-sm"><mat-label>Alim. Pernoite (R$)</mat-label><input matInput type="number" [(ngModel)]="v.alimentacaoPernoite" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-md"><mat-label>Taxa Única Km (Comb+Pedágio)</mat-label><input matInput type="number" step="0.05" [(ngModel)]="v.custoKmTaxaUnica" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-md"><mat-label>Locomoção s/ Carro (R$/d)</mat-label><input matInput type="number" [(ngModel)]="v.locomocaoDiariaSemCarro" /></mat-form-field>
            <mat-form-field appearance="outline" class="w-sm"><mat-label>% Outros (fração)</mat-label><input matInput type="number" step="0.01" [(ngModel)]="v.percentualOutros" /></mat-form-field>
          </div>
        </mat-card>
      }
    }
  `,
  styles: [`
    .subnav { margin: 8px 0 14px; flex-wrap: wrap; }
    .card-pad { padding: 20px; margin-top: 10px; }
    .topo-sec { display: flex; justify-content: space-between; align-items: center; gap: 12px; margin-bottom: 14px; flex-wrap: wrap; }
    .inp { width: 92px; padding: 6px 8px; border-radius: 8px; border: 1px solid var(--gray-300, #b7c0ce); background: #fff; }
  `],
})
export class ParametrosServicosTab implements OnInit {
  private readonly svc = inject(ServicosService);
  private readonly viagemSvc = inject(ViagemV2Service);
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
  readonly msg = signal<string | null>(null);
  readonly erro = signal<string | null>(null);

  readonly matrizesFiltradas = computed(() =>
    this.matrizes().filter(m => m.setorId === this.setorFiltro()),
  );

  async ngOnInit(): Promise<void> {
    await this.carregar();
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

  async salvarComercial(): Promise<void> {
    const c = this.comercial();
    if (!c) return;
    this.msg.set(null);
    this.erro.set(null);
    try {
      const ok = await this.svc.atualizarComercial(c);
      this.comercial.set(ok);
      this.msg.set('Parâmetros comerciais atualizados.');
    } catch {
      this.erro.set('Falha ao salvar parâmetros comerciais.');
    }
  }

  async salvarCargo(cargo: CargoMdoDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarCargo(cargo.id, cargo);
      this.cargos.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Cargo "${atualizado.nome}" atualizado.`);
    } catch {
      this.erro.set('Falha ao atualizar cargo.');
    }
  }

  async salvarMatriz(m: MatrizSetorPorteDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarMatriz(m.id, m);
      this.matrizes.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Faixa "${atualizado.faixaDescricao}" atualizada.`);
    } catch {
      this.erro.set('Falha ao atualizar matriz.');
    }
  }

  async salvarPlaca(p: ItemCatalogoPlacaDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarPlaca(p.id, p);
      this.placas.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Placa "${atualizado.nome}" atualizada.`);
    } catch {
      this.erro.set('Falha ao atualizar placa.');
    }
  }

  async salvarCivil(cv: ItemCatalogoCivilDto): Promise<void> {
    this.msg.set(null);
    this.erro.set(null);
    try {
      const atualizado = await this.svc.atualizarCivil(cv.id, cv);
      this.civil.update(list => list.map(x => (x.id === atualizado.id ? atualizado : x)));
      this.msg.set(`Imóvel "${atualizado.nome}" atualizado.`);
    } catch {
      this.erro.set('Falha ao atualizar tabela civil.');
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
    } catch {
      this.erro.set('Falha ao salvar regras de viagem.');
    }
  }
}
