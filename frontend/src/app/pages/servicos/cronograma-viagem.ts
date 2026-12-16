import { UnidadeViagemV2Resultado } from '../../core/viagem-v2.models';

export type ModoCronogramaViagem = 'Sequencial' | 'Paralelo';

export interface ItemCronogramaViagem {
  indice: number;
  nome: string;
  cidadeUf: string;
  papelPolo: string;
  poloSedeNome: string | null;
  modalLabel: string;
  tecnicos: number;
  diasUteis: number;
  noitesHospedagem: number;
  inicioIso: string;
  fimIso: string;
  inicioCurto: string;
  fimCurto: string;
  duracaoDiasCalendario: number;
  fdsResumo: string | null;
  barStartPct: number;
  barWidthPct: number;
  ehSatelite: boolean;
  temFdsNoLocal: boolean;
}

export interface SemanaEixoCronograma {
  rotulo: string;
  leftPct: number;
  widthPct: number;
}

export interface CronogramaViagem {
  modo: ModoCronogramaViagem;
  dataInicioIso: string;
  inicioFormatado: string;
  fimFormatado: string;
  totalDiasCalendario: number;
  diasUteisPrazo: number;
  totalDiasUteis: number;
  pernoitesCalendario: number;
  totalPernoites: number;
  picoTecnicos: number;
  semanas: SemanaEixoCronograma[];
  itens: ItemCronogramaViagem[];
}

const MS_POR_DIA = 86_400_000;

function clonarDataLocal(d: Date): Date {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate());
}

function adicionarDias(d: Date, dias: number): Date {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate() + dias);
}

function diferencaDias(a: Date, b: Date): number {
  const utcA = Date.UTC(a.getFullYear(), a.getMonth(), a.getDate());
  const utcB = Date.UTC(b.getFullYear(), b.getMonth(), b.getDate());
  return Math.round((utcB - utcA) / MS_POR_DIA);
}

function ehFimDeSemana(d: Date): boolean {
  const dow = d.getDay();
  return dow === 0 || dow === 6;
}

