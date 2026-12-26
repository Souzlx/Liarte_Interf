"""Gera a referência de paridade executando o LIARTE Python, sem modificá-lo.

Uso (com as dependências do requirements.txt da referência):
    python referencia_python.py --legado CAMINHO_DO_WORKTREE_29f9e036 --saida ../../tests/fixtures/paridade

Os dados são sintéticos. O caminho completo da referência é exercitado: sincronizador,
histórico SQLite, provedor local e DatasetQuery. Nenhum acesso à rede ocorre.
"""

from __future__ import annotations

import argparse
from dataclasses import replace
from fractions import Fraction
import json
from pathlib import Path
import random
import subprocess
import sys
import tempfile
from threading import Event
import time

CODES = ("29161220", "29141100", "28112290", "39100019", "01012100")
START, END = "2025-11", "2026-09"
COUNTRIES = (
    "China", "Estados Unidos", "Alemanha", "África do Sul", "Índia", "Países Baixos (Holanda)",
    "Holanda", "Taiwan (Formosa)", "Coreia do Sul", "Emirados Árabes Unidos",
)
STATES = ("São Paulo", "Santa Catarina", "Paraná", "Rio Grande do Sul", "Ceará", "Não Declarada", "Exterior")
URFS = ("0817800 - PORTO DE SANTOS", "0927800 - ITAJAI", "0917800 - PORTO DE PARANAGUA", "ALF - PORTO \"NOVO\"", "0817600 - AEROPORTO DE GUARULHOS")
CITIES = ("Santos - SP", "Itajaí - SC", "São José dos Pinhais - PR", "Fortaleza - CE", "Joinville - SC")
DESCRIPTIONS = {
    "29161220": "Ésteres de etila do ácido acrílico", "29141100": "Acetona", "28112290": "Outros dióxidos de silício",
    "39100019": "Outros silicones em formas primárias", "01012100": "Cavalos reprodutores de raça pura",
}


def months():
    year, month = map(int, START.split("-"))
    while f"{year:04d}-{month:02d}" <= END:
        yield f"{year:04d}-{month:02d}"
        year, month = (year + 1, 1) if month == 12 else (year, month + 1)


def cents_text(value, rng):
    """Representações equivalentes aceitas pelo contrato, incluindo JSON numérico e expoente."""
    whole, cents = divmod(value, 100)
    if cents:
        return f"{whole}.{cents:02d}"
    return rng.choice((str(whole), f"{whole}.0", f"{whole}.00", f"{whole}e0"))


def build_rows():
    rng = random.Random(20261226)
    general, municipal = [], []
    for month in months():
        year, number = month.split("-")
        if month == "2026-02":
            continue  # Mês coberto e vazio nas duas bases.
        for code in CODES:
            used = set()
            for _ in range(rng.randrange(3, 10)):
                key = rng.choice(COUNTRIES), rng.choice(STATES), rng.choice(URFS)
                if key in used:
                    continue
                used.add(key)
                kg = rng.choice((0, 1, 3, 7, rng.randrange(1, 10**6), 1000 * rng.randrange(1, 300)))
                # Preços repetidos exercitam os empates da ordenação exata.
                fob = kg * rng.choice((100, 150, 153)) if kg and rng.random() < 0.4 else rng.randrange(1, 10**9)
                freight, insurance = rng.randrange(0, 10**7), rng.randrange(0, 10**5)
                description = DESCRIPTIONS[code]
                if code == "28112290" and month >= "2026-04":
                    description += " (redação revisada)"
                general.append({
                    "coNcm": code, "year": year, "monthNumber": number, "ncm": description, "state": key[1], "urf": key[2],
                    "country": key[0], "metricFOB": cents_text(fob, rng), "metricFreight": cents_text(freight, rng),
                    "metricInsurance": cents_text(insurance, rng), "metricCIF": cents_text(fob + freight + insurance, rng), "metricKG": str(kg),
                })
        for code in sorted({code[:4] for code in CODES}):
            used = set()
            for _ in range(rng.randrange(2, 7)):
                key = rng.choice(COUNTRIES), rng.choice(CITIES)
                if key in used:
                    continue
                used.add(key)
                state = {"SP": "São Paulo", "SC": "Santa Catarina", "PR": "Paraná", "CE": "Ceará"}[key[1][-2:]]
                municipal.append({
                    "headingCode": code, "heading": f"Posição {code}: descrição municipal", "year": year, "monthNumber": number,
                    "state": state, "noMunMinsgUf": key[1], "country": key[0],
                    "metricFOB": cents_text(rng.randrange(1, 10**9), rng), "metricKG": str(rng.choice((0, rng.randrange(1, 10**6)))),
                })
    # Três linhas próximas do limite de 64 bits: a soma do recorte só cabe em inteiro maior.
    for index, country in enumerate(("China", "Alemanha", "Índia")):
        fob = 9_000_000_000_000_000_000 + index
        general.append({
            "coNcm": "39100019", "year": "2026", "monthNumber": "09", "ncm": DESCRIPTIONS["39100019"], "state": "Sao Paulo",
            "urf": "9999999 - VOLUME DE TESTE", "country": country, "metricFOB": f"{fob // 100}.{fob % 100:02d}", "metricFreight": "7.01",
            "metricInsurance": "0", "metricCIF": f"{(fob + 701) // 100}.{(fob + 701) % 100:02d}", "metricKG": str(9_000_000_000_000_000_000 - index),
        })
    rng.shuffle(general)
    rng.shuffle(municipal)
    general.append(dict(general[0]))  # Repetição idêntica é aceita uma única vez.
    return general, municipal


