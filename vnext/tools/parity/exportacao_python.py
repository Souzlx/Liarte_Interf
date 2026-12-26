"""Referência e comparação das exportações, executando o LIARTE Python sem modificá-lo.

    python exportacao_python.py gerar --legado WORKTREE_29f9e036 --paridade ../../tests/fixtures/paridade [--excel ARQUIVO.xlsx]
    python exportacao_python.py comparar REFERENCIA.xlsx VNEXT.xlsx

"gerar" exporta as linhas sintéticas de linhas.json e grava exportacao-python.json, usado pelos testes.
"comparar" confere conteúdo, máscaras, cores, larguras, alturas, filtros e impressão de dois arquivos Excel.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys
import tempfile
from threading import Event

from openpyxl import load_workbook

PERIOD = ("2025-11", "2026-08")  # Setembro tem os volumes de 64 bits, que o Excel não representa.


def silent(*_):
    pass


def cell_text(value):
    return None if value is None else value if isinstance(value, str) else repr(value)


def generate(arguments):
    sys.path[:0] = [str(arguments.legado / "src"), str(Path(__file__).parent)]
    from liarte_core.comex_historical import HistoricalComexProvider
    from liarte_core.domain import Period, Selection
    from liarte_core.exports import ExportRequest, export_document, pdf_source
    from liarte_engine import comexstat_importacoes as engine
    from liarte_engine import pdf_importacoes as pdf
    from referencia_python import FakeClient

    document = json.loads((arguments.paridade / "linhas.json").read_text(encoding="utf-8"))
    codes = tuple(dict.fromkeys(pair.ncm for pair in engine.internal_product_ncms()))
    document["general"] = [row for row in document["general"] if row["coNcm"] in codes]
    headings = {code[:4] for code in codes}
    document["municipal"] = [row for row in document["municipal"] if row["headingCode"] in headings]
    period = Period(*PERIOD)
    whole = Selection(period)
    selections = {
        "tudo": whole,
        "filtros": Selection(period, ncm_values=("28112290", "39100019"), country_values=("Holanda", "China", "Taiwan"), state_values=("SP", "SC", "PR", "ND")),
        "urf": Selection(period, port_values=('ALF - PORTO "NOVO"', "0927800 - ITAJAI")),
        "busca": Selection(period, search="santos africa"),
    }
    with tempfile.TemporaryDirectory() as directory:
        folder = Path(directory)
        provider = HistoricalComexProvider(
            folder / "base", codes=codes, client_factory=lambda *a, **k: FakeClient(document), sync_options={"first_month": document["start"]})
        provider.synchronize(Event(), silent, force=True)
        provider.load(period, Event(), silent)
        snapshot = provider.snapshot
        excel = arguments.excel or folder / "referencia.xlsx"
        export_document(ExportRequest("excel", excel, snapshot, whole), Event(), silent, folder / "auditoria")
        export_document(ExportRequest("pdf", folder / "referencia.pdf", snapshot, whole), Event(), silent, folder / "auditoria")
        workbook = load_workbook(excel)
        sheets = [{"name": sheet.title, "rows": [[cell_text(value) for value in row] for row in sheet.iter_rows(values_only=True)]} for sheet in workbook]
        reports = []
        for name, selection in selections.items():
            rows = pdf.consolidate_pdf_rows((), pdf_source(ExportRequest("pdf", folder / "x.pdf", snapshot, selection), Event()))
            filters = {"ncm": selection.ncm_values, "country": selection.country_values, "state": selection.state_values, "urf": selection.port_values}
            reports.append({
                "name": name, "codes": selection.ncm_values, "countries": selection.country_values, "states": selection.state_values,
                "places": selection.port_values, "search": selection.search, "filters": pdf._filter_summary(filters),
                "rows": [[row["description"], row["state"], row["country"], row["urf"], pdf._format_pt(row["kg"], 3), pdf._format_pt(row["usd_per_kg"], 3)] for row in rows],
            })
        provider.close()
    labels = ["0817800 - PORTO DE SANTOS", "ALF - PORTO DE SANTOS", "IRF PORTO ALEGRE", "0817600 - AEROPORTO DE GUARULHOS", "1010100 - PORTO ALEGRE",
              "ITAJAI", "DRF - FOZ DO IGUACU", "0927800 – ITAJAI", "Aerop. Internacional", "SRRF", "9999", "PORTOBELO", "TERMINAL DO PORTO SECO"]
    names = [{"urf": label, "port": pdf.port_name(label), "airport": pdf.is_airport_urf(label)} for label in labels]
    compact = lambda value: json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    lines = ",\n".join(f'{{"name":{compact(sheet["name"])},"rows":[\n' + ",\n".join(compact(row) for row in sheet["rows"]) + "\n]}" for sheet in sheets)
    (arguments.paridade / "exportacao-python.json").write_text(
        '{"start":"%s","end":"%s","names":%s,\n"reports":[\n%s\n],\n"sheets":[\n%s\n]}\n' % (*PERIOD, compact(names), ",\n".join(map(compact, reports)), lines),
        encoding="utf-8", newline="\n")
    print({sheet["name"]: len(sheet["rows"]) - 1 for sheet in sheets}, {report["name"]: len(report["rows"]) for report in reports})


def same(left, right):
    if isinstance(left, (int, float)) and isinstance(right, (int, float)):
        return left == right or abs(left - right) <= 1e-14 * max(abs(left), abs(right))
    return left == right


def appearance(cell):
    """Máscara em célula vazia não aparece, fonte sem nome é a padrão da pasta e texto já se alinha à
    esquerda: nenhum desses casos é diferença."""
    return (cell.number_format if cell.value is not None else None, cell.fill.fill_type, cell.fill.fgColor.rgb[-6:] if cell.fill.fill_type else None, cell.font.b, cell.font.name or "Calibri", cell.font.sz or 11,
            cell.border.left.style, cell.border.left.color.rgb[-6:], None if cell.alignment.horizontal == "left" else cell.alignment.horizontal, cell.alignment.vertical, bool(cell.alignment.wrap_text))


def layout(sheet, columns):
    return {
        "cor": sheet.sheet_properties.tabColor.rgb[-6:], "congelado": sheet.freeze_panes, "filtro": sheet.auto_filter.ref, "grade": sheet.sheet_view.showGridLines,
        "zoom": sheet.sheet_view.zoomScale, "titulos": sheet.print_title_rows, "orientacao": sheet.page_setup.orientation, "papel": int(sheet.page_setup.paperSize),
        "ajuste": (sheet.sheet_properties.pageSetUpPr.fitToPage, int(sheet.page_setup.fitToWidth), int(sheet.page_setup.fitToHeight)),
        # A largura do mês varia com o conteúdo no Python e é fixa no VNext.
        "larguras": [sheet.column_dimensions[letter].width for letter in columns if sheet[letter + "1"].value != "Mês"],
    }


def compare(reference, candidate):
    left, right = load_workbook(reference), load_workbook(candidate)
    problems, cells = [], 0
    if left.sheetnames != right.sheetnames:
        problems.append(f"abas: {left.sheetnames} x {right.sheetnames}")
    for name in left.sheetnames:
        a, b = left[name], right[name]
        columns = [cell.column_letter for cell in a[1]]
        for key, value in layout(a, columns).items():
            if value != layout(b, columns)[key]:
                problems.append(f"{name}, {key}: {value} x {layout(b, columns)[key]}")
        if a.dimensions != b.dimensions:
            problems.append(f"{name}: {a.dimensions} x {b.dimensions}")
            continue
        for row_a, row_b in zip(a.iter_rows(), b.iter_rows(), strict=True):
            number = row_a[0].row
            if number > 1 and a.row_dimensions[number].height != b.row_dimensions[number].height:
                problems.append(f"{name}, altura {number}: {a.row_dimensions[number].height} x {b.row_dimensions[number].height}")
            for cell_a, cell_b in zip(row_a, row_b, strict=True):
                cells += 1
                if not same(cell_a.value, cell_b.value):
                    problems.append(f"{name}!{cell_a.coordinate}: {cell_a.value!r} x {cell_b.value!r}")
                elif appearance(cell_a) != appearance(cell_b):
                    problems.append(f"{name}!{cell_a.coordinate} aparência: {appearance(cell_a)} x {appearance(cell_b)}")
    print(f"{cells} células comparadas em {len(left.sheetnames)} abas; {len(problems)} diferenças")
    print("\n".join(problems[:40]))
    return 1 if problems else 0


def main():
    parser = argparse.ArgumentParser()
    commands = parser.add_subparsers(dest="command", required=True)
    creating = commands.add_parser("gerar")
    creating.add_argument("--legado", type=Path, required=True)
    creating.add_argument("--paridade", type=Path, required=True)
    creating.add_argument("--excel", type=Path)
    comparing = commands.add_parser("comparar")
    comparing.add_argument("reference", type=Path)
    comparing.add_argument("candidate", type=Path)
    arguments = parser.parse_args()
    sys.exit(compare(arguments.reference, arguments.candidate) if arguments.command == "comparar" else generate(arguments))


if __name__ == "__main__":
    main()