function paraIso(d: Date): string {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const dia = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${dia}`;
}

function formatarCurto(d: Date): string {
  const dia = String(d.getDate()).padStart(2, '0');
  const mes = String(d.getMonth() + 1).padStart(2, '0');
  return `${dia}/${mes}`;
}

function formatarCompleto(d: Date): string {
  const dia = String(d.getDate()).padStart(2, '0');
  const mes = String(d.getMonth() + 1).padStart(2, '0');
  return `${dia}/${mes}/${d.getFullYear()}`;
}

function parseIsoSeguro(iso: string): Date | null {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec((iso ?? '').trim());
  if (!m) return null;
  const ano = Number(m[1]);
  const mes = Number(m[2]);
  const dia = Number(m[3]);
  const dt = new Date(ano, mes - 1, dia);
  if (dt.getFullYear() !== ano || dt.getMonth() !== mes - 1 || dt.getDate() !== dia) {
    return null;
  }
  return dt;
}

function ajustarParaDiaUtil(d: Date): Date {
  let cursor = clonarDataLocal(d);
  while (ehFimDeSemana(cursor)) {
    cursor = adicionarDias(cursor, 1);
  }
  return cursor;
}

function proximoDiaUtil(d: Date): Date {
  return ajustarParaDiaUtil(adicionarDias(d, 1));
}

function avancarDiasUteis(inicio: Date, diasUteis: number): Date {
  const alvo = Math.max(1, Math.round(diasUteis));
  let cursor = ajustarParaDiaUtil(inicio);
  let contados = 1;
  while (contados < alvo) {
    cursor = proximoDiaUtil(cursor);
    contados++;
  }
  return cursor;
}

/** Retorna a próxima segunda-feira (ou hoje, se já for segunda) em formato YYYY-MM-DD. */
export function proximaSegundaIso(base: Date = new Date()): string {
  const hoje = clonarDataLocal(base);
  const dow = hoje.getDay();
  const delta = dow === 1 ? 0 : dow === 0 ? 1 : 8 - dow;
  return paraIso(adicionarDias(hoje, delta));
}

/** Mapeia códigos de modal do backend/V2 para rótulos legíveis em português. */
export function rotuloModalViagem(modal: string): string {
  const mapa: Record<string, string> = {
    Automatico: 'Automático',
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

interface AlocacaoBruta {
  unidade: UnidadeViagemV2Resultado;
  inicio: Date;
  fim: Date;
  ehSatelite: boolean;
}

function ordenarPorPolo(unidades: UnidadeViagemV2Resultado[]): UnidadeViagemV2Resultado[] {
  const satelitesPorSede = new Map<string, UnidadeViagemV2Resultado[]>();
  const principais: UnidadeViagemV2Resultado[] = [];

  for (const u of unidades) {
    if (u.papelPolo === 'Satelite' && u.poloSedeNome) {
      const chave = u.poloSedeNome.trim().toLowerCase();
      const lista = satelitesPorSede.get(chave) ?? [];
      lista.push(u);
      satelitesPorSede.set(chave, lista);
    } else {
      principais.push(u);
    }
  }

  const ordenadas: UnidadeViagemV2Resultado[] = [];
  const usadas = new Set<number>();

  for (const p of principais) {
    ordenadas.push(p);
    usadas.add(p.indice);
    const chave = p.nome.trim().toLowerCase();
    for (const sat of satelitesPorSede.get(chave) ?? []) {
      ordenadas.push(sat);
      usadas.add(sat.indice);
    }
  }

  for (const u of unidades) {
    if (!usadas.has(u.indice)) {
      ordenadas.push(u);
    }
  }

  return ordenadas;
}

/** Constrói o cronograma estimado de campo a partir dos resultados de viagem por unidade. */
export function construirCronogramaViagem(
  unidades: UnidadeViagemV2Resultado[],
  dataInicioIso: string,
  modo: ModoCronogramaViagem,
): CronogramaViagem | null {
  if (!unidades || unidades.length === 0) return null;

  const dataBase = parseIsoSeguro(dataInicioIso) ?? parseIsoSeguro(proximaSegundaIso())!;
  const inicioProjeto = ajustarParaDiaUtil(dataBase);
  const ordenadas = ordenarPorPolo(unidades);

  const alocacoes: AlocacaoBruta[] = [];
  const fimPorSede = new Map<string, Date>();
  let cursorSequencial = inicioProjeto;

  for (const u of ordenadas) {
    const diasUteis = Math.max(1, Math.round(u.diasUteis || 1));
    const ehSatelite = u.papelPolo === 'Satelite';
    const sedeKey = (u.poloSedeNome ?? '').trim().toLowerCase();

    let inicio: Date;
    if (modo === 'Sequencial') {
      inicio = cursorSequencial;
    } else if (ehSatelite && sedeKey && fimPorSede.has(sedeKey)) {
      inicio = proximoDiaUtil(fimPorSede.get(sedeKey)!);
    } else {
      inicio = inicioProjeto;
    }

    const fim = avancarDiasUteis(inicio, diasUteis);
    alocacoes.push({ unidade: u, inicio, fim, ehSatelite });

    if (ehSatelite && sedeKey) {
      fimPorSede.set(sedeKey, fim);
    } else {
      fimPorSede.set(u.nome.trim().toLowerCase(), fim);
    }

    cursorSequencial = proximoDiaUtil(fim);
  }

  let minStart = alocacoes[0].inicio;
  let maxEnd = alocacoes[0].fim;
  let totalDiasUteis = 0;
  let totalPernoites = 0;

  for (const a of alocacoes) {
    if (a.inicio < minStart) minStart = a.inicio;
    if (a.fim > maxEnd) maxEnd = a.fim;
    totalDiasUteis += Math.max(1, Math.round(a.unidade.diasUteis || 1));
    totalPernoites += Math.max(0, Math.round(a.unidade.noitesHospedagem || 0));
  }

  const totalSpanDays = Math.max(1, diferencaDias(minStart, maxEnd) + 1);

  // Prazo útil real do projeto (dias Seg-Sex entre minStart e maxEnd)
  let diasUteisPrazo = 0;
  for (let offset = 0; offset < totalSpanDays; offset++) {
    const dia = adicionarDias(minStart, offset);
    if (!ehFimDeSemana(dia)) diasUteisPrazo++;
  }
  const pernoitesCalendario = totalPernoites > 0 ? Math.max(0, totalSpanDays - 1) : 0;

  // Pico real de técnicos simultâneos ao longo do intervalo
  let picoTecnicos = 0;
  for (let offset = 0; offset < totalSpanDays; offset++) {
    const dia = adicionarDias(minStart, offset);
    let ativosNoDia = 0;
    for (const a of alocacoes) {
      if (dia >= a.inicio && dia <= a.fim) {
        ativosNoDia += Math.max(1, a.unidade.tecnicos || 1);
      }
    }
    if (ativosNoDia > picoTecnicos) picoTecnicos = ativosNoDia;
  }

  const itens: ItemCronogramaViagem[] = alocacoes.map(a => {
    const u = a.unidade;
    const offsetDias = Math.max(0, diferencaDias(minStart, a.inicio));
    const duracao = Math.max(1, diferencaDias(a.inicio, a.fim) + 1);
    const barStartPct = Math.min(96, (offsetDias / totalSpanDays) * 100);
    const rawWidth = (duracao / totalSpanDays) * 100;
    const barWidthPct = Math.max(4, Math.min(100 - barStartPct, rawWidth));

    const fds = u.comparativoFds;
    const fdsResumo =
      fds && fds.finaisDeSemana > 0
        ? `${fds.finaisDeSemana} FDS · ${fds.opcaoEscolhida}`
        : null;
    const temFdsNoLocal = Boolean(
      fds && fds.finaisDeSemana > 0 && fds.opcaoEscolhida.toLowerCase().includes('ficar'),
    );

    return {
      indice: u.indice,
      nome: u.nome,
      cidadeUf: `${u.cidade}/${u.uf}`,
      papelPolo: u.papelPolo,
      poloSedeNome: u.poloSedeNome ?? null,
      modalLabel: rotuloModalViagem(u.modalEfetivo),
      tecnicos: Math.max(1, u.tecnicos || 1),
      diasUteis: Math.max(1, Math.round(u.diasUteis || 1)),
      noitesHospedagem: Math.max(0, Math.round(u.noitesHospedagem || 0)),
      inicioIso: paraIso(a.inicio),
      fimIso: paraIso(a.fim),
      inicioCurto: formatarCurto(a.inicio),
      fimCurto: formatarCurto(a.fim),
      duracaoDiasCalendario: duracao,
      fdsResumo,
      barStartPct,
      barWidthPct,
      ehSatelite: a.ehSatelite,
      temFdsNoLocal,
    };
  });

  // Eixo de semanas (até 8 marcações proporcionais)
  const numSemanasBruto = Math.max(1, Math.ceil(totalSpanDays / 7));
  const passoSemanas = numSemanasBruto > 8 ? Math.ceil(numSemanasBruto / 8) : 1;
  const semanas: SemanaEixoCronograma[] = [];
  for (let sem = 0; sem < numSemanasBruto; sem += passoSemanas) {
    const startDay = sem * 7;
    const endDay = Math.min(totalSpanDays, (sem + passoSemanas) * 7);
    const dataSem = adicionarDias(minStart, startDay);
    semanas.push({
      rotulo: `Sem ${sem + 1} · ${formatarCurto(dataSem)}`,
      leftPct: (startDay / totalSpanDays) * 100,
      widthPct: Math.max(4, ((endDay - startDay) / totalSpanDays) * 100),
    });
  }

  return {
    modo,
    dataInicioIso: paraIso(minStart),
    inicioFormatado: formatarCompleto(minStart),
    fimFormatado: formatarCompleto(maxEnd),
    totalDiasCalendario: totalSpanDays,
    diasUteisPrazo,
    totalDiasUteis,
    pernoitesCalendario,
    totalPernoites,
    picoTecnicos,
    semanas,
    itens,
  };
}
