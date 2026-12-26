#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""亿万娃娃屋 · 配表工坊 本地服务器（仅 Python 标准库，离线可用）。

提供：
  * http://127.0.0.1:8766/ 的静态页面（index.html / editor.css / editor.js / config-core.js）；
  * GET  /api/data  读取并拼接三份运行时数据：物品表（catalog.json）、强化/道具表（game-config.json）、本地化表（localization.json）；
  * POST /api/save  一次性提交三张表；全部校验通过才原子写入三份文件，成功后回读磁盘并返回摘要；
  * GET  /api/health 健康检查。

数据文件（默认指向工程，可用 --root 或 --catalog/--config/--localization 覆盖）：
  Assets/Resources/Catalog/catalog.json
  Assets/Resources/Config/game-config.json
  Assets/Resources/Config/localization.json

测试/验证务必用 --root 指向临时工程副本，避免改动真实数据：
  python tools/config-editor/serve.py --root D:/tmp/project-copy --port 8767

默认只监听 127.0.0.1。
"""
from __future__ import annotations

import argparse
import importlib.util
import json
import math
import os
import re
import sys
import tempfile
import threading
import time
from datetime import datetime
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlparse

HERE = Path(__file__).resolve().parent
PROJECT_ROOT = HERE.parent.parent

REL_CATALOG = Path("Assets/Resources/Catalog/catalog.json")
REL_CONFIG = Path("Assets/Resources/Config/game-config.json")
REL_LOCALIZATION = Path("Assets/Resources/Config/localization.json")
DEFAULT_MANIFEST = HERE / "builtin-keys.json"
DEFAULT_PORT = 8766
MAX_BODY = 4 * 1024 * 1024  # 4MB

ITEM_COUNT = 48
RARITIES = (3, 4, 5, 6)
ITEM_FIELDS = ["id", "rarity", "name", "category", "basePrice", "desc", "glyph", "accent", "sub"]
UPGRADE_IDS = ["clawSize", "valueMult", "clawGrip", "luck", "clawSpeed", "critSell"]
CONSUMABLE_IDS = ["fever_charm", "gold_bless"]
UPGRADE_FIELDS = ["id", "name", "tag", "desc", "maxLevel", "baseCost", "costScale", "step"]
CONSUMABLE_FIELDS = ["id", "name", "tag", "desc", "baseCost"]
HEX_COLOR_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")
NUM_RE = re.compile(r"^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$")
MAX_SAFE_INT = 9007199254740991
TABLE_LABELS = {"items": "物品表", "upgrades": "强化表", "consumables": "道具表"}


# ===================== 基础类型 =====================

def to_text(value) -> str:
    if value is None:
        return ""
    if isinstance(value, bool):
        return "true" if value else "false"
    if isinstance(value, float) and value.is_integer():
        return str(int(value))
    return str(value)


def is_blank(value) -> bool:
    return to_text(value).strip() == ""


def to_number(value):
    """与 config-core.js 的 toNumber 对齐：有限 number；否则 None。"""
    if isinstance(value, bool):
        return None
    if isinstance(value, (int, float)):
        try:
            f = float(value)
        except (OverflowError, ValueError):
            return None
        return f if math.isfinite(f) else None
    if isinstance(value, str):
        s = value.strip()
        if not s or not NUM_RE.match(s):
            return None
        try:
            f = float(s)
        except (ValueError, OverflowError):
            return None
        return f if math.isfinite(f) else None
    return None


def to_int(value):
    """与 config-core.js 的 toInt 对齐：安全整数；否则 None。"""
    if isinstance(value, bool):
        return None
    if isinstance(value, int):
        return value if abs(value) <= MAX_SAFE_INT else None
    f = to_number(value)
    if f is None or not f.is_integer() or abs(f) > MAX_SAFE_INT:
        return None
    return int(f)


def now_iso() -> str:
    return datetime.now().astimezone().isoformat(timespec="seconds")


def err(table, index, field, message):
    return {"table": table, "index": index, "field": field, "message": message}


# ===================== 规范化 =====================

def normalize_item(raw) -> dict:
    raw = raw if isinstance(raw, dict) else {}
    return {
        "id": to_text(raw.get("id")),
        "rarity": to_int(raw.get("rarity")),
        "name": to_text(raw.get("name")),
        "category": to_text(raw.get("category")),
        "basePrice": to_int(raw.get("basePrice")),
        "desc": to_text(raw.get("desc")),
        "glyph": to_text(raw.get("glyph")),
        "accent": to_text(raw.get("accent")).upper(),
        "sub": to_text(raw.get("sub")).upper(),
    }


def normalize_upgrade(raw) -> dict:
    raw = raw if isinstance(raw, dict) else {}
    return {
        "id": to_text(raw.get("id")),
        "name": to_text(raw.get("name")),
        "tag": to_text(raw.get("tag")),
        "desc": to_text(raw.get("desc")),
        "maxLevel": to_int(raw.get("maxLevel")),
        "baseCost": to_int(raw.get("baseCost")),
        "costScale": to_number(raw.get("costScale")),
        "step": to_number(raw.get("step")),
    }


def normalize_consumable(raw) -> dict:
    raw = raw if isinstance(raw, dict) else {}
    return {
        "id": to_text(raw.get("id")),
        "name": to_text(raw.get("name")),
        "tag": to_text(raw.get("tag")),
        "desc": to_text(raw.get("desc")),
        "baseCost": to_int(raw.get("baseCost")),
    }


def _json_key(zh: str) -> str:
    """与 JS JSON.stringify(zh) 的常见表现一致：带双引号、不转义中文。"""
    return json.dumps(zh, ensure_ascii=False)


# ===================== 校验 + 合并 + 序列化 =====================

def prepare_save(payload, old, builtin_keys):
    """校验整个提交负载；全部通过时构造三份规范 JSON 文本。

    参数：
      payload: 工作区负载 {catalog:{items}, config:{upgrades,consumables}, localization:{entries}}
               表行可选带 nameEn/categoryEn/descEn（nameEn/descEn）；缺省时从 localization 对应 zh 取英文。
      old: {"table_zh": [旧表中文...], "loc_keys": [旧 localization zh...]}（磁盘旧状态，用于内置键保护与改名迁移）
      builtin_keys: 代码精确词条清单（内置键）。
    返回：{"errors": [...], "files": {...}, ...}；errors 非空时 files 为空（调用方绝不写盘）。
    """
    errors: list[dict] = []
    if not isinstance(payload, dict):
        return {"errors": [err(None, None, None, "请求体必须为 JSON 对象")], "files": None}

    loc_section = payload.get("localization")
    loc_raw = loc_section.get("entries") if isinstance(loc_section, dict) else None
    if not isinstance(loc_raw, list):
        errors.append(err("localization", None, None, "localization 必须包含 entries 数组"))
        loc_raw = []

    # ---------- 本地化表（先解析，供表文本回退英文） ----------
    loc_entries: list[dict] = []
    loc_map: dict[str, str] = {}
    loc_seen: dict[str, int] = {}
    for i, raw in enumerate(loc_raw):
        if not isinstance(raw, dict):
            errors.append(err("localization", i, None, f"本地化表第 {i + 1} 行不是对象"))
            continue
        zh = to_text(raw.get("zh"))
        en = to_text(raw.get("en"))
        loc_entries.append({"zh": zh, "en": en})
        label = f"本地化表第 {i + 1} 行"
        if zh.strip() == "":
            errors.append(err("localization", i, "zh", label + "：中文原文不能为空"))
        if en.strip() == "":
            errors.append(err("localization", i, "en", label + "：English 不能为空"))
        if zh.strip() != "":
            if zh in loc_seen:
                errors.append(err(
                    "localization", i, "zh",
                    f"中文原文重复：{_json_key(zh)}（本地化表第 {loc_seen[zh] + 1} 行与第 {i + 1} 行）",
                ))
            else:
                loc_seen[zh] = i
                loc_map[zh] = en

    bindings: list[dict] = []

    def bind_en(table, i, raw, key, zh, en_field, en_label, label):
        """解析行内 English 字段；缺省时回退到 localization 的 zh→en。"""
        if key in raw and raw[key] is not None:
            en = to_text(raw[key])
            if en.strip() == "":
                errors.append(err(table, i, en_field, f"{label}：English {en_label} 不能为空"))
        else:
            en = to_text(loc_map.get(zh, "")) if zh.strip() != "" else ""
            if zh.strip() != "":
                if zh not in loc_map:
                    errors.append(err(
                        table, i, en_field,
                        f"{label}：缺少 English {en_label}（本地化表中没有中文「{zh}」的词条）",
                    ))
                elif en.strip() == "":
                    errors.append(err(
                        table, i, en_field,
                        f"{label}：English {en_label} 不能为空（本地化表「{zh}」的英文为空）",
                    ))
        bindings.append({
            "table": table, "index": i, "enField": en_field,
            "zh": zh, "en": en, "label": label,
        })

    # ---------- 物品表 ----------
    catalog = payload.get("catalog")
    items_raw = catalog.get("items") if isinstance(catalog, dict) else None
    if not isinstance(items_raw, list):
        errors.append(err("items", None, None, "catalog 必须包含 items 数组"))
        items_raw = []
    if len(items_raw) != ITEM_COUNT:
        errors.append(err("items", None, None, f"物品表必须恰好 {ITEM_COUNT} 条，当前 {len(items_raw)} 条"))

    seen_item_ids: dict[str, int] = {}
    bands = {r: {"min": None, "max": None, "minIndex": -1, "maxIndex": -1, "count": 0} for r in RARITIES}
    items_norm: list[dict] = []
    for i, raw in enumerate(items_raw):
        if not isinstance(raw, dict):
            errors.append(err("items", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        it = normalize_item(raw)
        items_norm.append(it)
        id_trim = it["id"].strip()
        label = f"第 {i + 1} 行" + (f"（{id_trim}）" if id_trim else "")

        if not id_trim:
            errors.append(err("items", i, "id", label + "：缺少 id"))
        elif id_trim in seen_item_ids:
            errors.append(err(
                "items", i, "id",
                f"id 重复：{id_trim}（第 {seen_item_ids[id_trim] + 1} 行与第 {i + 1} 行）",
            ))
        else:
            seen_item_ids[id_trim] = i

        if is_blank(it["name"]):
            errors.append(err("items", i, "name", label + "：中文名不能为空"))
        if is_blank(it["category"]):
            errors.append(err("items", i, "category", label + "：类别中文不能为空"))
        if is_blank(it["desc"]):
            errors.append(err("items", i, "desc", label + "：中文描述不能为空"))
        if is_blank(it["glyph"]):
            errors.append(err("items", i, "glyph", label + "：glyph 不能为空"))

        rarity = it["rarity"]
        price = it["basePrice"]
        if rarity not in RARITIES:
            errors.append(err("items", i, "rarity", label + "：星级必须为 3–6 的整数"))
        if price is None or price <= 0:
            errors.append(err("items", i, "basePrice", label + "：固定价值 basePrice 必须为正整数"))
        if not HEX_COLOR_RE.match(it["accent"]):
            errors.append(err("items", i, "accent", label + "：accent 必须为 #RRGGBB 颜色"))
        if not HEX_COLOR_RE.match(it["sub"]):
            errors.append(err("items", i, "sub", label + "：sub 必须为 #RRGGBB 颜色"))

        if rarity in RARITIES and price is not None and price > 0:
            b = bands[rarity]
            b["count"] += 1
            if b["min"] is None or price < b["min"]:
                b["min"] = price
                b["minIndex"] = i
            if b["max"] is None or price > b["max"]:
                b["max"] = price
                b["maxIndex"] = i

        bind_en("items", i, raw, "nameEn", it["name"], "nameEn", "name", label)
        bind_en("items", i, raw, "categoryEn", it["category"], "categoryEn", "category", label)
        bind_en("items", i, raw, "descEn", it["desc"], "descEn", "description", label)

    for r in RARITIES:
        if bands[r]["count"] == 0:
            errors.append(err("items", None, None, f"{r}★ 没有任何物品（每个星级至少 1 件）"))
        elif r < 6 and bands[r + 1]["count"] > 0 and bands[r]["max"] >= bands[r + 1]["min"]:
            errors.append(err(
                "items", bands[r]["maxIndex"], "basePrice",
                f"价格带重叠：{r}★ 上限 {bands[r]['max']} 不低于 {r + 1}★ 下限 {bands[r + 1]['min']}",
            ))

    # ---------- 强化表 ----------
    config = payload.get("config")
    up_raw = config.get("upgrades") if isinstance(config, dict) else None
    if not isinstance(up_raw, list):
        errors.append(err("upgrades", None, None, "config 必须包含 upgrades 数组"))
        up_raw = []
    if len(up_raw) != len(UPGRADE_IDS):
        errors.append(err("upgrades", None, None, f"强化表必须恰好 {len(UPGRADE_IDS)} 条，当前 {len(up_raw)} 条"))

    seen_up_ids: dict[str, int] = {}
    ups_norm: list[dict] = []
    for i, raw in enumerate(up_raw):
        if not isinstance(raw, dict):
            errors.append(err("upgrades", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        u = normalize_upgrade(raw)
        ups_norm.append(u)
        uid = u["id"]
        label = f"第 {i + 1} 行" + (f"（{uid}）" if uid else "")

        if uid == "":
            errors.append(err("upgrades", i, "id", label + "：缺少 id"))
        elif uid not in UPGRADE_IDS:
            errors.append(err("upgrades", i, "id", f"{label}：不可新增 id「{uid}」（只允许六项强化）"))
        elif uid in seen_up_ids:
            errors.append(err(
                "upgrades", i, "id",
                f"强化表 id 重复：{uid}（第 {seen_up_ids[uid] + 1} 行与第 {i + 1} 行）",
            ))
        else:
            seen_up_ids[uid] = i

        if is_blank(u["name"]):
            errors.append(err("upgrades", i, "name", label + "：中文名不能为空"))
        if is_blank(u["tag"]):
            errors.append(err("upgrades", i, "tag", label + "：tag 不能为空"))
        if is_blank(u["desc"]):
            errors.append(err("upgrades", i, "desc", label + "：中文描述不能为空"))

        ml = u["maxLevel"]
        if ml is None or ml < 1 or ml > 99:
            errors.append(err("upgrades", i, "maxLevel", label + "：最大等级 maxLevel 必须为 1–99 的整数"))
        bc = u["baseCost"]
        if bc is None or bc <= 0:
            errors.append(err("upgrades", i, "baseCost", label + "：初始成本 baseCost 必须为正整数"))
        cs = u["costScale"]
        if cs is None or cs < 1 or cs > 3:
            errors.append(err("upgrades", i, "costScale", label + "：成本倍率 costScale 必须在 1–3 之间"))
        st = u["step"]
        if st is None or st <= 0 or st > 1:
            errors.append(err("upgrades", i, "step", label + "：每级数值 step 必须大于 0 且不超过 1"))

        bind_en("upgrades", i, raw, "nameEn", u["name"], "nameEn", "name", label)
        bind_en("upgrades", i, raw, "descEn", u["desc"], "descEn", "description", label)

    for uid in UPGRADE_IDS:
        if uid not in seen_up_ids:
            errors.append(err("upgrades", None, "id", f"强化表缺少 id：{uid}（六项不可新增或删除）"))

    # ---------- 道具表 ----------
    con_raw = config.get("consumables") if isinstance(config, dict) else None
    if not isinstance(con_raw, list):
        errors.append(err("consumables", None, None, "config 必须包含 consumables 数组"))
        con_raw = []
    if len(con_raw) != len(CONSUMABLE_IDS):
        errors.append(err("consumables", None, None, f"道具表必须恰好 {len(CONSUMABLE_IDS)} 条，当前 {len(con_raw)} 条"))

    seen_con_ids: dict[str, int] = {}
    cons_norm: list[dict] = []
    for i, raw in enumerate(con_raw):
        if not isinstance(raw, dict):
            errors.append(err("consumables", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        c = normalize_consumable(raw)
        cons_norm.append(c)
        cid = c["id"]
        label = f"第 {i + 1} 行" + (f"（{cid}）" if cid else "")

        if cid == "":
            errors.append(err("consumables", i, "id", label + "：缺少 id"))
        elif cid not in CONSUMABLE_IDS:
            errors.append(err("consumables", i, "id", f"{label}：不可新增 id「{cid}」（只允许两项道具）"))
        elif cid in seen_con_ids:
            errors.append(err(
                "consumables", i, "id",
                f"道具表 id 重复：{cid}（第 {seen_con_ids[cid] + 1} 行与第 {i + 1} 行）",
            ))
        else:
            seen_con_ids[cid] = i

        if is_blank(c["name"]):
            errors.append(err("consumables", i, "name", label + "：中文名不能为空"))
        if is_blank(c["tag"]):
            errors.append(err("consumables", i, "tag", label + "：tag 不能为空"))
        if is_blank(c["desc"]):
            errors.append(err("consumables", i, "desc", label + "：中文描述不能为空"))
        bc = c["baseCost"]
        if bc is None or bc <= 0:
            errors.append(err("consumables", i, "baseCost", label + "：基础成本 baseCost 必须为正整数"))

        bind_en("consumables", i, raw, "nameEn", c["name"], "nameEn", "name", label)
        bind_en("consumables", i, raw, "descEn", c["desc"], "descEn", "description", label)

    for cid in CONSUMABLE_IDS:
        if cid not in seen_con_ids:
            errors.append(err("consumables", None, "id", f"道具表缺少 id：{cid}（两项不可新增或删除）"))

    # ---------- 英文一致性：表 ↔ 本地化表、表 ↔ 表 ----------
    table_seen: dict[str, dict] = {}
    for b in bindings:
        zh = b["zh"]
        en = b["en"]
        if zh.strip() == "" or en.strip() == "":
            continue
        if zh in loc_map and loc_map[zh].strip() != "" and loc_map[zh] != en:
            errors.append(err(
                b["table"], b["index"], b["enField"],
                f"英文冲突：中文「{zh}」在{TABLE_LABELS[b['table']]}中为「{en}」，在本地化表中为「{loc_map[zh]}」",
            ))
        if zh in table_seen:
            prev = table_seen[zh]
            if prev["en"] != en:
                errors.append(err(
                    b["table"], b["index"], b["enField"],
                    f"英文冲突：同一中文「{zh}」对应了不同英文（{prev['label']}：「{prev['en']}」；{b['label']}：「{en}」）",
                ))
        else:
            table_seen[zh] = {"en": en, "label": b["label"]}

    # ---------- 中文键改名迁移：旧表不再使用的中文键，从本地化表移除（旧键 → 新键） ----------
    old_table_zh = list(old.get("table_zh", [])) if isinstance(old, dict) else []
    old_loc_keys = list(old.get("loc_keys", [])) if isinstance(old, dict) else []
    new_table_zh_list: list[str] = []
    new_table_seen: set[str] = set()
    for b in bindings:
        zh = b["zh"]
        if zh.strip() != "" and zh not in new_table_seen:
            new_table_seen.add(zh)
            new_table_zh_list.append(zh)
    dropped_old = [zh for zh in old_table_zh if zh not in new_table_seen]
    dropped_set = set(dropped_old)

    final_entries: list[dict] = [dict(e) for e in loc_entries if e["zh"] not in dropped_set]
    index: dict[str, int] = {}
    for i, e in enumerate(final_entries):
        if e["zh"] not in index:
            index[e["zh"]] = i

    added_from_tables: list[str] = []
    for b in bindings:
        zh, en = b["zh"], b["en"]
        if zh.strip() == "" or en.strip() == "":
            continue
        if zh in index:
            cur = final_entries[index[zh]]["en"]
            if cur != en:
                errors.append(err(
                    b["table"], b["index"], b["enField"],
                    f"英文冲突：中文「{zh}」在{TABLE_LABELS[b['table']]}中为「{en}」，在本地化表中为「{cur}」",
                ))
        else:
            index[zh] = len(final_entries)
            final_entries.append({"zh": zh, "en": en})
            added_from_tables.append(zh)

    # ---------- 内置词条保护 ----------
    submitted_keys = set(e["zh"] for e in loc_entries)
    old_loc_key_set = set(old_loc_keys)
    required_builtin = [k for k in builtin_keys if k in old_loc_key_set]
    for k in required_builtin:
        if k in submitted_keys:
            continue
        if k in dropped_set:  # 因表内中文改名而被替换掉：允许
            continue
        errors.append(err(
            "localization", None, "zh",
            f"内置词条不可删除：{_json_key(k)}（只能修改英文；如需改中文原文，请在物品/强化/道具表内改名）",
        ))

    if errors:
        return {"errors": errors, "files": None}

    # ---------- 统一格式序列化 ----------
    items_out = [{k: it[k] for k in ITEM_FIELDS} for it in items_norm]
    ups_out = [{k: u[k] for k in UPGRADE_FIELDS} for u in ups_norm]
    cons_out = [{k: c[k] for k in CONSUMABLE_FIELDS} for c in cons_norm]
    loc_out = [{"zh": e["zh"], "en": e["en"]} for e in final_entries]

    return {
        "errors": [],
        "files": {
            "catalog": json.dumps({"items": items_out}, ensure_ascii=False, indent=2) + "\n",
            "config": json.dumps({"upgrades": ups_out, "consumables": cons_out}, ensure_ascii=False, indent=2) + "\n",
            "localization": json.dumps({"entries": loc_out}, ensure_ascii=False, indent=2) + "\n",
        },
        "renamedOldKeys": [k for k in dropped_old if k in old_loc_key_set or k in submitted_keys],
        "addedFromTables": added_from_tables,
        "counts": {
            "items": len(items_out),
            "upgrades": len(ups_out),
            "consumables": len(cons_out),
            "localizationEntries": len(loc_out),
        },
    }


# ===================== 磁盘读写 =====================

def read_json_or_error(path: Path, label: str):
    try:
        text = path.read_text(encoding="utf-8-sig")
    except FileNotFoundError as exc:
        raise ValueError(f"找不到{label}：{path}") from exc
    except OSError as exc:
        raise ValueError(f"读取{label}失败：{exc}") from exc
    try:
        return json.loads(text)
    except json.JSONDecodeError as exc:
        raise ValueError(f"{label} JSON 解析失败：{exc}") from exc


def make_workspace(paths: dict, builtin_keys: list[str]) -> dict:
    """读取磁盘三份文件，补出表格 English 列（从 localization 反查）与 meta，不写盘。"""
    cat = read_json_or_error(paths["catalog"], "物品表 catalog.json")
    cfg = read_json_or_error(paths["config"], "强化/道具表 game-config.json")
    loc = read_json_or_error(paths["localization"], "本地化表 localization.json")
    if not isinstance(cat, dict) or not isinstance(cat.get("items"), list):
        raise ValueError('catalog.json 结构应为 {"items": [...]}')
    if not isinstance(cfg, dict) or not isinstance(cfg.get("upgrades"), list) or not isinstance(cfg.get("consumables"), list):
        raise ValueError('game-config.json 结构应为 {"upgrades": [...], "consumables": [...]}')
    if not isinstance(loc, dict) or not isinstance(loc.get("entries"), list):
        raise ValueError('localization.json 结构应为 {"entries": [{"zh": "...", "en": "..."}]}')

    loc_entries: list[dict] = []
    loc_map: dict[str, str] = {}
    for i, raw in enumerate(loc["entries"]):
        if not isinstance(raw, dict):
            raise ValueError(f"localization.json entries 第 {i + 1} 项不是对象")
        zh = to_text(raw.get("zh"))
        en = to_text(raw.get("en"))
        loc_entries.append({"zh": zh, "en": en})
        if zh not in loc_map:
            loc_map[zh] = en

    def en_for(zh_value) -> str:
        return loc_map.get(to_text(zh_value), "")

    items_ws = []
    for i, raw in enumerate(cat["items"]):
        if not isinstance(raw, dict):
            raise ValueError(f"catalog.json items 第 {i + 1} 项不是对象")
        row = {k: raw.get(k) for k in ITEM_FIELDS}
        row["nameEn"] = en_for(row.get("name"))
        row["categoryEn"] = en_for(row.get("category"))
        row["descEn"] = en_for(row.get("desc"))
        items_ws.append(row)

    ups_ws = []
    for i, raw in enumerate(cfg["upgrades"]):
        if not isinstance(raw, dict):
            raise ValueError(f"game-config.json upgrades 第 {i + 1} 项不是对象")
        row = {k: raw.get(k) for k in UPGRADE_FIELDS}
        row["nameEn"] = en_for(row.get("name"))
        row["descEn"] = en_for(row.get("desc"))
        ups_ws.append(row)

    cons_ws = []
    for i, raw in enumerate(cfg["consumables"]):
        if not isinstance(raw, dict):
            raise ValueError(f"game-config.json consumables 第 {i + 1} 项不是对象")
        row = {k: raw.get(k) for k in CONSUMABLE_FIELDS}
        row["nameEn"] = en_for(row.get("name"))
        row["descEn"] = en_for(row.get("desc"))
        cons_ws.append(row)

    loc_key_set = set(e["zh"] for e in loc_entries if e["zh"].strip() != "")
    required = [k for k in builtin_keys if k in loc_key_set]
    return {
        "catalog": {"items": items_ws},
        "config": {"upgrades": ups_ws, "consumables": cons_ws},
        "localization": {"entries": loc_entries},
        "meta": {
            "builtinKeys": list(builtin_keys),
            "requiredBuiltinKeys": required,
            "paths": {k: str(v) for k, v in paths.items()},
            "loadedAt": now_iso(),
        },
    }


def _read_json_lenient(path: Path):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except Exception:
        return None


def collect_old_state(paths: dict) -> dict:
    """读取保存前的磁盘状态（宽松解析；只用于内置键保护与旧中文键识别，失败视为空）。"""
    table_zh: list[str] = []
    seen: set[str] = set()

    def add(v):
        if isinstance(v, str) and v.strip() != "" and v not in seen:
            seen.add(v)
            table_zh.append(v)

    cat = _read_json_lenient(paths["catalog"])
    if isinstance(cat, dict) and isinstance(cat.get("items"), list):
        for raw in cat["items"]:
            if isinstance(raw, dict):
                for f in ("name", "category", "desc"):
                    add(raw.get(f))
    cfg = _read_json_lenient(paths["config"])
    if isinstance(cfg, dict):
        for sec, fields in (("upgrades", ("name", "desc")), ("consumables", ("name", "desc"))):
            rows = cfg.get(sec)
            if isinstance(rows, list):
                for raw in rows:
                    if isinstance(raw, dict):
                        for f in fields:
                            add(raw.get(f))

    loc_keys: list[str] = []
    loc = _read_json_lenient(paths["localization"])
    if isinstance(loc, dict) and isinstance(loc.get("entries"), list):
        for e in loc["entries"]:
            if isinstance(e, dict):
                zh = e.get("zh")
                if isinstance(zh, str) and zh not in loc_keys:
                    loc_keys.append(zh)
    return {"table_zh": table_zh, "loc_keys": loc_keys}


def _write_bytes_atomic(path: Path, data: bytes) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp = tempfile.mkstemp(prefix=path.name + ".", suffix=".tmp", dir=str(path.parent))
    try:
        with os.fdopen(fd, "wb") as fh:
            fh.write(data)
            fh.flush()
            os.fsync(fh.fileno())
        os.replace(tmp, path)
    finally:
        if os.path.exists(tmp):
            try:
                os.remove(tmp)
            except OSError:
                pass


def write_three_atomic(entries: list[tuple[Path, str]]) -> None:
    """先把三份内容全部写成同目录临时文件，再逐个 os.replace；任何一步失败都回滚原文件。"""
    originals: list[tuple[Path, bytes | None]] = []
    for path, _text in entries:
        try:
            originals.append((path, path.read_bytes()))
        except FileNotFoundError:
            originals.append((path, None))

    temps: list[tuple[str, Path]] = []
    try:
        for path, text in entries:
            path.parent.mkdir(parents=True, exist_ok=True)
            fd, tmp = tempfile.mkstemp(prefix=path.name + ".", suffix=".tmp", dir=str(path.parent))
            temps.append((tmp, path))
            with os.fdopen(fd, "wb") as fh:
                fh.write(text.encode("utf-8"))
                fh.flush()
                os.fsync(fh.fileno())
        for tmp, path in temps:
            os.replace(tmp, path)
        temps = []
    except Exception:
        # 回滚：已替换的恢复原内容，新建的删除。
        for path, orig in originals:
            try:
                if orig is None:
                    if path.exists():
                        path.unlink()
                else:
                    _write_bytes_atomic(path, orig)
            except OSError:
                pass
        raise
    finally:
        for tmp, _path in temps:
            try:
                if os.path.exists(tmp):
                    os.remove(tmp)
            except OSError:
                pass


# ===================== 内置键清单 =====================

def _extract_builtin_keys_from_sources(project_root: Path):
    """从 project_root 下的 C# 源码即时提取内置键；源码不存在或解析失败时返回 None。"""
    main_cs = project_root / "Assets/Scripts/UI/GameLocalization.cs"
    content_cs = project_root / "Assets/Scripts/UI/GameLocalization.Content.cs"
    if not main_cs.exists() or not content_cs.exists():
        return None
    extractor = HERE / "extract-localization.py"
    if not extractor.exists():
        return None
    try:
        spec = importlib.util.spec_from_file_location("config_editor_extract_localization", str(extractor))
        if spec is None or spec.loader is None:
            return None
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        result = mod.extract_from_files(main_cs, content_cs)
        return list(result["builtinKeys"])
    except Exception:
        return None


