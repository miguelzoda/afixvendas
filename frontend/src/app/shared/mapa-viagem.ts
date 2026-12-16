import { AfterViewInit, Component, ElementRef, OnChanges, OnDestroy, SimpleChanges, ViewChild, input } from '@angular/core';
import * as L from 'leaflet';
import { MapaViagemDto, RotaMapaDto } from '../core/viagem-v2.models';

@Component({
  selector: 'app-mapa-viagem',
  template: `
    <div #container class="mapa-box"></div>
    <div class="mapa-legenda">
      <span><i class="dot base"></i> Base SP</span>
      <span><i class="dot raio"></i> Raio 120 km</span>
      <span><i class="line rodoviaria"></i> Rota rodoviária (OSRM)</span>
      <span><i class="line aerea"></i> Trajeto aéreo</span>
      <span><i class="line estimada"></i> Linha estimada</span>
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
      border: 1px solid var(--border-subtle, #d6dce5);
      background: var(--surface-sunken, #e9edf2);
    }
    .mapa-legenda {
      display: flex;
      flex-wrap: wrap;
      gap: 10px 16px;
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
      &.raio { background: rgba(23, 211, 255, 0.2); border: 1.5px dashed #002449; }
      &.sede { background: #0b3a66; }
      &.sat { background: #0eaed4; }
      &.indep { background: #16a34a; }
    }
    .line {
      display: inline-block;
      width: 20px;
      height: 0;
      flex-shrink: 0;
      &.rodoviaria { border-top: 3px solid #16a34a; }
      &.aerea { border-top: 3px dashed #0eaed4; }
      &.estimada { border-top: 2px dashed #64748b; }
    }
  `],
})
export class MapaViagemComponent implements AfterViewInit, OnChanges, OnDestroy {
  readonly mapa = input<MapaViagemDto | null>(null);
  @ViewChild('container', { static: true }) container!: ElementRef<HTMLDivElement>;

  private mapInstance: L.Map | null = null;
  private layerGroup: L.LayerGroup | null = null;
  private resizeObserver: ResizeObserver | null = null;
  private invalidateTimer: ReturnType<typeof setTimeout> | null = null;
  private destroyed = false;

