"""Resize mid→penthouse condo footprints to match Google strip AR (~8×1)."""
from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ROOMS = ROOT / "Assets" / "Resources" / "Rooms"
DOLL = ROOT / "Assets" / "Resources" / "Art" / "Dollhouse"

# asset → (width, buildCost, baseIncome) — costs scaled from prior bake at new cells
UPDATES = {
    "CondoMidStandard.asset": (8, 155000, 294000),
    "CondoMidLoft.asset": (8, 162000, 309000),
    "CondoMidFamily.asset": (8, 155000, 294000),
    "CondoUpperStandard.asset": (8, 209000, 397000),
    "CondoUpperCorner.asset": (8, 213000, 404000),
    "CondoUpperPenthouse.asset": (8, 232000, 441000),
}

OLD_STEMS = [
    "mid_condo_9x1",
    "loft_condo_10x1",
    "upper_condo_10x1",
    "family_condo_12x1",
    "corner_condo_12x1",
    "penthouse_14x1",
]


def patch_assets() -> None:
    for name, (w, build, sale) in UPDATES.items():
        p = ROOMS / name
        text = p.read_text(encoding="utf-8")
        text2 = re.sub(r"size: \{x: \d+, y: 1\}", f"size: {{x: {w}, y: 1}}", text, count=1)
        text2 = re.sub(r"buildCost: \d+", f"buildCost: {build}", text2, count=1)
        text2 = re.sub(r"baseIncome: \d+", f"baseIncome: {sale}", text2, count=1)
        if text2 == text:
            raise SystemExit(f"no change for {name}")
        p.write_text(text2, encoding="utf-8")
        print(f"asset {name} -> {w}x1 build={build} sale={sale}")


def delete_old_leaves() -> None:
    suffixes = ("", "_ext", "_L", "_R", "_int")
    exts = (".png", ".bytes")
    for stem in OLD_STEMS:
        for suf in suffixes:
            for ext in exts:
                p = DOLL / f"{stem}{suf}{ext}"
                if p.exists():
                    p.unlink()
                    print(f"removed {p.name}")


if __name__ == "__main__":
    patch_assets()
    delete_old_leaves()
