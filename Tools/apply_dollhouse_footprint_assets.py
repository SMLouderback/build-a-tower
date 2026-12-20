from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ROOMS_DIR = ROOT / "Assets/Resources/Rooms"
DOLLHOUSE_ART_CS = ROOT / "Assets/Scripts/Rendering/RoomDollhouseArt.cs"
TROPHY_CS = ROOT / "Assets/Scripts/Rendering/TrophyRoomDisplay.cs"
TROPHY_TYPE_ID = "service_trophy_room"
ATRIUM_TYPE_ID = "leisure_atrium"
DEFAULT_TABLE = ROOT / "Tools/dollhouse-footprint-table.json"

_ROOM_ID_RE = re.compile(r"^  id: (.+)$", re.M)
_LEAF_ENTRY_RE = re.compile(r'(\s*\["([^"]+)"\]\s*=\s*)"([^"]+)"')
_ATRIUM_MID_RE = re.compile(
    r'(const string AtriumMidLeaf = ")(atrium_\d+x\d+_mid)(";)'
)
_TROPHY_LEAF_RE = re.compile(
    r'(public const string ResourceLeaf = ")([^"]+)(";)'
)


def load_table(path: Path) -> list[dict]:
    return json.loads(path.read_text(encoding="utf-8"))


def _asset_for_type_id(type_id: str) -> Path | None:
    for path in sorted(ROOMS_DIR.glob("*.asset")):
        text = path.read_text(encoding="utf-8")
        m = _ROOM_ID_RE.search(text)
        if m and m.group(1).strip() == type_id:
            return path
    return None


def patch_room_asset(path: Path, row: dict) -> bool:
    text = path.read_text(encoding="utf-8")
    h = int(row["height"])
    new_w = int(row["newWidth"])
    cost = int(row["newCost"])
    occ = int(row["newOccupants"])
    want_size = f"size: {{x: {new_w}, y: {h}}}"
    want_cost = f"buildCost: {cost}"
    want_occ = f"maxOccupants: {occ}"
    new_text = text
    new_text = re.sub(r"size: \{x: \d+, y: \d+\}", want_size, new_text, count=1)
    new_text = re.sub(r"buildCost: \d+", want_cost, new_text, count=1)
    new_text = re.sub(r"maxOccupants: \d+", want_occ, new_text, count=1)
    if new_text == text:
        return False
    path.write_text(new_text, encoding="utf-8")
    return True


def atrium_mid_literal(width: int, height: int) -> str:
    return f"atrium_{width}x{height}_mid"


def patch_room_dollhouse_art(rows: list[dict]) -> tuple[bool, bool]:
    """Patch LeafByTypeId stems and AtriumMidLeaf. Returns (leaf_changed, atrium_changed)."""
    by_id = {r["typeId"]: r for r in rows}
    text = DOLLHOUSE_ART_CS.read_text(encoding="utf-8")
    leaf_changed = False
    atrium_changed = False

    def leaf_repl(match: re.Match[str]) -> str:
        nonlocal leaf_changed
        type_id = match.group(2)
        if type_id == TROPHY_TYPE_ID:
            return match.group(0)
        row = by_id.get(type_id)
        if not row:
            return match.group(0)
        new_stem = row.get("newStem") or row["oldStem"]
        if match.group(3) == new_stem:
            return match.group(0)
        leaf_changed = True
        return f'{match.group(1)}"{new_stem}"'

    text = _LEAF_ENTRY_RE.sub(leaf_repl, text)

    atrium = by_id.get(ATRIUM_TYPE_ID)
    if atrium:
        want_mid = atrium_mid_literal(int(atrium["newWidth"]), int(atrium["height"]))

        def atrium_repl(match: re.Match[str]) -> str:
            nonlocal atrium_changed
            if match.group(2) == want_mid:
                return match.group(0)
            atrium_changed = True
            return f"{match.group(1)}{want_mid}{match.group(3)}"

        text = _ATRIUM_MID_RE.sub(atrium_repl, text)

    if leaf_changed or atrium_changed:
        DOLLHOUSE_ART_CS.write_text(text, encoding="utf-8")
    return leaf_changed, atrium_changed


def patch_trophy_display(row: dict | None) -> bool:
    if not row:
        return False
    new_stem = row.get("newStem") or row["oldStem"]
    text = TROPHY_CS.read_text(encoding="utf-8")

    def repl(match: re.Match[str]) -> str:
        if match.group(2) == new_stem:
            return match.group(0)
        return f"{match.group(1)}{new_stem}{match.group(3)}"

    new_text = _TROPHY_LEAF_RE.sub(repl, text)
    if new_text == text:
        return False
    TROPHY_CS.write_text(new_text, encoding="utf-8")
    return True


def apply_all(rows: list[dict]) -> dict[str, object]:
    assets_patched: list[str] = []
    assets_unchanged: list[str] = []
    missing_assets: list[str] = []

    for row in rows:
        type_id = row["typeId"]
        asset = _asset_for_type_id(type_id)
        if asset is None:
            missing_assets.append(type_id)
            continue
        if patch_room_asset(asset, row):
            assets_patched.append(type_id)
        else:
            assets_unchanged.append(type_id)

    leaf_changed, atrium_changed = patch_room_dollhouse_art(rows)
    trophy_row = next((r for r in rows if r["typeId"] == TROPHY_TYPE_ID), None)
    trophy_changed = patch_trophy_display(trophy_row)

    return {
        "assets_patched": assets_patched,
        "assets_unchanged": assets_unchanged,
        "missing_assets": missing_assets,
        "leaf_by_type_id_changed": leaf_changed,
        "atrium_mid_leaf_changed": atrium_changed,
        "trophy_resource_leaf_changed": trophy_changed,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Patch RoomTypeSO and dollhouse stem maps from footprint table."
    )
    parser.add_argument(
        "--table",
        type=Path,
        default=DEFAULT_TABLE,
        help="Measurement table JSON",
    )
    args = parser.parse_args(argv)
    if not args.table.is_file():
        print(f"Table not found: {args.table}", file=sys.stderr)
        return 1
    rows = load_table(args.table)
    stats = apply_all(rows)
    print(
        f"Patched {len(stats['assets_patched'])} room assets, "
        f"{len(stats['assets_unchanged'])} already matched table",
        file=sys.stderr,
    )
    if stats["missing_assets"]:
        print(f"Missing assets: {stats['missing_assets']}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())