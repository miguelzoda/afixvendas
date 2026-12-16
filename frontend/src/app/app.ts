import { Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map, startWith } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { AuthService } from './core/auth.service';

const SIDEBAR_STORAGE_KEY = 'afixvendas_sidebar_recolhida';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatButtonModule, MatIconModule, MatTooltipModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly recolhida = signal(this.lerSidebarRecolhida());

  private readonly urlAtual = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map(e => e.urlAfterRedirects),
      startWith(this.router.url),
    ),
    { initialValue: this.router.url },
  );

  readonly ehRotaOrcamento = computed(() => {
    const url = this.urlAtual();
    const caminho = url.split('?')[0];
    return caminho === '/' || caminho === '' || caminho.startsWith('/servicos/');
  });

  readonly iniciais = computed(() => {
    const nome = this.auth.usuario()?.nome ?? '';
    const partes = nome.trim().split(/\s+/).filter(Boolean);
    if (partes.length === 0) return 'AF';
    if (partes.length === 1) return partes[0].slice(0, 2).toUpperCase();
    return (partes[0][0] + partes[partes.length - 1][0]).toUpperCase();
  });

  constructor() {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
  }

  alternarSidebar(): void {
    this.recolhida.update(v => {
      const proximo = !v;
      try {
        localStorage.setItem(SIDEBAR_STORAGE_KEY, proximo ? '1' : '0');
      } catch {
        // Ignora indisponibilidade de storage
      }
      return proximo;
    });
  }

  private lerSidebarRecolhida(): boolean {
    try {
      return localStorage.getItem(SIDEBAR_STORAGE_KEY) === '1';
    } catch {
      return false;
    }
  }
}