def load_builtin_keys(manifest_path: Path, project_root: Path) -> tuple[list[str], str | None]:
    """加载内置键清单；优先用最新 C# 源码提取结果，源码不可用时用 builtin-keys.json。"""
    manifest_keys = None
    manifest_error = None
    if manifest_path.exists():
        try:
            data = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
            keys = data.get("keys") if isinstance(data, dict) else data
            if isinstance(keys, list):
                manifest_keys = [to_text(k) for k in keys if to_text(k) != ""]
            else:
                manifest_error = f"内置键清单格式无效：{manifest_path}"
        except Exception as exc:
            manifest_error = f"读取内置键清单失败：{exc}"

    source_keys = _extract_builtin_keys_from_sources(project_root)
    if source_keys is not None:
        if manifest_keys is not None and set(manifest_keys) != set(source_keys):
            added = len(set(source_keys) - set(manifest_keys))
            removed = len(set(manifest_keys) - set(source_keys))
            return source_keys, (
                f"内置键清单与 C# 源码不一致（源码多 {added} 条、清单多 {removed} 条）；"
                "已按源码最新词条识别内置键；请运行 extract-localization.py --missing-only 同步 JSON 与清单"
            )
        return source_keys, manifest_error
    if manifest_keys is not None:
        return manifest_keys, manifest_error
    return [], (
        manifest_error or
        f"找不到内置键清单 {manifest_path}，且源码不可用；内置词条保护将不可用（请先运行 extract-localization.py）"
    )


