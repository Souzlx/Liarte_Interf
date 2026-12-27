"""Gera a referência de paridade do Estoque executando o LIARTE Python, sem modificá-lo.

Fixtures sintéticas do repositório:
    python estoque_python.py --saida ../../tests/fixtures/estoque
Comparação local com uma base existente (o resultado fica fora do repositório):
    python estoque_python.py --base BASE.liarte --saida PASTA_TEMPORARIA

O primeiro comando usa só dados inventados. O segundo nunca deve gravar dentro do repositório.
"""

from __future__ import annotations

import argparse
from dataclasses import replace
from datetime import date, timedelta
import gzip
import hashlib
import json
from pathlib import Path
import random
import statistics
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "src"))

from liarte_core.inventory import (  # noqa: E402
    SCALE, Balance, Closing, InventoryData, Product, Sale, StockSelection, analyze_inventory, month_range,
)
from liarte_core.inventory_alerts import AlertPolicy, analyze_stock_alerts  # noqa: E402
from liarte_core.inventory_compare import compare_inventory_months  # noqa: E402
from liarte_core.inventory_io import read_snapshot, write_snapshot  # noqa: E402
from liarte_core.inventory_monthly import analyze_monthly_inventory  # noqa: E402
from liarte_core.inventory_performance import analyze_product_performance, product_performance_detail  # noqa: E402

AS_OF = date(2026, 9, 17)
ACTIVITIES = {"Até 30 dias": "Within30Days", "31–90 dias": "Within90Days", "Mais de 90 dias": "Over90Days", "Sem venda": "NoSale"}
CLASSES = {"A": "A", "B": "B", "C": "C", "—": "None"}


