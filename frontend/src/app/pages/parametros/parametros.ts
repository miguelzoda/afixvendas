import { Component } from '@angular/core';
import { MatTabsModule } from '@angular/material/tabs';
import { ParametrosServicosTab } from './parametros-servicos';
import { ParametrosIntegracoesTab } from './parametros-integracoes';

@Component({
  selector: 'app-parametros',
  imports: [
    MatTabsModule,
    ParametrosServicosTab,
    ParametrosIntegracoesTab,
  ],
  templateUrl: './parametros.html',
})
export class Parametros {}
