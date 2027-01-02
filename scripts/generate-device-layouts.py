#!/usr/bin/env python3
"""Generate src/EdgeProfileEditor.Web/wwwroot/data/device-layouts.json
from official Garmin Connect IQ device descriptors in garmindevices/.
"""
from __future__ import annotations

import glob
import json
import os
import re
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
GARMIN_DEVICES_DIR = REPO_ROOT / "garmindevices"
OUTPUT_PATH = REPO_ROOT / "src" / "EdgeProfileEditor.Web" / "wwwroot" / "data" / "device-layouts.json"

DEVICE_META: dict[str, tuple[str, str, int, list[int]]] = {
    # deviceId: (generation, group, sortOrder, fitProductIds from Garmin Profile.xlsx)
    "edge830":           ("x30", "Edge x30",         10, [3122, 3350]),
    "edge530":           ("x30", "Edge x30",         11, [3121, 3349]),
    "edge1030plus":      ("x30", "Edge x30",         12, [3570, 3812]),
    "edge1030":          ("x30", "Edge x30",         13, [2713, 2924]),
    "edge1030bontrager": ("x30", "Edge x30",         14, [3095]),
    "edge840":           ("x40", "Edge x40",         20, [4062]),
    "edge540":           ("x40", "Edge x40",         21, [4061]),
    "edge1040":          ("x40", "Edge x40",         22, [3843, 4305]),
    "edge1050":          ("x50", "Edge x50 / x60",   30, [4440]),
    "edge1060":          ("x50", "Edge x50 / x60",   31, [4962]),
    "edge850":           ("x50", "Edge x50 / x60",   32, [4634]),
    "edge550":           ("x50", "Edge x50 / x60",   33, [4633]),
    "edge520plus":       ("x30", "Legacy & Compact", 40, [3112, 3142]),
    "edge820":           ("x30", "Legacy & Compact", 41, [2530, 2531, 2599, 2600, 2628, 2629, 2630]),
    "edge_1000":         ("x30", "Legacy & Compact", 42, [1836, 2052, 2053, 2070, 2100, 2204, 2274]),
    "edge_520":          ("x30", "Legacy & Compact", 43, [2067, 2260, 2261]),
    "edge130plus":       ("x30", "Legacy & Compact", 44, [3558, 3813]),
    "edge130":           ("x30", "Legacy & Compact", 45, [2909, 3092]),
}


def slugify_layout(name: str, field_count: int, variant_index: int) -> str:
    m = re.match(r"^\s*(\d+)\s*Fields?\s*([A-Za-z])?\s*$", name, re.IGNORECASE)
    if m:
        num = int(m.group(1))
        suffix = m.group(2)
        if suffix:
            return f"{num}-field-{suffix.lower()}"
        return f"{num}-field"
    clean = re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-")
    return clean or f"{field_count}-field-{variant_index}"


def compute_grid_rows(row_heights: list[int]) -> str:
    if not row_heights:
        return "1fr"
    min_h = max(min(row_heights), 1)
    ratios = [h / min_h for h in row_heights]
    if all(abs(r - 1.0) <= 0.15 for r in ratios):
        return " ".join("1fr" for _ in row_heights)
    rounded = [max(1, round(r)) for r in ratios]
    if all(abs(r - rn) <= 0.18 for r, rn in zip(ratios, rounded)):
        return " ".join(f"{rn}fr" for rn in rounded)
    return " ".join(f"{max(1, h)}fr" for h in row_heights)


