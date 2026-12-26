"""Confere uma homologação do VNext com o motor do LIARTE Python, usando as respostas já guardadas.

Não acessa a rede. Uso:
    python tools/parity/homologacao_python.py --legado PASTA_DO_LIARTE --pasta PASTA_DA_HOMOLOGACAO
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys
import tempfile
from threading import Event

from referencia_python import FakeClient


def load(folder):
    """Reúne as linhas aceitas de cada base e a última publicação informada."""
    responses = folder / "respostas"
    rows, metadata = {"/general": {}, "/cities": {}}, None
    for line in (responses / "pedidos.jsonl").read_text(encoding="utf-8").splitlines():
        entry = json.loads(line)
        if entry["status"] != 200:
            continue
        data = json.loads((responses / entry["arquivo"]).read_text(encoding="utf-8")).get("data")
        if not data:
            continue  # Recusa informada com HTTP 200: não trouxe dados.
        if entry["corpo"] is None:
            metadata = data
        else:
            rows[entry["caminho"].split("?")[0]][json.loads(entry["corpo"])["period"]["from"]] = data["list"]
    merge = lambda parts: [row for start in sorted(parts) for row in parts[start]]
    return merge(rows["/general"]), merge(rows["/cities"]), metadata


def describe(result):
    totals, market = result.totals, result.procurement
    return {
        "registros": totals.records, "fob": str(totals.fob_cents), "valor": str(totals.value_cents), "kg": str(totals.kg),
        "meses": [[m.period, str(m.aggregate.records), str(m.aggregate.value_cents), str(m.aggregate.kg)] for m in market.months],
        "origens": sorted([o.name, str(o.aggregate.value_cents), str(o.aggregate.kg)] for o in market.origins),
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--legado", type=Path, required=True)
    parser.add_argument("--pasta", type=Path, required=True)
    arguments = parser.parse_args()
    sys.path.insert(0, str(arguments.legado / "src"))
    from liarte_core.comex_historical import HistoricalComexProvider
    from liarte_core.domain import Period, Selection

    expected = json.loads((arguments.pasta / "resultado.json").read_text(encoding="utf-8"))
    general, municipal, metadata = load(arguments.pasta)
    document = {
        "end": f"{metadata['year']}-{str(metadata['monthNumber']).zfill(2)}", "updated": metadata["updated"], "general": general, "municipal": municipal,
    }
    differences = []
    with tempfile.TemporaryDirectory() as directory:
        provider = HistoricalComexProvider(
            Path(directory), codes=expected.get("ncms") or [expected["ncm"]], client_factory=lambda *a, **k: FakeClient(document), sync_options={"first_month": expected["inicio"]})
        outcome = provider.synchronize(Event(), lambda *a: None, force=True)
        assert outcome["status"] == "updated", outcome
        for name, kind in (("geral", "general"), ("municipal", "municipal")):
            actual = describe(provider.query(Selection(Period(expected["inicio"], expected["fim"]), kind=kind), Event(), lambda *a: None))
            for key, value in actual.items():
                if value != expected["bases"][name][key]:
                    differences.append(f"{name}.{key}: Python {value!r}, VNext {expected['bases'][name][key]!r}")
        provider.close()
    print("\n".join(differences) if differences else "Python e VNext chegaram aos mesmos totais, meses e origens nas duas bases.")
    return 1 if differences else 0


if __name__ == "__main__":
    sys.exit(main())
