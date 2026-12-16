import { AfterViewInit, Component, ElementRef, OnChanges, OnDestroy, SimpleChanges, ViewChild, input } from '@angular/core';
import * as L from 'leaflet';
import { PinoMapaLogisticaDto } from '../core/logistica.models';

@Component({
  selector: 'app-mapa-logistica',
  template: `
    <div #container class="mapa-box"></div>
    <div class="mapa-legenda">
      <span><i class="dot base"></i> Base SP (Sede)</span>
      <span><i class="dot campo"></i> Em Campo (Hoje)</span>
      <span><i class="dot planejado"></i> Planejado (Futuro)</span>
    </div>
  `,
  styles: [`
    .mapa-box {
      width: 100%;
      height: 360px;
      border-radius: 14px;
      overflow: hidden;
      border: 1px solid rgba(15, 23, 42, 0.08);
      background: var(--surface-sunken, #e9edf2);
    }
    .mapa-legenda {
      display: flex;
      flex-wrap: wrap;
      gap: 10px 18px;
      align-items: center;
      margin-top: 10px;
      font-size: 0.78rem;
      color: var(--text-secondary, #4c5770);
      span { display: inline-flex; align-items: center; gap: 6px; white-space: nowrap; }
    }
    .dot {
      display: inline-block;
      width: 10px;
      height: 10px;
      border-radius: 50%;
      flex-shrink: 0;
      &.base { background: #17d3ff; border: 2px solid #002449; }
      &.campo { background: #16a34a; }
      &.planejado { background: #002449; }
    }
  `],
})
export class MapaLogisticaComponent implements AfterViewInit, OnChanges, OnDestroy {
  readonly pinos = input<PinoMapaLogisticaDto[]>([]);
  @ViewChild('container', { static: true }) container!: ElementRef<HTMLDivElement>;

  private mapInstance: L.Map | null = null;
  private layerGroup: L.LayerGroup | null = null;
  private resizeObserver: ResizeObserver | null = null;
  private invalidateTimer: ReturnType<typeof setTimeout> | null = null;
  private destroyed = false;

  ngAfterViewInit(): void {
    this.mapInstance = L.map(this.container.nativeElement, {
      center: [-23.55, -46.63],
      zoom: 5,
      zoomAnimation: false,
      fadeAnimation: false,
      markerZoomAnimation: false,
    });

    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      attribution: '&copy; OpenStreetMap',
      maxZoom: 18,
    }).addTo(this.mapInstance);

    this.layerGroup = L.layerGroup().addTo(this.mapInstance);
    this.resizeObserver = new ResizeObserver(() => {
      if (!this.destroyed && this.mapInstance) {
        this.mapInstance.invalidateSize({ animate: false });
      }
    });
    this.resizeObserver.observe(this.container.nativeElement);
    this.renderizar();
  }

  ngOnChanges(_changes: SimpleChanges): void {
    this.renderizar();
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    if (this.invalidateTimer) {
      clearTimeout(this.invalidateTimer);
      this.invalidateTimer = null;
    }
    this.resizeObserver?.disconnect();
    this.resizeObserver = null;
    this.mapInstance?.remove();
    this.mapInstance = null;
  }

  private renderizar(): void {
    if (!this.mapInstance || !this.layerGroup) return;
    this.layerGroup.clearLayers();

    const bounds: L.LatLngExpression[] = [[-23.6455, -46.6436]];

    // Base SP
    L.circleMarker([-23.6455, -46.6436], {
      radius: 7,
      color: '#002449',
      weight: 2,
      fillColor: '#17d3ff',
      fillOpacity: 1,
    })
      .bindPopup('<strong>Base Operacional SP</strong><br/>Sede AFIXCODE')
      .addTo(this.layerGroup);

    for (const p of this.pinos()) {
      const emCampo = p.status === 'EmCampo';
      const cor = emCampo ? '#16a34a' : '#002449';
      bounds.push([p.lat, p.lon]);

      const equipeTxt = p.tecnicos.length > 0 ? p.tecnicos.join(', ') : 'Sem técnico definido';
      const ini = p.dataInicio.slice(0, 10).split('-').reverse().join('/');
      const fim = p.dataFim.slice(0, 10).split('-').reverse().join('/');

      L.circleMarker([p.lat, p.lon], {
        radius: emCampo ? 9 : 7,
        color: '#ffffff',
        weight: 2,
        fillColor: cor,
        fillOpacity: 0.95,
      })
        .bindPopup(
          `<strong>${this.esc(p.tituloProjeto)}</strong><br/>` +
            `${this.esc(p.clienteNome)} · ${this.esc(p.cidadeUf)}<br/>` +
            `<b>Atividade:</b> ${this.esc(p.atividade)}<br/>` +
            `<b>Período:</b> ${this.esc(ini)} a ${this.esc(fim)}<br/>` +
            `<b>Equipe:</b> ${this.esc(equipeTxt)}`,
        )
        .addTo(this.layerGroup);
    }

    if (bounds.length > 1) {
      this.mapInstance.fitBounds(L.latLngBounds(bounds), { padding: [32, 32], maxZoom: 10, animate: false });
    } else {
      this.mapInstance.setView([-23.55, -46.63], 5, { animate: false });
    }

    if (this.invalidateTimer) clearTimeout(this.invalidateTimer);
    this.invalidateTimer = setTimeout(() => {
      if (!this.destroyed && this.mapInstance) {
        this.mapInstance.invalidateSize({ animate: false });
      }
    }, 120);
  }

  private esc(s: string): string {
    return (s || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }
}
