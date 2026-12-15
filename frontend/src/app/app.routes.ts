import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/auth.guard';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login/login').then(m => m.LoginPage),
    title: 'AfixVendas · Entrar',
  },
  {
    path: '',
    canActivate: [authGuard, roleGuard(['Admin', 'Comercial'])],
    loadComponent: () => import('./pages/inicio/inicio').then(m => m.Inicio),
    title: 'AfixVendas · Ativo Imobilizado',
  },
  {
    path: 'calculo/:modo',
    canActivate: [authGuard, roleGuard(['Admin', 'Comercial'])],
    loadComponent: () => import('./pages/calculo/calculo').then(m => m.Calculo),
    title: 'AfixVendas · Nova estimativa',
  },
  {
    path: 'estimativa/:id',
    canActivate: [authGuard, roleGuard(['Admin', 'Comercial'])],
    loadComponent: () => import('./pages/historico/estimativa-detalhe').then(m => m.EstimativaDetalhe),
    title: 'AfixVendas · Estimativa',
  },
  {
    path: 'inventario',
    canActivate: [authGuard, roleGuard(['Admin', 'Comercial'])],
    loadComponent: () => import('./pages/inventario/inventario').then(m => m.Inventario),
    title: 'AfixVendas · Estoque',
  },
  {
    path: 'historico',
    canActivate: [authGuard, roleGuard(['Admin', 'Comercial'])],
    loadComponent: () => import('./pages/historico/historico').then(m => m.Historico),
    title: 'AfixVendas · Orçamentos',
  },
  {
    path: 'compras',
    canActivate: [authGuard, roleGuard(['Admin', 'Compras'])],
    loadComponent: () => import('./pages/compras/compras').then(m => m.ComprasPage),
    title: 'AfixVendas · Compras',
  },
  {
    path: 'ia',
    canActivate: [authGuard, roleGuard(['Admin'])],
    loadComponent: () => import('./pages/ia/ia').then(m => m.Ia),
    title: 'AfixVendas · IA',
  },
  {
    path: 'parametros',
    canActivate: [authGuard, roleGuard(['Admin'])],
    loadComponent: () => import('./pages/parametros/parametros').then(m => m.Parametros),
    title: 'AfixVendas · Parâmetros',
  },
  {
    path: 'usuarios',
    canActivate: [authGuard, roleGuard(['Admin'])],
    loadComponent: () => import('./pages/usuarios/usuarios').then(m => m.UsuariosPage),
    title: 'AfixVendas · Usuários',
  },
  { path: '**', redirectTo: '' },
];
