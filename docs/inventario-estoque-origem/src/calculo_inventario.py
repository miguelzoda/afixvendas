"""Dimensionamento de equipe e custo de inventário de estoque.

Uso:
    python src/calculo_inventario.py                 # premissas padrão
    python src/calculo_inventario.py --skus 12000 --produtividade 90 --valor-hh 175
"""
import argparse
import math
from dataclasses import dataclass


@dataclass
class Premissas:
    skus: int = 9213
    pecas: int = 58121
    produtividade: float = 80.0      # SKUs/h por técnico (1ª e 2ª contagem)
    pct_divergencia: float = 0.10    # fração de SKUs que vão para a 3ª contagem
    produtividade_3a: float = 40.0   # SKUs/h por técnico na 3ª contagem
    horas_pagas: float = 8.0         # horas pagas por turno
    horas_efetivas: float = 6.5      # horas efetivas de contagem por turno
    contadores_por_lider: int = 9
    coordenadores: int = 1
    analistas: int = 1
    valor_hh: float = 160.0          # R$ por hora-homem
    contingencia: float = 0.0        # fração sobre o custo


def calcular(p: Premissas) -> dict:
    etapas = [
        ("1ª contagem (completa)", p.skus, p.produtividade),
        ("2ª contagem cega (completa)", p.skus, p.produtividade),
        ("3ª contagem (divergências)", round(p.skus * p.pct_divergencia), p.produtividade_3a),
    ]
    linhas = []
    for dia, (nome, skus, prod) in enumerate(etapas, start=1):
        hh_prod = skus / prod
        contadores = math.ceil(hh_prod / p.horas_efetivas)
        lideres = math.ceil(contadores / p.contadores_por_lider)
        pessoas = contadores + lideres + p.coordenadores + p.analistas
        hh_pagas = pessoas * p.horas_pagas
        linhas.append(dict(dia=dia, etapa=nome, skus=skus, hh_produtivas=hh_prod,
                           contadores=contadores, lideres=lideres, pessoas=pessoas,
                           hh_pagas=hh_pagas, custo=hh_pagas * p.valor_hh))
    custo = sum(l["custo"] for l in linhas) * (1 + p.contingencia)
    return dict(
        linhas=linhas,
        pico_contadores=max(l["contadores"] for l in linhas),
        pico_pessoas=max(l["pessoas"] for l in linhas),
        hh_pagas=sum(l["hh_pagas"] for l in linhas),
        custo_total=custo,
        custo_por_sku=custo / p.skus,
        custo_por_peca=custo / p.pecas,
    )


def brl(v: float) -> str:
    return f"R$ {v:,.2f}".replace(",", "X").replace(".", ",").replace("X", ".")


def main():
    ap = argparse.ArgumentParser()
    d = Premissas()
    for campo, valor in vars(d).items():
        ap.add_argument("--" + campo.replace("_", "-"), type=type(valor), default=valor)
    p = Premissas(**{k: v for k, v in vars(ap.parse_args()).items()})
    r = calcular(p)
    for l in r["linhas"]:
        print(f"Dia {l['dia']} | {l['etapa']:<28} | {l['skus']:>6} SKUs | "
              f"{l['contadores']:>3} contadores | {l['pessoas']:>3} pessoas | "
              f"{l['hh_pagas']:>6.1f} HH | {brl(l['custo'])}")
    print(f"\nPico: {r['pico_contadores']} contadores / {r['pico_pessoas']} pessoas")
    print(f"Horas-homem pagas: {r['hh_pagas']:.1f}")
    print(f"Custo total: {brl(r['custo_total'])}  "
          f"(por SKU {brl(r['custo_por_sku'])}, por peça {brl(r['custo_por_peca'])})")


if __name__ == "__main__":
    main()