class FakeClient:
    """Responde ao sincronizador da referência com as linhas da fixture."""

    def __init__(self, document):
        self.document = document
        self.cancel_check = None

    def close(self):
        pass

    def latest_published_period(self):
        return self.document["end"], self.document["updated"]

    def request_json(self, method, path, body=None):
        year, month = self.document["end"].split("-")
        return {"data": {"year": year, "monthNumber": month, "updated": self.document["updated"]}}

    def _rows(self, rows, start, end):
        return [dict(row) for row in rows if start <= f"{row['year']}-{row['monthNumber']}" <= end]

    def query_imports(self, codes, start, end):
        return self._rows(self.document["general"], start, end)

    def query_municipal_imports(self, codes, start, end):
        return self._rows(self.document["municipal"], start, end)


def cases(Selection, Period, page_sizes=(25,)):
    whole = Selection(Period(START, END), page_size=25)
    yield "tudo", whole
    for column in range(12):
        for descending in (False, True):
            yield f"geral-ordem-{column}-{descending}", replace(whole, sort_column=column, descending=descending, page=2)
    municipal = replace(whole, kind="municipal")
    for column in range(9):
        for descending in (False, True):
            yield f"municipal-ordem-{column}-{descending}", replace(municipal, sort_column=column, descending=descending)
    yield "um-ncm", replace(whole, ncm_values=("29161220",))
    yield "holanda", replace(whole, country_values=("Holanda",))
    yield "taiwan-e-china", replace(whole, country_values=("Taiwan", "China"), sort_column=9, descending=True)
    yield "uf-nd-ex", replace(whole, state_values=("ND", "EX"))
    yield "urf-com-aspas", replace(whole, port_values=('ALF - PORTO "NOVO"',))
    yield "combinado", replace(whole, ncm_values=("29161220", "28112290"), state_values=("SP", "SC"), country_values=("China", "Índia", "Holanda"))
    yield "sem-resultado", replace(whole, ncm_values=("29161220",), port_values=("INEXISTENTE",))
    yield "mes-vazio", replace(whole, period=Period("2026-02", "2026-02"))
    yield "dois-meses", replace(whole, period=Period("2026-08", "2026-09"))
    yield "vira-ano", replace(whole, period=Period("2025-12", "2026-01"), sort_column=11)
    yield "volume-64-bits", replace(whole, period=Period("2026-09", "2026-09"), ncm_values=("39100019",))
    for name, text in (
        ("acentos", "africa"), ("codigo", "2914"), ("termos", "santos china"), ("mes", "setembro"), ("mes-numero", "2026-08"),
        ("descricao", "redacao revisada"), ("nada", "zzz"), ("rotulo-original", "baixos"), ("uf", "sp"), ("pontuacao", '"novo"'),
    ):
        yield f"busca-{name}", replace(whole, search=text)
    yield "busca-municipal", replace(municipal, search="itajai 2811")
    yield "municipio", replace(municipal, city_values=("Santos - SP",))
    yield "pagina-alem-do-fim", replace(whole, page=999, page_size=100)


def text(value):
    return None if value is None else str(value)


def ratio(value, places):
    """Arredondamento de apresentação da referência, para comparar razões sem depender de precisão."""
    from liarte_core.domain import number
    return None if value is None else number(value, places)


def aggregate(item):
    return None if item is None else {
        "fob": str(item.fob_cents), "freight": text(item.freight_cents), "insurance": text(item.insurance_cents), "kg": str(item.kg),
        "records": item.records, "unweighed": str(item.unweighed_cents), "value": str(item.value_cents),
        "unit_price": ratio(item.unit_price, 6), "fob_per_kg": ratio(item.fob_per_kg, 6), "freight_per_kg": ratio(item.freight_per_kg, 6),
        "freight_share": ratio(item.freight_share, 6),
    }


