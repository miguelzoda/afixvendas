import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService, PerfilUsuario } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  if (auth.estaAutenticado()) return true;
  return inject(Router).createUrlTree(['/login']);
};

export function roleGuard(perfis: PerfilUsuario[]): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    if (!auth.estaAutenticado()) return router.createUrlTree(['/login']);
    const atual = auth.usuario()?.perfil;
    if (atual && perfis.includes(atual)) return true;
    return router.createUrlTree([auth.rotaInicial()]);
  };
}