  ngAfterViewInit(): void {
    this.mapInstance = L.map(this.container.nativeElement, {
      center: [-23.55, -46.63],
      zoom: 6,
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
    this.desenhar();
  }

  ngOnChanges(_changes: SimpleChanges): void {
    this.desenhar();
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    if (this.invalidateTimer) {
      clearTimeout(this.invalidateTimer);
      this.invalidateTimer = null;
    }
    this.resizeObserver?.disconnect();
    this.resizeObserver = null;
    this.layerGroup = null;
    if (this.mapInstance) {
      this.mapInstance.stop();
      this.mapInstance.remove();
      this.mapInstance = null;
    }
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
      BateVoltaCarro: 'Bate-volta',
      CarroBase: 'Carro da base',
      AviaoComCarro: 'Avião + Carro',
      AviaoCarro: 'Avião + Carro',
      AviaoSemCarro: 'Avião s/ Carro',
      Onibus: 'Ônibus',
      PoloTransfer: 'Traslado Polo',
      TransferAeroporto: 'Transfer Aeroporto',
    };
    return mapa[modal] ?? modal;
  }

  private corRotaTerrestre(modal: string): string {
    const cores: Record<string, string> = {
      BateVoltaCarro: '#16a34a',
      BateVolta: '#16a34a',
      CarroBase: '#0b3a66',
      Onibus: '#d97706',
      PoloTransfer: '#0b87a8',
      TransferAeroporto: '#475569',
    };
    return cores[modal] ?? '#0b3a66';
  }

  private distanciaHaversineKm(lat1: number, lon1: number, lat2: number, lon2: number): number {
    const toRad = (deg: number) => (deg * Math.PI) / 180;
    const dLat = toRad(lat2 - lat1);
    const dLon = toRad(lon2 - lon1);
    const a =
      Math.sin(dLat / 2) ** 2 +
      Math.cos(toRad(lat1)) * Math.cos(toRad(lat2)) * Math.sin(dLon / 2) ** 2;
    return Math.round(6371 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a)));
  }

  private gerarArcoAereo(lat1: number, lon1: number, lat2: number, lon2: number, passos = 28): number[][] {
    const dLat = lat2 - lat1;
    const dLon = lon2 - lon1;
    const distDeg = Math.sqrt(dLat * dLat + dLon * dLon);
    if (distDeg < 1e-6) {
      return [[lat1, lon1], [lat2, lon2]];
    }
    let perpLat = -dLon / distDeg;
    let perpLon = dLat / distDeg;
    if (perpLat < 0 || (Math.abs(perpLat) < 0.1 && perpLon < 0)) {
      perpLat = -perpLat;
      perpLon = -perpLon;
    }
    const offset = Math.min(3.0, Math.max(0.35, distDeg * 0.14));
    const midLat = (lat1 + lat2) / 2 + perpLat * offset;
    const midLon = (lon1 + lon2) / 2 + perpLon * offset;

    const pts: number[][] = [];
    for (let i = 0; i < passos; i++) {
      if (i === 0) {
        pts.push([lat1, lon1]);
        continue;
      }
      if (i === passos - 1) {
        pts.push([lat2, lon2]);
        continue;
      }
      const t = i / (passos - 1);
      const u = 1 - t;
      pts.push([
        u * u * lat1 + 2 * u * t * midLat + t * t * lat2,
        u * u * lon1 + 2 * u * t * midLon + t * t * lon2,
      ]);
    }
    return pts;
  }

  private sintetizarRotasLegado(dados: MapaViagemDto): RotaMapaDto[] {
    const rotas: RotaMapaDto[] = [];
    for (const p of dados.pontos) {
      if (p.papelPolo === 'Satelite') continue;
      const isAereo = p.modal === 'AviaoCarro' || p.modal === 'AviaoComCarro' || p.modal === 'AviaoSemCarro';
      if (isAereo) {
        const hasAeroDistinto =
          p.aeroportoLat != null &&
          p.aeroportoLon != null &&
          (Math.abs(p.aeroportoLat - p.lat) > 0.02 || Math.abs(p.aeroportoLon - p.lon) > 0.02);
        const destLat = hasAeroDistinto ? p.aeroportoLat! : p.lat;
        const destLon = hasAeroDistinto ? p.aeroportoLon! : p.lon;
        const destNome = hasAeroDistinto && p.aeroportoIata ? p.aeroportoIata : p.nome;
        rotas.push({
          origemNome: dados.baseNome,
          destinoNome: destNome,
          modal: p.modal,
          tipoTrajeto: 'Aereo',
          rotaComprovada: true,
          distanciaKm: this.distanciaHaversineKm(dados.baseLat, dados.baseLon, destLat, destLon),
          aeroportoIata: p.aeroportoIata,
          pontos: this.gerarArcoAereo(dados.baseLat, dados.baseLon, destLat, destLon),
        });
        if (hasAeroDistinto) {
          rotas.push({
            origemNome: destNome,
            destinoNome: p.nome,
            modal: 'TransferAeroporto',
            tipoTrajeto: 'FallbackReto',
            rotaComprovada: false,
            distanciaKm: this.distanciaHaversineKm(destLat, destLon, p.lat, p.lon),
            aeroportoIata: p.aeroportoIata,
            pontos: [[destLat, destLon], [p.lat, p.lon]],
          });
        }
      } else {
        rotas.push({
          origemNome: dados.baseNome,
          destinoNome: p.nome,
          modal: p.modal,
          tipoTrajeto: 'FallbackReto',
          rotaComprovada: false,
          distanciaKm: this.distanciaHaversineKm(dados.baseLat, dados.baseLon, p.lat, p.lon),
          aeroportoIata: null,
          pontos: [[dados.baseLat, dados.baseLon], [p.lat, p.lon]],
        });
      }
    }

    for (const c of dados.conexoesPolo ?? []) {
      rotas.push({
        origemNome: 'Polo Sede',
        destinoNome: 'Satélite',
        modal: 'PoloTransfer',
        tipoTrajeto: 'FallbackReto',
        rotaComprovada: false,
        distanciaKm: c.km,
        aeroportoIata: null,
        pontos: [[c.sedeLat, c.sedeLon], [c.satLat, c.satLon]],
      });
    }
    return rotas;
  }

  private desenhar(): void {
    if (this.destroyed || !this.mapInstance || !this.layerGroup) return;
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

    // Rotas (reais OSRM / arcos aéreos / fallback legado)
    const rotas = dados.rotas && dados.rotas.length > 0 ? dados.rotas : this.sintetizarRotasLegado(dados);
    for (const r of rotas) {
      if (!r.pontos || r.pontos.length < 2) continue;
      const latLngs: L.LatLngExpression[] = r.pontos.map(pt => [pt[0], pt[1]]);
      bounds.push(latLngs[0], latLngs[latLngs.length - 1]);

      const modalTxt = this.rotuloModal(r.modal);
      const kmTxt = Math.round(r.distanciaKm || 0).toLocaleString('pt-BR');

      if (r.tipoTrajeto === 'Aereo') {
        const iataTxt = r.aeroportoIata ? ` (${this.esc(r.aeroportoIata)})` : '';
        const tip = `✈ Trajeto Aéreo: ${this.esc(r.origemNome)} → ${this.esc(r.destinoNome)}${iataTxt} · ${kmTxt} km`;
        L.polyline(latLngs, {
          color: '#0eaed4',
          weight: 2.8,
          dashArray: '5 7',
          opacity: 0.92,
        })
          .bindTooltip(tip, { sticky: true })
          .addTo(this.layerGroup);
      } else if (r.tipoTrajeto === 'Terrestre') {
        const tip = `${this.esc(r.origemNome)} → ${this.esc(r.destinoNome)} · ${this.esc(modalTxt)} · ${kmTxt} km (Rota rodoviária OSRM)`;
        L.polyline(latLngs, {
          color: this.corRotaTerrestre(r.modal),
          weight: 3.5,
          opacity: 0.88,
        })
          .bindTooltip(tip, { sticky: true })
          .addTo(this.layerGroup);
      } else {
        const tip = `${this.esc(r.origemNome)} → ${this.esc(r.destinoNome)} · ${this.esc(modalTxt)} · ${kmTxt} km (Trajeto estimado em linha reta)`;
        L.polyline(latLngs, {
          color: '#64748b',
          weight: 2.5,
          dashArray: '6 6',
          opacity: 0.78,
        })
          .bindTooltip(tip, { sticky: true })
          .addTo(this.layerGroup);
      }
    }

    // Marcador da Base SP (acima das polylines)
    L.circleMarker(basePt, {
      radius: 8,
      color: '#002449',
      fillColor: '#17d3ff',
      fillOpacity: 1,
      weight: 2,
    })
      .bindPopup(`<strong>Base ${this.esc(dados.baseNome)}</strong><br/>Raio bate-volta: ${dados.raioBateVoltaKm} km`)
      .addTo(this.layerGroup);

    // Pinos sutis de aeroporto quando distintos do destino
    const aeroportosDesenhados = new Set<string>();
    for (const p of dados.pontos) {
      if (
        p.aeroportoLat != null &&
        p.aeroportoLon != null &&
        (Math.abs(p.aeroportoLat - p.lat) > 0.02 || Math.abs(p.aeroportoLon - p.lon) > 0.02)
      ) {
        const chaveAero = `${p.aeroportoIata}|${p.aeroportoLat.toFixed(3)}|${p.aeroportoLon.toFixed(3)}`;
        if (!aeroportosDesenhados.has(chaveAero)) {
          aeroportosDesenhados.add(chaveAero);
          const aeroPt: L.LatLngExpression = [p.aeroportoLat, p.aeroportoLon];
          bounds.push(aeroPt);
          L.circleMarker(aeroPt, {
            radius: 5,
            color: '#002449',
            fillColor: '#ffffff',
            fillOpacity: 0.95,
            weight: 2,
          })
            .bindTooltip(`✈ Aeroporto ${this.esc(p.aeroportoIata)}`)
            .bindPopup(`<strong>✈ Aeroporto ${this.esc(p.aeroportoIata)}</strong><br/>Transfer terrestre até ${this.esc(p.cidade)}/${this.esc(p.uf)}`)
            .addTo(this.layerGroup);
        }
      }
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
      this.mapInstance.fitBounds(L.latLngBounds(bounds), { padding: [36, 36], maxZoom: 10, animate: false });
    }
    if (this.invalidateTimer) {
      clearTimeout(this.invalidateTimer);
    }
    this.invalidateTimer = setTimeout(() => {
      this.invalidateTimer = null;
      if (!this.destroyed && this.mapInstance) {
        this.mapInstance.invalidateSize({ animate: false });
      }
    }, 120);
  }
}
