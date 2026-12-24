"""Частини сайту, які беруться просто з репозиторію, щоб не застаріти.

`<!-- routes -->` — таблиця маршрутів і прав із RouteAccess.tsv (її звіряє з сервером тест RouteAccessTests).
`<!-- er -->` — діаграми таблиць із docs/er-diagram.md.
"""

from itertools import groupby
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def _routes() -> str:
    source = ROOT / "tests/ToolSnap.IntegrationTests/Http/RouteAccess.tsv"
    rows = [line.split("\t") for line in source.read_text("utf-8").splitlines() if line.strip()]
    parts = [f"Усього маршрутів: **{len(rows)}**.\n"]
    for section, items in groupby(rows, key=lambda row: row[1].split("/")[0]):
        parts.append(f"### {section}\n\n| Метод | Маршрут | Хто |\n|---|---|---|")
        parts.extend(f"| {method} | `/{path}` | {who} |" for method, path, who in items)
        parts.append("")
    return "\n".join(parts)


def _er() -> str:
    text = (ROOT / "docs/er-diagram.md").read_text("utf-8")
    return text[text.index("\n## ") :].replace("\n## ", "\n### ")


def on_page_markdown(markdown: str, **_) -> str:
    for marker, build in (("<!-- routes -->", _routes), ("<!-- er -->", _er)):
        if marker in markdown:
            markdown = markdown.replace(marker, build())
    return markdown