def synthetic() -> InventoryData:
    """Casos difíceis: saldos zerados e negativos, custo zero, lacunas, devoluções, sinal ausente e empates."""
    rng = random.Random(20261226)
    products = tuple(
        Product(f"SIM-{n:03d}", f"Produto sintético {n} Ção", f"Grupo {n % 5}", ("Revenda", "Matéria-prima", "Embalagem")[n % 3], "UN" if n % 7 == 0 else "KG")
        for n in range(1, 41)
    )
    balances, closings, sales = [], [], []
    months = month_range("2024-10", "2026-09")
    for number, product in enumerate(products, 1):
        for branch in ("01", "02", "03"):
            if rng.random() < 0.35:
                continue
            cost = rng.choice((137, 999, 25_000, 1_250_000))
            for warehouse in rng.sample(("10", "20", "30"), rng.randint(1, 3)):
                quantity = rng.choice((0, -rng.randint(1, 9 * SCALE), rng.randint(1, 10**6), *(rng.randint(1, 9000) * SCALE + rng.randint(0, 999_999) for _ in range(6))))
                value = quantity * cost // SCALE if rng.random() < 0.9 else 0
                if number in (38, 39):
                    quantity, value = 5 * SCALE, 70_000  # Empate de capital, decidido pelo código.
                balances.append(Balance(product.code, branch, warehouse, product.unit, quantity, value))
                if rng.random() < 0.15:
                    continue
                for month in months:
                    if month == "2026-04" or rng.random() < 0.07:
                        continue  # Abril inteiro sem fechamento: lacuna na série.
                    q = max(-SCALE, int(quantity * rng.uniform(0.5, 1.6)))
                    closings.append(Closing(product.code, branch, warehouse, product.unit, month, q, q * cost // SCALE,
                                            rng.choice((None, 0.0, round(rng.uniform(-0.2, 6), rng.randint(0, 15)))), rng.choice((None, rng.uniform(0, 900)))))
            behavior = rng.choice(("sempre", "sempre", "sempre", "parou", "nunca", "devolve", "poucas"))
            if behavior == "nunca":
                continue
            day = date(2025, 2, 11) + timedelta(days=rng.randint(0, 40))
            last = AS_OF - timedelta(days={"parou": rng.randint(85, 300), "poucas": rng.randint(28, 95)}.get(behavior, rng.randint(0, 5)))
            while day <= last:
                sold = rng.randint(1, 60 * SCALE)
                if rng.random() < (0.5 if behavior == "devolve" else 0.06):
                    sold = -sold
                sales.append(Sale(product.code, branch, product.unit, day, sold, sold * cost // SCALE, rng.choice((None, None, sold > 0, True))))
                day += timedelta(days=rng.randint(1, 80 if behavior == "poucas" else 9))
    return InventoryData(
        AS_OF, "sintetica-paridade", hashlib.sha256(b"sintetica-paridade").hexdigest(), products, tuple(balances), tuple(closings), tuple(sales),
        (("01", "Filial A"), ("02", "Filial B"), ("03", "Filial C")), (("10", "Central"), ("20", "Externo"), ("30", "Trânsito")), ("Dados sintéticos.",),
    )


def selections(data: InventoryData):
    end = data.as_of.strftime("%Y-%m")
    oldest = min([c.period for c in data.closings] + [end])
    periods = month_range(oldest, end)
    year = StockSelection(periods[-12:][0], end)
    top = max(data.balances, key=lambda b: b.cost)
    product = next(p for p in data.products if p.code == top.product)
    yield year
    yield StockSelection(oldest, end)
    yield StockSelection(end, end)
    yield StockSelection(periods[-8], periods[-3])
    yield replace(year, branch=top.branch)
    yield replace(year, warehouse=top.warehouse)
    yield replace(year, unit=top.unit, kind=product.kind)
    yield replace(year, group=product.group)
    yield replace(year, product=product.code)
    for name in ACTIVITIES:
        yield replace(year, activity=name)
    for name in "ABC":
        yield replace(year, abc=name)
    for name in ("positive", "zero", "negative"):
        yield replace(year, balance=name)
    yield replace(year, branch=top.branch, warehouse=top.warehouse, abc="A", balance="positive")


def alert(item):
    return [item.code, item.branch, item.unit, str(item.quantity), str(item.cost), item.last_sale and item.last_sale.isoformat(), item.days_since_sale, item.coverage]


TRENDS = {"insufficient": "Unknown", "negative": "Negative", "no_positive": "NoSales", "resumed": "Resumed", "up": "Up", "down": "Down", "stable": "Stable"}


def text(value):
    return None if value is None else str(value)


def comparison(measure, unit, item):
    parts = [] if not item["available"] else [
        text(item["matchedChange"]), item["matchedCount"], text(item["addedValue"]), item["addedCount"], text(-item["missingValue"]), item["missingCount"]]
    groups = [[[g["key"], text(g["before"]), text(g["after"]), text(g["change"])] for g in item[name]] for name in ("products", "branches")]
    return {"measure": measure, "unit": unit, "values": [text(item["before"]), text(item["after"]), text(item["change"]), item["percentage"]],
            "parts": parts, "products": groups[0], "branches": groups[1]}


def history(data, selected, result):
    """Pares de meses vizinhos, distantes, iguais, invertidos e parciais; janelas de 1, 3 e 6 meses."""
    months = analyze_monthly_inventory(data, selected, result)
    periods = [m["period"] for m in months]
    pairs = {(periods[a], periods[b]) for a, b in ((-3, -2), (-2, -1), (0, -2), (-2, 0), (-2, -2), (len(periods) // 2 - 1, len(periods) // 2)) if len(periods) >= max(abs(a), abs(b), 1)}
    comparisons = []
    for base, target in sorted(pairs):
        item = compare_inventory_months(months, base, target)
        views = [comparison("Cost", "", item["stock"])]
        for unit in item["units"]:
            views += [comparison("Quantity", unit, item["quantityByUnit"][unit]), comparison("Sales", unit, item["salesByUnit"][unit])]
        comparisons.append({"base": base, "target": target, "views": views})
    performance = []
    for window in (1, 3, 6):
        report = analyze_product_performance(months, selected, window=window)
        performance.append({"window": window, "periods": [report["basePeriods"][0], report["targetPeriods"][0], report["targetPeriod"]], "available": report["available"], "rows": [
            [r["code"], r["unit"], text(r["previous"]), text(r["sold"]), text(r["change"]), r["percentage"], TRENDS[r["status"]], text(r["stockQuantity"]), text(r["stockCost"]),
             r["turnover"], r["turnoverCount"], r["coverage"], r["positiveMonths"], text(r["matchedStockChange"]), r["matchedCount"], r["addedCount"], r["missingCount"]]
            for r in report["rows"]]})
        series = [] if window != 3 or not report["rows"] else [
            [code, unit, [[p["period"], text(p["sales"]), text(p["quantity"]), text(p["cost"]), p["salesPartial"], p["stockPartial"]]
                          for p in product_performance_detail(months, selected, code, unit, window=3, report=report)["series"]]]
            for code, unit in dict.fromkeys((r["code"], r["unit"]) for r in (report["rows"][0], report["rows"][-1]))]
        performance[-1]["series"] = series
    return {"units": sorted({u for m in months for u in m["stockQuantity"]}), "comparisons": comparisons, "performance": performance}


def expected(data: InventoryData, selected: StockSelection) -> dict:
    result = analyze_inventory(data, selected)
    policies = [AlertPolicy(), AlertPolicy(stale_days=10, coverage_days=400)]
    alerts = [analyze_stock_alerts(data, selected, result, policy) for policy in policies]
    turnovers = [r.turnover for r in result.rows if r.turnover is not None and r.turnover >= 0 and r.balance.quantity > 0]
    return {
        "selection": {name: getattr(selected, name) for name in ("start", "end", "product", "group", "branch", "warehouse", "unit", "kind", "balance")}
        | {"abc": selected.abc, "activity": ACTIVITIES.get(selected.activity, "")},
        "rows": [
            [r.balance.product, r.balance.branch, r.balance.warehouse, r.balance.unit, CLASSES[r.abc], ACTIVITIES[r.activity], r.last_sale and r.last_sale.isoformat(),
             r.days_since_sale, str(r.sold), r.coverage, r.turnover, r.source_days, r.monthly_mean, r.monthly_std, r.cv]
            for r in result.rows
        ],
        "totalCost": str(result.total_cost),
        "products": next(m["value"] for m in result.metrics if m["label"] == "Produtos com saldo"),
        "quantity": next(m["full"] for m in result.metrics if m["label"] == "Quantidade"),
        "medianTurnover": statistics.median(turnovers) if turnovers else None,
        "turnoverPositions": len(turnovers),
        "staleFull": next(m["full"] for m in result.metrics if m["label"] == "Sem venda >90 dias").split(". ")[0],
        "trend": [[p["period"], None if p["raw"] is None else str(p["raw"]), p["partial"], p["movingValue"]] for p in result.trend],
        "change": result.history_summary["changeValue"],
        "scope": result.historical_scope,
        "sales": [[m["period"], m["unit"], None if m["quantity"] is None else str(m["quantity"]), m["partial"]] for m in result.sales_months],
        "ranking": [[r["code"], str(r["value"]), r["shareValue"], r["cumulativeValue"], CLASSES[r["abc"]]] for r in result.ranking],
        "activity": [str(a["value"]) for a in result.activity],
        "alerts": [
            {"staleDays": a.policy.stale_days, "coverageDays": a.policy.coverage_days, "stale": [alert(i) for i in a.stale],
             "low": [alert(i) for i in a.low_coverage], "noSale": [alert(i) for i in a.no_sale]}
            for a in alerts
        ],
        "history": history(data, selected, result),
    }


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", type=Path)
    parser.add_argument("--saida", type=Path, required=True)
    arguments = parser.parse_args()
    output = arguments.saida.resolve()
    if arguments.base and output.is_relative_to(ROOT):
        raise SystemExit("O resultado de uma base existente não pode ser gravado no repositório.")
    output.mkdir(parents=True, exist_ok=True)
    if arguments.base:
        data = read_snapshot(arguments.base)
    else:
        # Sem a extensão .liarte: o repositório a ignora, para que uma base real nunca seja versionada.
        path = output / "sintetica-estoque.json.gz"
        write_snapshot(synthetic(), path)
        data = read_snapshot(path)
        with gzip.open(path) as stream:
            assert b"sintetica-" in stream.read(400)
    body = json.dumps([expected(data, item) for item in selections(data)], ensure_ascii=False, separators=(",", ":")) + "\n"
    (output / "esperado-estoque.json").write_text(body, encoding="utf-8", newline="\n")
    print(f"{len(data.balances)} saldos, {len(data.closings)} fechamentos, {len(data.sales)} vendas, {len(body)} bytes")


if __name__ == "__main__":
    main()