# ===================== HTTP 服务 =====================

class ConfigEditorServer(ThreadingHTTPServer):
    allow_reuse_address = True
    daemon_threads = True

    def __init__(self, addr, handler, paths: dict, builtin_keys: list[str], manifest_path: Path, project_root: Path):
        super().__init__(addr, handler)
        self.paths = paths
        self.builtin_keys = builtin_keys
        self.manifest_path = manifest_path
        self.project_root = project_root
        self.save_lock = threading.Lock()


class ConfigEditorHandler(SimpleHTTPRequestHandler):
    server_version = "ConfigEditor/1.0"

    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(HERE), **kwargs)

    def log_message(self, fmt, *args):
        try:
            sys.stdout.write("[config-editor] " + (fmt % args) + "\n")
            sys.stdout.flush()
        except Exception:
            pass

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def _send_json(self, status: int, payload) -> None:
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        parsed = urlparse(self.path)
        path = parsed.path
        if path == "/api/health":
            self._send_json(200, {
                "ok": True,
                "name": "config-editor",
                "version": 1,
                "paths": {k: str(v) for k, v in self.server.paths.items()},
                "builtinCount": len(self.server.builtin_keys),
                "now": now_iso(),
            })
            return
        if path == "/api/data":
            try:
                ws = make_workspace(self.server.paths, self.server.builtin_keys)
            except ValueError as exc:
                self._send_json(500, {"ok": False, "error": str(exc)})
                return
            payload = {"ok": True}
            payload.update(ws)
            self._send_json(200, payload)
            return
        if path.startswith("/api/"):
            self._send_json(404, {"ok": False, "error": "未找到接口：" + path})
            return
        if path in ("/", ""):
            self.path = "/index.html"
        super().do_GET()

    def do_POST(self):
        parsed = urlparse(self.path)
        if parsed.path != "/api/save":
            self._send_json(404, {"ok": False, "error": "未找到接口：" + parsed.path})
            return
        content_type = (self.headers.get("Content-Type") or "").lower()
        if "application/json" not in content_type:
            self._send_json(415, {"ok": False, "error": "Content-Type 必须为 application/json"})
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = 0
        if length <= 0:
            self._send_json(400, {"ok": False, "error": "请求体为空"})
            return
        if length > MAX_BODY:
            self._send_json(413, {"ok": False, "error": "请求体过大（上限 4MB）"})
            return
        try:
            raw = self.rfile.read(length)
        except OSError as exc:
            self._send_json(400, {"ok": False, "error": "读取请求体失败：" + str(exc)})
            return
        try:
            payload = json.loads(raw.decode("utf-8-sig"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            self._send_json(400, {"ok": False, "error": "JSON 解析失败：" + str(exc)})
            return
        if not isinstance(payload, dict):
            self._send_json(400, {"ok": False, "error": "请求体必须为 JSON 对象"})
            return

        with self.server.save_lock:
            started = time.perf_counter()
            old = collect_old_state(self.server.paths)
            result = prepare_save(payload, old, self.server.builtin_keys)
            if result["errors"]:
                self._send_json(400, {
                    "ok": False,
                    "error": "校验未通过，未写入任何文件",
                    "errors": result["errors"],
                })
                return
            files = result["files"]
            entries = [
                (self.server.paths["catalog"], files["catalog"]),
                (self.server.paths["config"], files["config"]),
                (self.server.paths["localization"], files["localization"]),
            ]
            try:
                write_three_atomic(entries)
            except Exception as exc:
                self._send_json(500, {"ok": False, "error": "写入失败，已回滚：" + str(exc)})
                return

            try:
                ws = make_workspace(self.server.paths, self.server.builtin_keys)
            except ValueError as exc:
                self._send_json(500, {"ok": False, "error": "已写入但回读失败：" + str(exc)})
                return

            bytes_map = {
                "catalog": len(files["catalog"].encode("utf-8")),
                "config": len(files["config"].encode("utf-8")),
                "localization": len(files["localization"].encode("utf-8")),
            }
            counts = result["counts"]
            summary = {
                "savedAt": now_iso(),
                "elapsedMs": int(round((time.perf_counter() - started) * 1000)),
                "items": counts["items"],
                "upgrades": counts["upgrades"],
                "consumables": counts["consumables"],
                "localizationEntries": counts["localizationEntries"],
                "bytes": bytes_map,
                "totalBytes": sum(bytes_map.values()),
                "renamedOldKeys": result["renamedOldKeys"],
                "addedFromTables": result["addedFromTables"],
                "paths": {k: str(v) for k, v in self.server.paths.items()},
            }
            response = {"ok": True, "summary": summary}
            response.update(ws)
            self._send_json(200, response)


# ===================== CLI =====================

def run_check(paths: dict, builtin_keys: list[str]) -> int:
    """用与 POST /api/save 相同的规则校验磁盘三份文件；不写盘。"""
    print("校验目标：")
    for k in ("catalog", "config", "localization"):
        print(f"  {k}: {paths[k]}")
    try:
        ws = make_workspace(paths, builtin_keys)
    except ValueError as exc:
        print("校验失败：" + str(exc), file=sys.stderr)
        return 1
    located = {
        "loc": len(ws["localization"]["entries"]),
    }
    payload = {
        "catalog": {"items": ws["catalog"]["items"]},
        "config": ws["config"],
        "localization": ws["localization"],
    }
    old = collect_old_state(paths)
    result = prepare_save(payload, old, builtin_keys)
    if result["errors"]:
        print(f"校验失败：{len(result['errors'])} 项问题")
        for e in result["errors"]:
            print("  - " + e["message"])
        return 1
    print(
        f"校验通过：物品 {len(ws['catalog']['items'])} 条 / 强化 {len(ws['config']['upgrades'])} 条 / "
        f"道具 {len(ws['config']['consumables'])} 条 / 本地化 {located['loc']} 条"
    )
    return 0


def build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="亿万娃娃屋 · 配表工坊本地服务器（仅标准库）")
    parser.add_argument("--host", default="127.0.0.1", help="监听地址，默认 127.0.0.1（仅本机）")
    parser.add_argument("--port", type=int, default=DEFAULT_PORT, help=f"监听端口，默认 {DEFAULT_PORT}；0 表示自动选空闲端口")
    parser.add_argument("--open", action="store_true", help="启动成功后打开系统默认浏览器")
    parser.add_argument("--root", default=None, help="替代工程根目录：三份数据相对该目录定位（验证/测试用临时副本时使用）")
    parser.add_argument("--catalog", default=None, help="覆盖 catalog.json 路径（默认 <root>/Assets/Resources/Catalog/catalog.json）")
    parser.add_argument("--config", default=None, help="覆盖 game-config.json 路径（默认 <root>/Assets/Resources/Config/game-config.json）")
    parser.add_argument("--localization", default=None, help="覆盖 localization.json 路径（默认 <root>/Assets/Resources/Config/localization.json）")
    parser.add_argument("--builtin-keys", default=None, help="内置键清单路径（默认 tools/config-editor/builtin-keys.json）")
    parser.add_argument("--check", action="store_true", help="只校验当前三份文件后退出（不启动服务器、不写盘）")
    return parser


def main(argv=None) -> int:
    args = build_arg_parser().parse_args(argv)
    root = Path(args.root).resolve() if args.root else PROJECT_ROOT
    paths = {
        "catalog": Path(args.catalog).resolve() if args.catalog else root / REL_CATALOG,
        "config": Path(args.config).resolve() if args.config else root / REL_CONFIG,
        "localization": Path(args.localization).resolve() if args.localization else root / REL_LOCALIZATION,
    }
    manifest_path = Path(args.builtin_keys).resolve() if args.builtin_keys else DEFAULT_MANIFEST

    builtin_keys, warning = load_builtin_keys(manifest_path, root)
    if warning:
        print("警告：" + warning, file=sys.stderr)
        sys.stderr.flush()

    if args.check:
        return run_check(paths, builtin_keys)

    try:
        server = ConfigEditorServer((args.host, args.port), ConfigEditorHandler, paths, builtin_keys, manifest_path, root)
    except OSError as exc:
        print(f"启动失败：无法监听 {args.host}:{args.port}：{exc}", file=sys.stderr)
        print("提示：可能端口被占用，可改用 --port 0 自动选空闲端口。", file=sys.stderr)
        return 1

    actual_port = server.server_address[1]
    print("亿万娃娃屋 · 配表工坊（本地服务器）")
    print(f"页面地址：http://{args.host}:{actual_port}/")
    print(f"物品表：{paths['catalog']}")
    print(f"强化/道具表：{paths['config']}")
    print(f"本地化表：{paths['localization']}")
    print(f"内置词条：{len(builtin_keys)} 条")
    print("按 Ctrl+C 停止。", flush=True)

    if args.open:
        try:
            import webbrowser
            webbrowser.open(f"http://127.0.0.1:{actual_port}/")
        except Exception as exc:
            print(f"无法自动打开浏览器（请手动访问上面的页面地址）：{exc}", file=sys.stderr)

    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\n已停止。")
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