def build_device_entry(dev_dir: Path) -> dict | None:
    sim_path = dev_dir / "simulator.json"
    comp_path = dev_dir / "compiler.json"
    if not sim_path.exists() or not comp_path.exists():
        return None

    dev_id = dev_dir.name
    sim = json.loads(sim_path.read_text(encoding="utf-8"))
    comp = json.loads(comp_path.read_text(encoding="utf-8"))

    disp = sim.get("display", {})
    loc = disp.get("location", {})
    screen_w = int(loc.get("width", 246))
    screen_h = int(loc.get("height", 322))
    is_touch = bool(disp.get("isTouch", False))
    display_name = comp.get("displayName", dev_id).replace("®", "").strip()

    gen, group, sort_order, product_ids = DEVICE_META.get(
        dev_id, ("x30", "Other", 99, [])
    )

    df_list: list[dict] = []
    for lay in sim.get("layouts", []):
        dfs = lay.get("datafields", {})
        candidates = dfs.get("datafields", []) if isinstance(dfs, dict) else dfs
        if candidates and isinstance(candidates[0], dict):
            df_list = candidates
            break

    templates: list[dict] = []
    variant_counts: dict[int, int] = {}
    seen_ids: set[str] = set()
    seen_geometries: set[tuple] = set()

    for df in df_list:
        fields = df.get("fields", [])
        if not fields:
            continue

        # Group fields into rows by y (within 2px tolerance)
        rows_map: list[tuple[int, list[dict]]] = []
        for f in fields:
            fl = f.get("location", f)
            y = int(fl.get("y", 0))
            placed = False
            for idx, (ry, rfields) in enumerate(rows_map):
                if abs(y - ry) <= 2:
                    rfields.append(f)
                    placed = True
                    break
            if not placed:
                rows_map.append((y, [f]))

        rows_map.sort(key=lambda pair: pair[0])
        for _, rfields in rows_map:
            rfields.sort(key=lambda f: int(f.get("location", f).get("x", 0)))

        row_heights = [
            max(int(f.get("location", f).get("height", 1)) for f in rfields)
            for _, rfields in rows_map
        ]
        min_row_h = max(min(row_heights), 1)
        max_cols = max(len(rfields) for _, rfields in rows_map)
        grid_columns = "1fr 1fr" if max_cols >= 2 else "1fr"
        grid_rows = compute_grid_rows(row_heights)

        # Deduplicate exact identical geometry (e.g. edge1040 SDK bug where "6 Fields C" duplicates "7 Fields B")
        geom_sig = (
            len(fields),
            grid_columns,
            grid_rows,
            tuple(len(rfields) for _, rfields in rows_map),
        )
        if geom_sig in seen_geometries:
            continue
        seen_geometries.add(geom_sig)

        field_count = len(fields)
        fit_layout_code = variant_counts.get(field_count, 0)
        variant_counts[field_count] = fit_layout_code + 1

        raw_name = df.get("name", f"{field_count} Fields")
        template_id = slugify_layout(raw_name, field_count, fit_layout_code)
        if template_id in seen_ids:
            template_id = f"{template_id}-{fit_layout_code}"
        seen_ids.add(template_id)

        slots: list[dict] = []
        slot_index = 0
        for row_idx, (_, rfields) in enumerate(rows_map):
            rh = row_heights[row_idx]
            is_tall_row = (rh / min_row_h) >= 1.6
            for f in rfields:
                fl = f.get("location", f)
                fw = int(fl.get("width", screen_w))
                is_full = fw >= int(screen_w * 0.75)
                data_font = (f.get("data") or {}).get("font", "")
                is_hero = is_tall_row or (
                    is_full and data_font in {"numberHot", "numberThaiHot"} and field_count <= 4
                )
                slot: dict = {
                    "slotIndex": slot_index,
                    "size": "full" if is_full else "half",
                }
                if max_cols >= 2 and len(rfields) == 1:
                    slot["gridColumn"] = "1 / span 2"
                if is_hero:
                    slot["isHero"] = True
                slots.append(slot)
                slot_index += 1

        templates.append(
            {
                "templateId": template_id,
                "name": raw_name,
                "category": "data",
                "fitLayoutCode": fit_layout_code,
                "fitFieldCount": field_count,
                "gridColumns": grid_columns,
                "gridRows": grid_rows,
                "slots": slots,
            }
        )

    return {
        "deviceId": dev_id,
        "displayName": display_name,
        "generation": gen,
        "group": group,
        "sortOrder": sort_order,
        "screenWidth": screen_w,
        "screenHeight": screen_h,
        "isTouch": is_touch,
        "fitProductIds": product_ids,
        "templates": templates,
    }


def main() -> None:
    entries: list[dict] = []
    for sim_file in sorted(glob.glob(str(GARMIN_DEVICES_DIR / "*" / "simulator.json"))):
        entry = build_device_entry(Path(sim_file).parent)
        if entry is not None:
            entries.append(entry)

    entries.sort(key=lambda e: (e["sortOrder"], e["displayName"]))
    for e in entries:
        e.pop("sortOrder", None)

    OUTPUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT_PATH.write_text(json.dumps(entries, indent=2) + "\n", encoding="utf-8")
    print(f"Generated {OUTPUT_PATH} with {len(entries)} devices.")
    for e in entries:
        print(f"  - {e['deviceId']:18s} ({e['generation']}, {e['screenWidth']}x{e['screenHeight']}): {len(e['templates'])} layouts")


if __name__ == "__main__":
    main()
