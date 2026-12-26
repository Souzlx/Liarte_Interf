"""Mede a referência Python nos mesmos recortes de `LIARTE.Tools medir`.

Uso: python desempenho_python.py --legado WORKTREE_29f9e036 --linhas LINHAS.jsonl [--repeticoes 5]
As linhas vêm de `LIARTE.Tools exportar`. Não acessa a rede nem altera a referência.
"""

from __future__ import annotations

import argparse
import ctypes
from ctypes import wintypes
import json
from pathlib import Path
from statistics import median
import sys
import tempfile
from threading import Event
import time

START, END, UPDATED = "2023-01", "2026-09", "2026-10-06"


class Counters(ctypes.Structure):
    _fields_ = [("cb", wintypes.DWORD), ("faults", wintypes.DWORD)] + [
        (name, ctypes.c_size_t) for name in ("peak", "working", "a", "b", "c", "d", "pagefile", "peak_pagefile")]


def peak_megabytes():
    counters = Counters()
    counters.cb = ctypes.sizeof(counters)
    kernel = ctypes.WinDLL("kernel32")
    kernel.GetCurrentProcess.restype = wintypes.HANDLE
    kernel.K32GetProcessMemoryInfo.argtypes = (wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD)
    kernel.K32GetProcessMemoryInfo(kernel.GetCurrentProcess(), ctypes.byref(counters), counters.cb)
    return round(counters.peak / 1048576, 1)


class FakeClient:
    cancel_check = None

    def __init__(self, path):
        self.path = path

    def close(self):
        pass

    def latest_published_period(self):
        return END, UPDATED

    def request_json(self, method, path, body=None):
        return {"data": {"year": END[:4], "monthNumber": END[5:], "updated": UPDATED}}

    def _rows(self, key, start, end):
        with self.path.open(encoding="utf-8") as lines:
            for line in lines:
                if key in line:
                    row = json.loads(line)
                    if start <= f"{row['year']}-{row['monthNumber']}" <= end:
                        yield row

    def query_imports(self, codes, start, end):
        return list(self._rows('"coNcm"', start, end))

    def query_municipal_imports(self, codes, start, end):
        return list(self._rows('"headingCode"', start, end))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--legado", type=Path, required=True)
    parser.add_argument("--linhas", type=Path, required=True)
    parser.add_argument("--repeticoes", type=int, default=5)
    arguments = parser.parse_args()
    sys.path.insert(0, str(arguments.legado / "src"))
    from liarte_core.comex_historical import HistoricalComexProvider
    from liarte_core.domain import Period, Selection
    from liarte_core.query import DatasetQuery

    year, whole = Period("2025-10", END), Period(START, END)
    scenarios = (
        ("12 meses, sem filtro", Selection(year, page_size=50)),
        ("Todo o período, sem filtro", Selection(whole, page_size=50)),
        ("12 meses, 1 NCM e 2 origens", Selection(year, page_size=50, ncm_values=("29161220",), country_values=("País 03", "País 17"))),
        ("Todo o período, CIF/kg decrescente", Selection(whole, page_size=50, sort_column=11, descending=True)),
        ('Todo o período, busca "porto 07 sp"', Selection(whole, page_size=50, search="porto 07 sp")),
        ("Todo o período, página 500", Selection(whole, page_size=50, page=500)),
    )

    def timed(action):
        started = time.perf_counter()
        value = action()
        return (time.perf_counter() - started) * 1000, value

    def nothing(*_):
        pass

    with tempfile.TemporaryDirectory() as directory:
        def provider():
            return HistoricalComexProvider(
                Path(directory), client_factory=lambda *a, **k: FakeClient(arguments.linhas), sync_options={"first_month": START})

        first = provider()
        seed, outcome = timed(lambda: first.synchronize(Event(), nothing, force=True))
        assert outcome["status"] == "updated", outcome
        first.close()
        size = sum(item.stat().st_size for item in Path(directory).glob("historico_comex.sqlite3*")) / 1048576
        print(f"carga concluída em {seed / 1000:.1f} s", file=sys.stderr, flush=True)
        results, loaded = [], {}
        for name, selection in scenarios:
            opening = []
            if selection.period not in loaded:
                # Provedor novo: lê o SQLite, confere e converte todas as linhas do período.
                for _ in range(min(3, arguments.repeticoes)):
                    current = provider()
                    opening.append(timed(lambda: current.query(selection, Event(), nothing))[0])
                loaded[selection.period] = current
            current = loaded[selection.period]
            result = current.query(selection, Event(), nothing)
            # Período já em memória, recorte ainda não calculado.
            scoped = []
            for _ in range(arguments.repeticoes):
                rows = current._general._rows
                current._general = DatasetQuery()
                current._general._rows = rows
                scoped.append(timed(lambda: current.query(selection, Event(), nothing))[0])
            repeated = [timed(lambda: current.query(selection, Event(), nothing))[0] for _ in range(arguments.repeticoes)]
            results.append({
                "scenario": name, "openingMedian": round(median(opening), 1) if opening else None, "inMemoryMedian": round(median(scoped), 1),
                "repeatMedian": round(median(repeated), 1), "records": result.totals.records,
                "valueCents": str(result.totals.value_cents), "matches": result.table_count,
            })
            print(json.dumps(results[-1], ensure_ascii=False), file=sys.stderr, flush=True)
        print(json.dumps({
            "python": sys.version.split()[0], "seedSeconds": round(seed / 1000, 1), "fileMegabytes": round(size, 1),
            "peakMegabytes": peak_megabytes(), "repetitions": arguments.repeticoes, "results": results}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    main()
