import { AfterViewInit, Component, ElementRef, OnChanges, OnDestroy, SimpleChanges, ViewChild, input } from '@angular/core';
import * as L from 'leaflet';
import { MapaViagemDto } from '../core/viagem-v2.models';

@Component({
  selector: 'app-mapa-viagem',
  template: `
    <div #container class="mapa-box"></div>
    <div class="mapa-legenda">
      <span><i class="dot base"></i> Base SP</span>
      <span><i class="dot raio"></i> Raio 120 km</span>
      <span><i class="dot sede"></i> Polo Sede</span>
      <span><i class="dot sat"></i> Satélite</span>
      <span><i class="dot indep"></i> Independente</span>
    </div>
  `,
  styles: [`
    .mapa-box {
      width: 100%;
      height: 360px;
      border-radius: 14px;
      overflow: hidden;
      border: 1px solid var(--gray-200, #d6dce5);
      background: var(--surface-sunken, #e9edf2);
    }
    .mapa-legenda {
      display: flex;
      flex-wrap: wrap;
      gap: 14px;
      align-items: center;
      margin-top: 8px;
      font-size: 0.78rem;
      color: var(--text-secondary, #4c5770);
      span { display: inline-flex; align-items: center; gap: 6px; }
    }
    .dot {
      display: inline-block;
      width: 10px;
      height: 10px;
      border-radius: 50%;
      &.base { background: #17d3ff; border: 2px solid #002449; }
      &.raio { background: rgba(23, 211, 255, 0.2); border: 1.5px dashed #002449; }
      &.sede { background: #0b3a66; }
      &.sat { background: #0eaed4; }
      &.indep { background: #16a34a; }
    }
  `],
})
export class MapaViagemComponent implements AfterViewInit, OnChanges, OnDestroy {
  readonly mapa = input<MapaViagemDto | null>(null);
  @ViewChild('container', { static: true }) container!: ElementRef<HTMLDivElement>;

  private mapInstance: L.Map | null = null;
  private layerGroup: L.LayerGroup | null = null;
  private resizeObserver: ResizeObserver | null = null;

  ngAfterViewInit(): void {
    this.mapInstance = L.map(this.container.nativeElement, {
      center: [-23.55, -46.63],
      zoom: 6,
    });

    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      attribution: '&copy; OpenStreetMap',
      maxZoom: 18,
    }).addTo(this.mapInstance);

    this.layerGroup = L.layerGroup().addTo(this.mapInstance);
    this.resizeObserver = new ResizeObserver(() => {
      this.mapInstance?.invalidateSize();
    });
    this.resizeObserver.observe(this.container.nativeElement);
    this.desenhar();
  }

  ngOnChanges(_changes: SimpleChanges): void {
    this.desenhar();
  }

  ngOnDestroy(): void {
    this.resizeObserver?.disconnect();
    this.resizeObserver = null;
    this.mapInstance?.remove();
    this.mapInstance = null;
  }

  private esc(s: string): string {
    return (s || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  private rotuloModal(modal: string): string {
    const mapa: Record<string, string> = {
      BateVolta: 'Bate-volta',
      CarroBase: 'Carro da base',
      AviaoComCarro: 'Avião + Carro',
      AviaoSemCarro: 'Avião s/ Carro',
      Onibus: 'Ônibus',
    };
    return mapa[modal] ?? modal;
  }

  private desenhar(): void {
    if (!this.mapInstance || !this.layerGroup) return;
    this.layerGroup.clearLayers();

    const dados = this.mapa();
    if (!dados) return;

    const bounds: L.LatLngExpression[] = [];

    // Base SP + círculo do raio de bate-volta (120 km)
    const basePt: L.LatLngExpression = [dados.baseLat, dados.baseLon];
    bounds.push(basePt);

    L.circle(basePt, {
      radius: dados.raioBateVoltaKm * 1000,
      color: '#002449',
      weight: 1.5,
      dashArray: '6 6',
      fillColor: '#17d3ff',
      fillOpacity: 0.08,
    }).addTo(this.layerGroup);

    L.circleMarker(basePt, {
      radius: 8,
      color: '#002449',
      fillColor: '#17d3ff',
      fillOpacity: 1,
      weight: 2,
    })
      .bindPopup(`<strong>Base ${this.esc(dados.baseNome)}</strong><br/>Raio bate-volta: ${dados.raioBateVoltaKm} km`)
      .addTo(this.layerGroup);

    // Conexões Sede -> Satélites
    for (const c of dados.conexoesPolo) {
      L.polyline(
        [[c.sedeLat, c.sedeLon], [c.satLat, c.satLon]],
        { color: '#0b87a8', weight: 2.5, dashArray: '4 4' },
      )
        .bindPopup(`Polo: ${c.km} km da sede`)
        .addTo(this.layerGroup);
    }

    // Pontos das unidades
    for (const p of dados.pontos) {
      const pt: L.LatLngExpression = [p.lat, p.lon];
      bounds.push(pt);
      const cor = p.papelPolo === 'Sede' ? '#0b3a66' : p.papelPolo === 'Satelite' ? '#0eaed4' : '#16a34a';
      const raio = p.papelPolo === 'Sede' ? 9 : 7;
      const totalStr = p.total.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

      L.circleMarker(pt, {
        radius: raio,
        color: '#ffffff',
        fillColor: cor,
        fillOpacity: 0.95,
        weight: 2,
      })
        .bindPopup(
          `<strong>${this.esc(p.nome)}</strong> (${this.esc(p.cidade)}/${this.esc(p.uf)})<br/>` +
          `Modal: ${this.esc(this.rotuloModal(p.modal))} · Aeroporto: ${this.esc(p.aeroportoIata)}<br/>` +
          `Papel: ${this.esc(p.papelPolo)} · Total: ${this.esc(totalStr)}`,
        )
        .addTo(this.layerGroup);
    }

    if (bounds.length > 0) {
      this.mapInstance.fitBounds(L.latLngBounds(bounds), { padding: [36, 36], maxZoom: 10 });
    }
    setTimeout(() => this.mapInstance?.invalidateSize(), 120);
  }
}