def describe(result):
    from liarte_core.domain import money
    from liarte_core.procurement import change
    selection, market = result.selection, result.procurement
    return {
        "selection": {
            "start": selection.period.start, "end": selection.period.end, "municipal": selection.kind == "municipal",
            "codes": selection.ncm_values, "countries": selection.country_values, "states": selection.state_values,
            "places": selection.city_values if selection.kind == "municipal" else selection.port_values,
            "search": selection.search, "sort": selection.sort_column, "descending": selection.descending,
            "page": selection.page, "page_size": selection.page_size,
        },
        "totals": {
            "records": result.totals.records, "fob": str(result.totals.fob_cents), "value": str(result.totals.value_cents), "kg": str(result.totals.kg),
            "codes": result.totals.ncms, "countries": result.totals.countries, "money": money(result.totals.value_cents), "price": ratio(result.totals.price, 3),
        },
        "monthly": [[month, str(value)] for month, value in result.monthly],
        "table_count": result.table_count, "page": result.page, "pages": result.pages,
        "months": [{
            "month": item.period, "total": aggregate(item.aggregate), "rolling": aggregate(item.rolling), "rolling_valid": item.rolling_price_valid,
        } for item in market.months],
        "origins": [{
            "country": item.name, "total": aggregate(item.aggregate), "latest": aggregate(item.latest), "previous": aggregate(item.previous),
            "priced_months": item.priced_months,
            "price_change": ratio(change(item.latest.unit_price, item.previous.unit_price if item.previous else None), 4),
        } for item in market.origins],
        "top_three_share": ratio(market.top3_share, 6), "product_label": market.product_label, "codes": market.codes,
        "rows": [{
            "month": row.period, "code": row.code, "product": row.product, "state": row.state, "country": row.country,
            "place": row.city if selection.kind == "municipal" else row.port, "fob": str(row.fob_cents), "value": str(row.value_cents), "kg": str(row.kg),
            "price": None if not row.kg else str(Fraction(row.value_cents, row.kg * 100)),
        } for row in result.rows],
    }


def charts(result):
    """Séries do gráfico mensal como o botão de cópia do LIARTE Python as entrega."""
    from liarte_desktop.analytics import present
    return {key: {
        "rows": ["\t".join([p["period"], p["tableValue"], *([p["tableMoving"]] if item["rollingLabel"] else [])]) for p in item["points"]],
        "change": item["change"], "coverage": item["coverage"], "reference": item["hasRolling"],
    } for key, item in present(result.procurement)["series"].items()}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--legado", type=Path, required=True)
    parser.add_argument("--saida", type=Path, required=True)
    arguments = parser.parse_args()
    sys.path.insert(0, str(arguments.legado / "src"))
    from liarte_core.comex_historical import HistoricalComexProvider
    from liarte_core.domain import Period, Selection

    commit = subprocess.run(
        ["git", "-C", str(arguments.legado), "rev-parse", "HEAD"], capture_output=True, text=True, check=True).stdout.strip()
    general, municipal = build_rows()
    document = {
        "note": "Dados sintéticos gerados por tools/parity/referencia_python.py. Não representam importações reais.",
        "codes": CODES, "start": START, "end": END, "updated": "2026-10-06", "general": general, "municipal": municipal,
    }
    with tempfile.TemporaryDirectory() as directory:
        provider = HistoricalComexProvider(
            Path(directory), codes=CODES, client_factory=lambda *a, **k: FakeClient(document), sync_options={"first_month": START})
        started = time.perf_counter()
        outcome = provider.synchronize(Event(), lambda *a: None, force=True)
        assert outcome["status"] == "updated", outcome
        expected = []
        for name, selection in cases(Selection, Period):
            result = provider.query(selection, Event(), lambda *a: None)
            expected.append({"name": name, **describe(result), "charts": charts(result)})
        options = {kind: provider.options(kind) for kind in ("general", "municipal")}
        provider.close()
        print(f"{len(expected)} casos em {time.perf_counter() - started:.2f} s; commit {commit}")
    arguments.saida.mkdir(parents=True, exist_ok=True)
    compact = lambda value: json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    lines = ",\n".join(compact(item) for item in expected)
    (arguments.saida / "linhas.json").write_text(json.dumps(document, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    (arguments.saida / "esperado-python.json").write_text(
        '{"commit":%s,"options":%s,"cases":[\n%s\n]}\n' % (compact(commit), compact(options), lines), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
