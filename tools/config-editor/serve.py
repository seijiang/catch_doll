#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""亿万娃娃屋 · 配表工坊 本地服务器（v0.2.15；仅 Python 标准库，离线可用；AI 只用 deepseek-flash）。

提供：
  * http://127.0.0.1:8766/ 的静态页面（index.html / editor.css / editor.js / config-core.js）；
  * GET  /api/data              读取三份数据 + 绑定 key + 派生英文 + glyphMap + translationMemory + git 信息/HEAD 基线；
  * POST /api/save              一次性提交三张表；全部校验通过才原子写入三份文件，成功后回读并返回摘要；
  * GET  /api/git/status        当前分支 / HEAD / 三份数据文件的 HEAD 基线；
  * POST /api/commit            {message, tables?, workspace?}：校验+保存整个工作区 → 只提交所选逻辑表的实际差异 → 自动 git push（不 force）；
  * POST /api/push              不 commit，只把当前分支 push 到 upstream（失败 409/502，成功 {ok:true,pushed:true,head,...}）；
  * POST /api/ai/translate      {text}：deepseek-flash 英文翻译（内存缓存；不写 translation-memory.json）；
  * POST /api/ai/icon           {name,category,desc,rarity,glyph,accent,sub}：deepseek-flash 写 SVG → 本地无头 Chrome → 384 PNG dataUrl；
  * GET  /api/atlas.png         物品 glyph 图集（直接读 Assets/Resources/FairgroundIcons/Treasures.png，不复制）；
  * GET  /api/glyph-map         8×6 图集 glyph 索引表；GET /api/translation-memory 翻译记忆；GET /api/health 健康检查。

localization.json(v0.2.5) = {"entries":[{"key","zh","en"}]}；表行通过 nameKey/categoryKey/descKey 等绑定 key，
绑定关系不写进 catalog.json / game-config.json；加载时按「表内中文 == localization.zh」匹配回 key。
game-config.json(v0.2.6) = {"rarities":[4 行],"upgrades":[6 行],"consumables":[2 行]}；物品的 accent/sub 由星级表派生、不存物品表。
测试/验证务必用 --root 指向临时工程副本，避免改动真实数据与真实 Git：
  python tools/config-editor/serve.py --root D:/tmp/project-copy --port 0
默认只监听 127.0.0.1；v0.2.8 起 commit 成功后自动普通 git push 到 upstream（不 force；失败保留本地 commit）。
"""
from __future__ import annotations

import argparse
import base64
import binascii
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import urllib.error
import urllib.request
import uuid
from datetime import datetime
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlparse

HERE = Path(__file__).resolve().parent
PROJECT_ROOT = HERE.parent.parent

# 配表工坊服务端能力握手：新前端据此拒绝与旧版常驻 serve.py 混用（旧版不识别 price_unchanged，保存会静默丢该列）。
APP_VERSION = "0.2.21"
SERVER_FEATURES = ["price_unchanged"]

REL_CATALOG = Path("Assets/Resources/Catalog/catalog.json")
REL_CONFIG = Path("Assets/Resources/Config/game-config.json")
REL_LOCALIZATION = Path("Assets/Resources/Config/localization.json")
DATA_RELS = {
    "catalog": "Assets/Resources/Catalog/catalog.json",
    "config": "Assets/Resources/Config/game-config.json",
    "localization": "Assets/Resources/Config/localization.json",
}
DEFAULT_ATLAS_REL = Path("Assets/Resources/FairgroundIcons/Treasures.png")
DEFAULT_MANIFEST = HERE / "builtin-keys.json"
DEFAULT_MEMORY = HERE / "translation-memory.json"
ICON_FIXTURE = HERE / "evidence" / "fixtures" / "ds-icon-sample.png"
DEFAULT_PORT = 8766
MAX_BODY = 64 * 1024 * 1024
MAX_COMMIT_MESSAGE = 200
MAX_ICON_BYTES = 512 * 1024
ICON_PREFIX = "data:image/png;base64,"
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
AI_MODEL = "deepseek-flash"
AI_GATEWAY_DEFAULT = "https://ai.leihuo.netease.com/v1"
AI_ICON_TIMEOUT = 600
AI_TRANSLATE_TIMEOUT = 180
AI_ICON_MAX_TOKENS = 96000      # 用户要求：图标只看质量，不吝啬 token（推理 effort=high 不降低）
AI_TRANSLATE_MAX_TOKENS = 32000
LOGICAL_TABLES = ("items", "categories", "upgrades", "consumables", "rarities", "settings", "localization")

ITEM_MIN = 1
ITEM_MAX = 200
RARITIES = (3, 4, 5, 6)
ITEM_FIELDS = ["id", "rarity", "name", "category", "basePrice", "price_unchanged", "desc", "glyph", "accent", "sub"]
RARITY_FIELDS = ["rarity", "accent", "sub", "baseWeight", "priceWeightExponent"]
# 旧 schema（game-config.json 没有 rarities）加载时使用的默认星级表；与 config-core.js / 真实数据一致。
DEFAULT_RARITIES = [
    {"rarity": 3, "accent": "#6FA8A0", "sub": "#3F6F68", "baseWeight": 64.0, "priceWeightExponent": 0.5},
    {"rarity": 4, "accent": "#9A82B8", "sub": "#5E4A78", "baseWeight": 25.0, "priceWeightExponent": 0.5},
    {"rarity": 5, "accent": "#D8B25C", "sub": "#8A6A2E", "baseWeight": 9.0, "priceWeightExponent": 0.5},
    {"rarity": 6, "accent": "#C24C58", "sub": "#7E2A34", "baseWeight": 2.0, "priceWeightExponent": 0.5},
]
UPGRADE_IDS = ["clawSize", "valueMult", "clawGrip", "luck", "clawSpeed", "critSell"]
CONSUMABLE_IDS = ["fever_charm", "gold_bless"]
UPGRADE_FIELDS = ["id", "name", "tag", "desc", "maxLevel", "baseCost", "costScale", "step"]
CONSUMABLE_FIELDS = ["id", "name", "tag", "desc", "baseCost"]
HEX_COLOR_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")
NUM_RE = re.compile(r"^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$")
MAX_SAFE_INT = 9007199254740991
TABLE_LABELS = {"items": "物品表", "categories": "类别表", "upgrades": "强化表", "consumables": "道具表", "rarities": "星级表", "settings": "全局配置"}

ITEM_PAIRS = [
    {"keyField": "nameKey", "zhField": "name", "enField": "nameEn", "zhLabel": "中文名", "enLabel": "English name", "zhRequired": "中文名不能为空", "enRequired": "English name 不能为空"},
    {"keyField": "descKey", "zhField": "desc", "enField": "descEn", "zhLabel": "中文描述", "enLabel": "English description", "zhRequired": "中文描述不能为空", "enRequired": "English description 不能为空"},
]
UPGRADE_PAIRS = [
    {"keyField": "nameKey", "zhField": "name", "enField": "nameEn", "zhLabel": "中文名", "enLabel": "English name", "zhRequired": "中文名不能为空", "enRequired": "English name 不能为空"},
    {"keyField": "descKey", "zhField": "desc", "enField": "descEn", "zhLabel": "中文描述", "enLabel": "English description", "zhRequired": "中文描述不能为空", "enRequired": "English description 不能为空"},
]
CONSUMABLE_PAIRS = UPGRADE_PAIRS
PAIRS_BY_TABLE = {"items": ITEM_PAIRS, "upgrades": UPGRADE_PAIRS, "consumables": CONSUMABLE_PAIRS}

# 8 列 × 6 行图集（与 catalog-editor 的 ATLAS_GLYPHS 一致）；图片：Treasures.png（3072×2304，每格 384×384）。
GLYPH_MAP = {
    "glyphs": [
        "cassette", "cat", "bottle", "robot", "orb", "vinyl", "camera", "musicbox",
        "vase", "gem", "badge", "headset", "watch", "mecha", "perfume", "synth",
        "cube", "butterfly", "ring", "globe", "mask", "gem2", "sneaker", "scale",
        "bear", "tourbillon", "scarab", "egg", "console", "sunmask", "meteor", "pegasus",
        "scepter", "diamond", "seal", "car", "ruby", "dragon", "crown", "phoenix",
        "key", "orrery", "god_doll", "starcore", "sword", "blackcard", "chalice", "escape_key",
    ],
    "columns": 8,
    "rows": 6,
    "tile": 384,
    "atlasUrl": "/api/atlas.png",
}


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
    if isinstance(value, bool):
        return None
    if isinstance(value, int):
        return value if abs(value) <= MAX_SAFE_INT else None
    f = to_number(value)
    if f is None or not f.is_integer() or abs(f) > MAX_SAFE_INT:
        return None
    return int(f)


def to_bool(value, default=False) -> bool:
    """物品表布尔列：缺省 false；兼容 true/false 字符串与 0/1。"""
    if isinstance(value, bool):
        return value
    if value is None:
        return default
    if isinstance(value, (int, float)):
        return bool(value)
    if isinstance(value, str):
        s = value.strip().lower()
        if s in ("true", "1"):
            return True
        if s in ("false", "0", ""):
            return False
    return default


def now_iso() -> str:
    return datetime.now().astimezone().isoformat(timespec="seconds")


def err(table, index, field, message):
    return {"table": table, "index": index, "field": field, "message": message}


def json_key(s: str) -> str:
    return json.dumps(s, ensure_ascii=False)


# ===================== 校验 + 合并 + 序列化（v0.2.5 稳定 key） =====================

def _bind_pair(errors, table, i, raw, pair, label, loc_by_key, loc_by_zh):
    """解析一行的文本字段绑定。

    支持两种负载写法：
      * 显式绑定：行内带 *Key（+ 中文/英文列与 localization 保持一致）→ 严格校验一致；
      * 旧式/原始形状：只有中文/English（无 *Key）→ 按 zh 匹配 localization 条目。
    返回 {"ok", "key", "zh", "en"}；ok=False 时已追加错误，调用方跳过空值检查避免重复噪声。
    """
    key_field, zh_field, en_field = pair["keyField"], pair["zhField"], pair["enField"]
    has_key = key_field in raw and raw.get(key_field) is not None
    has_zh = zh_field in raw and raw.get(zh_field) is not None
    has_en = en_field in raw and raw.get(en_field) is not None
    zh_in = to_text(raw.get(zh_field)) if has_zh else None
    en_in = to_text(raw.get(en_field)) if has_en else None

    if has_key:
        key = to_text(raw.get(key_field))
        entry = loc_by_key.get(key)
        if entry is None:
            msg = f"{label}：绑定的本地化 key={json_key(key)} 不存在（未绑定本地化词条）"
            errors.append(err(table, i, zh_field, msg))
            errors.append(err(table, i, en_field, msg))
            return {"ok": False, "key": key, "zh": zh_in if zh_in is not None else "", "en": en_in if en_in is not None else ""}
        if has_zh and zh_in != entry["zh"]:
            errors.append(err(
                table, i, zh_field,
                f"中文冲突：{label}的 {zh_field} 为「{zh_in}」，但绑定本地化 key={json_key(key)} 的 zh 为「{entry['zh']}」",
            ))
            return {"ok": False, "key": key, "zh": entry["zh"], "en": entry["en"]}
        if has_en and en_in != entry["en"]:
            errors.append(err(
                table, i, en_field,
                f"英文冲突：{label}的 {en_field} 为「{en_in}」，但绑定本地化 key={json_key(key)} 的 en 为「{entry['en']}」",
            ))
            return {"ok": False, "key": key, "zh": entry["zh"], "en": entry["en"]}
        return {"ok": True, "key": key, "zh": entry["zh"], "en": entry["en"]}

    # 无显式 key → 按中文文本匹配 localization.zh
    if zh_in is None or zh_in.strip() == "":
        msg = f"{label}：未绑定本地化词条（缺少 {key_field} / {zh_field}）"
        errors.append(err(table, i, zh_field, msg))
        errors.append(err(table, i, en_field, msg))
        return {"ok": False, "key": None, "zh": zh_in if zh_in is not None else "", "en": ""}
    entry = loc_by_zh.get(zh_in)
    if entry is None:
        msg = f"{label}：未绑定本地化词条（localization 中没有 zh=「{zh_in}」的条目）"
        errors.append(err(table, i, zh_field, msg))
        errors.append(err(table, i, en_field, msg))
        return {"ok": False, "key": None, "zh": zh_in, "en": en_in if en_in is not None else ""}
    key = entry["key"]
    if has_en and en_in != entry["en"]:
        errors.append(err(
            table, i, en_field,
            f"英文冲突：{label}的 {en_field} 为「{en_in}」，但绑定本地化 key={json_key(key)} 的 en 为「{entry['en']}」",
        ))
        return {"ok": False, "key": key, "zh": entry["zh"], "en": entry["en"]}
    return {"ok": True, "key": key, "zh": entry["zh"], "en": entry["en"]}


def validate_icon_data_url(raw) -> tuple[str, str | None]:
    """校验可选 icon（data:image/png;base64,...）。返回 (规范值, 错误消息)；空串表示无 icon。"""
    if raw is None:
        return "", None
    if not isinstance(raw, str):
        return "", "icon 必须为字符串（data:image/png;base64,...）"
    value = raw.strip()
    if value == "":
        return "", None
    if not value.startswith(ICON_PREFIX):
        return "", "icon 必须以 data:image/png;base64, 开头"
    b64 = value[len(ICON_PREFIX):]
    if b64 == "":
        return "", "icon 的 base64 内容为空"
    try:
        png = base64.b64decode(b64, validate=True)
    except (binascii.Error, ValueError):
        return "", "icon 的 base64 内容无效"
    if len(png) > MAX_ICON_BYTES:
        return "", f"icon 解码后超过 {MAX_ICON_BYTES // 1024}KB（当前 {len(png)} 字节）"
    if not png.startswith(PNG_SIGNATURE):
        return "", "icon 解码后不是合法 PNG（缺少 PNG 签名）"
    return value, None


def prepare_save(payload, builtin_keys):
    """校验整个提交负载；全部通过时构造三份规范 JSON 文本。

    返回 {"errors": [...], "files": {...}, "counts": {...}}；errors 非空时 files 为 None（调用方绝不写盘）。
    """
    errors: list[dict] = []
    if not isinstance(payload, dict):
        return {"errors": [err(None, None, None, "请求体必须为 JSON 对象")], "files": None}

    loc_section = payload.get("localization")
    loc_raw = loc_section.get("entries") if isinstance(loc_section, dict) else None
    if not isinstance(loc_raw, list):
        errors.append(err("localization", None, None, "localization 必须包含 entries 数组"))
        loc_raw = []

    # ---------- 本地化表（key / zh / en） ----------
    loc_entries: list[dict] = []
    loc_by_key: dict[str, dict] = {}
    loc_by_zh: dict[str, dict] = {}
    seen_key: dict[str, int] = {}
    seen_zh: dict[str, int] = {}
    for i, raw in enumerate(loc_raw):
        if not isinstance(raw, dict):
            errors.append(err("localization", i, None, f"本地化表第 {i + 1} 行不是对象"))
            continue
        has_key = "key" in raw and raw.get("key") is not None
        key = to_text(raw.get("key")) if has_key else ""
        zh = to_text(raw.get("zh"))
        en = to_text(raw.get("en"))
        if not has_key:
            errors.append(err("localization", i, "key", f"本地化表第 {i + 1} 行缺少 key（需稳定 key 结构）"))
        loc_entries.append({"key": key, "zh": zh, "en": en})
        label = f"本地化表第 {i + 1} 行" + (f"（key={key}）" if key.strip() else "")
        if is_blank(key):
            errors.append(err("localization", i, "key", f"本地化表第 {i + 1} 行：key 不能为空"))
        if is_blank(zh):
            errors.append(err("localization", i, "zh", label + "：中文文本不能为空"))
        if is_blank(en):
            errors.append(err("localization", i, "en", label + "：English 不能为空"))
        if not is_blank(key):
            if key in seen_key:
                errors.append(err(
                    "localization", i, "key",
                    f"key 重复：{json_key(key)}（本地化表第 {seen_key[key] + 1} 行与第 {i + 1} 行）",
                ))
            else:
                seen_key[key] = i
                loc_by_key[key] = loc_entries[-1]
        if not is_blank(zh):
            if zh in seen_zh:
                errors.append(err(
                    "localization", i, "zh",
                    f"中文文本重复：{json_key(zh)}（本地化表第 {seen_zh[zh] + 1} 行与第 {i + 1} 行）——中文 zh 必须全局唯一",
                ))
            else:
                seen_zh[zh] = i
                loc_by_zh[zh] = loc_entries[-1]

    # 内置 key（145 条未被表引用的通用词条）不可删除；表内绑定词由 owning 表拥有，可随行删除。
    for k in builtin_keys:
        if k not in seen_key:
            errors.append(err(
                "localization", None, "key",
                f"内置通用词条不可删除：key={json_key(k)}（内置 key 不能删除；可修改其 zh / en）",
            ))

    # ---------- 类别表（v0.2.12：类别本地化唯一入口，id 稳定，zh 唯一） ----------
    config0 = payload.get("config")
    raw_expected = config0.get("expectedAmount", 1) if isinstance(config0, dict) else 1
    expected_amount = to_int(raw_expected)
    if expected_amount is None or expected_amount < 1 or expected_amount > 1000000:
        errors.append(err("settings", 0, "expectedAmount", "预期金额 expectedAmount 必须为 1–1000000 的正整数（单位亿；目标金额=预期金额×1亿）"))
        expected_amount = 1
    cats_raw = config0.get("categories") if isinstance(config0, dict) else None
    if not isinstance(cats_raw, list):
        errors.append(err("categories", None, None, "config 必须包含 categories 数组"))
        cats_raw = []
    if len(cats_raw) < 1:
        errors.append(err("categories", None, None, "类别表至少需要 1 条类别，当前 0 条"))
    cats_out: list[dict] = []
    cat_by_id: dict[str, dict] = {}
    cat_by_zh: dict[str, dict] = {}
    for ci, cr in enumerate(cats_raw):
        if not isinstance(cr, dict):
            errors.append(err("categories", ci, None, f"类别表第 {ci + 1} 行不是对象"))
            cr = {}
        cid = to_text(cr.get("id"))
        czh = to_text(cr.get("zh"))
        cen = to_text(cr.get("en"))
        clabel = f"类别表第 {ci + 1} 行" + (f"（{cid}）" if cid else "")
        if is_blank(cid):
            errors.append(err("categories", ci, "id", clabel + "：id 不能为空"))
        elif cid in cat_by_id:
            errors.append(err("categories", ci, "id", f"类别表 id 重复：{cid}"))
        if is_blank(czh):
            errors.append(err("categories", ci, "zh", clabel + "：中文名 zh 不能为空"))
        elif czh in cat_by_zh:
            errors.append(err("categories", ci, "zh", f"类别中文重复：{json_key(czh)}——类别中文 zh 必须唯一"))
        if is_blank(cen):
            errors.append(err("categories", ci, "en", clabel + "：English name en 不能为空"))
        cat_row = {"id": cid, "zh": czh, "en": cen}
        cats_out.append(cat_row)
        if cid and cid not in cat_by_id:
            cat_by_id[cid] = cat_row
        if czh and czh not in cat_by_zh:
            cat_by_zh[czh] = cat_row

    # ---------- 星级表（rarities 必须 4 行、rarity 3–6 各一行；accent/sub 只在这里校验） ----------
    catalog = payload.get("catalog")
    items_raw = catalog.get("items") if isinstance(catalog, dict) else None
    if not isinstance(items_raw, list):
        errors.append(err("items", None, None, "catalog 必须包含 items 数组"))
        items_raw = []

    config = payload.get("config")
    rarities_raw = config.get("rarities") if (isinstance(config, dict) and "rarities" in config) else None
    if rarities_raw is None and isinstance(config, dict):
        # 旧 schema payload（无 rarities）兼容：按默认 4 行补全，保存时写回默认 rarities。
        rarities_raw = [dict(r) for r in DEFAULT_RARITIES]
    if not isinstance(rarities_raw, list):
        errors.append(err("rarities", None, None, "config 必须包含 rarities 数组"))
        rarities_raw = []
    if len(rarities_raw) != len(RARITIES):
        errors.append(err("rarities", None, None, f"星级表必须恰好 {len(RARITIES)} 条，当前 {len(rarities_raw)} 条"))

    seen_rarity: dict[int, int] = {}
    rarity_colors: dict[int, dict] = {}
    rarities_out: list[dict] = []
    for i, raw in enumerate(rarities_raw):
        if not isinstance(raw, dict):
            errors.append(err("rarities", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        r = to_int(raw.get("rarity"))
        rlabel = f"星级表第 {i + 1} 行" + (f"（{r}★）" if r in RARITIES else "")
        if r not in RARITIES:
            errors.append(err("rarities", i, "rarity", rlabel + "：rarity 必须为 3–6 的整数"))
        elif r in seen_rarity:
            errors.append(err(
                "rarities", i, "rarity",
                f"星级表 rarity 重复：{r}（第 {seen_rarity[r] + 1} 行与第 {i + 1} 行）",
            ))
        else:
            seen_rarity[r] = i
        accent = to_text(raw.get("accent")).upper()
        sub = to_text(raw.get("sub")).upper()
        if not HEX_COLOR_RE.match(accent):
            errors.append(err("rarities", i, "accent", rlabel + "：accent 必须为 #RRGGBB 颜色"))
        if not HEX_COLOR_RE.match(sub):
            errors.append(err("rarities", i, "sub", rlabel + "：sub 必须为 #RRGGBB 颜色"))
        bw = to_number(raw.get("baseWeight"))
        if bw is None or bw <= 0:
            errors.append(err("rarities", i, "baseWeight", rlabel + "：baseWeight 必须为大于 0 的有限数"))
        exp = to_number(raw.get("priceWeightExponent"))
        if exp is None or exp < 0 or exp > 2:
            errors.append(err("rarities", i, "priceWeightExponent", rlabel + "：priceWeightExponent 必须为 0–2 之间的有限数"))
        if r in RARITIES and r not in rarity_colors:
            rarity_colors[r] = {"accent": accent, "sub": sub}
        rarities_out.append({
            "rarity": r, "accent": accent, "sub": sub,
            "baseWeight": bw, "priceWeightExponent": exp,
        })
    for r in RARITIES:
        if r not in seen_rarity:
            errors.append(err("rarities", None, None, f"星级表缺少 rarity：{r}（必须 3–6 各一行）"))

    # ---------- 物品表 ----------
    if len(items_raw) < ITEM_MIN or len(items_raw) > ITEM_MAX:
        errors.append(err("items", None, None, f"物品表必须为 {ITEM_MIN}–{ITEM_MAX} 条，当前 {len(items_raw)} 条"))

    seen_item_ids: dict[str, int] = {}
    bands = {r: {"min": None, "max": None, "minIndex": -1, "maxIndex": -1, "count": 0} for r in RARITIES}
    items_out: list[dict] = []
    for i, raw in enumerate(items_raw):
        if not isinstance(raw, dict):
            errors.append(err("items", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        it_id = to_text(raw.get("id"))
        id_trim = it_id.strip()
        label = f"第 {i + 1} 行" + (f"（{id_trim}）" if id_trim else "")

        if not id_trim:
            errors.append(err("items", i, "id", label + "：缺少 id"))
        elif id_trim in seen_item_ids:
            errors.append(err("items", i, "id", f"id 重复：{id_trim}（第 {seen_item_ids[id_trim] + 1} 行与第 {i + 1} 行）"))
        else:
            seen_item_ids[id_trim] = i

        binds = {}
        for pair in ITEM_PAIRS:
            b = _bind_pair(errors, "items", i, raw, pair, label, loc_by_key, loc_by_zh)
            binds[pair["zhField"]] = b
            if b["ok"]:
                if is_blank(b["zh"]):
                    errors.append(err("items", i, pair["zhField"], f"{label}：{pair['zhRequired']}（本地化 key={b['key']} 的中文为空）"))
                if is_blank(b["en"]):
                    errors.append(err("items", i, pair["enField"], f"{label}：{pair['enRequired']}（本地化 key={b['key']} 的英文为空）"))

        cat_id = to_text(raw.get("categoryId"))
        if is_blank(cat_id) and not is_blank(raw.get("category")):
            # 兼容原始磁盘文件形状（catalog 只有 category=zh）：按类别表 zh 解析 categoryId
            zh_cat = cat_by_zh.get(to_text(raw.get("category")))
            if zh_cat is not None:
                cat_id = zh_cat["id"]
        cat_row = cat_by_id.get(cat_id)
        if is_blank(cat_id):
            errors.append(err("items", i, "categoryId", label + "：类别 categoryId 不能为空（须从类别表选择）"))
        elif cat_row is None:
            errors.append(err("items", i, "categoryId", label + f"：categoryId「{cat_id}」在类别表中不存在"))

        rarity = to_int(raw.get("rarity"))
        price = to_int(raw.get("basePrice"))
        price_unchanged = to_bool(raw.get("price_unchanged", False))
        if rarity not in RARITIES:
            errors.append(err("items", i, "rarity", label + "：星级必须为 3–6 的整数"))
        if price is None or price <= 0:
            errors.append(err("items", i, "basePrice", label + "：固定价值 basePrice 必须为正整数"))
        if is_blank(raw.get("glyph")):
            errors.append(err("items", i, "glyph", label + "：glyph 不能为空"))

        if rarity in RARITIES and price is not None and price > 0:
            b = bands[rarity]
            b["count"] += 1
            if b["min"] is None or price < b["min"]:
                b["min"] = price
                b["minIndex"] = i
            if b["max"] is None or price > b["max"]:
                b["max"] = price
                b["maxIndex"] = i

        icon_value, icon_err = validate_icon_data_url(raw.get("icon"))
        if icon_err:
            errors.append(err("items", i, "icon", label + "：" + icon_err))
        # accent/sub 不再由物品表决定（payload 里即使带了不同值也被忽略）：保存时按 item.rarity 从星级表派生（大写）。
        colors = rarity_colors.get(rarity, {})
        item_out = {
            "id": it_id, "rarity": rarity,
            "name": binds["name"]["zh"], "category": (cat_row["zh"] if cat_row is not None else ""), "basePrice": price,
            "price_unchanged": price_unchanged,
            "desc": binds["desc"]["zh"], "glyph": to_text(raw.get("glyph")),
            "accent": colors.get("accent", ""), "sub": colors.get("sub", ""),
        }
        if icon_value:
            item_out["icon"] = icon_value  # 字段顺序：9 个基础字段之后；无 icon 时不写该字段
        items_out.append(item_out)

    for r in RARITIES:
        if bands[r]["count"] == 0:
            errors.append(err("items", None, None, f"{r}★ 没有任何物品（每个星级至少 1 件）"))
        elif r < 6 and bands[r + 1]["count"] > 0 and bands[r]["max"] >= bands[r + 1]["min"]:
            errors.append(err(
                "items", bands[r]["maxIndex"], "basePrice",
                f"价格带重叠：{r}★ 上限 {bands[r]['max']} 不低于 {r + 1}★ 下限 {bands[r + 1]['min']}",
            ))
    # ---------- 强化表 ----------
    up_raw = config.get("upgrades") if isinstance(config, dict) else None
    if not isinstance(up_raw, list):
        errors.append(err("upgrades", None, None, "config 必须包含 upgrades 数组"))
        up_raw = []
    if len(up_raw) != len(UPGRADE_IDS):
        errors.append(err("upgrades", None, None, f"强化表必须恰好 {len(UPGRADE_IDS)} 条，当前 {len(up_raw)} 条"))

    seen_up_ids: dict[str, int] = {}
    ups_out: list[dict] = []
    for i, raw in enumerate(up_raw):
        if not isinstance(raw, dict):
            errors.append(err("upgrades", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        uid = to_text(raw.get("id"))
        label = f"第 {i + 1} 行" + (f"（{uid}）" if uid else "")

        if uid == "":
            errors.append(err("upgrades", i, "id", label + "：缺少 id"))
        elif uid not in UPGRADE_IDS:
            errors.append(err("upgrades", i, "id", f"{label}：不可新增 id「{uid}」（只允许六项强化）"))
        elif uid in seen_up_ids:
            errors.append(err("upgrades", i, "id", f"强化表 id 重复：{uid}（第 {seen_up_ids[uid] + 1} 行与第 {i + 1} 行）"))
        else:
            seen_up_ids[uid] = i

        binds = {}
        for pair in UPGRADE_PAIRS:
            b = _bind_pair(errors, "upgrades", i, raw, pair, label, loc_by_key, loc_by_zh)
            binds[pair["zhField"]] = b
            if b["ok"]:
                if is_blank(b["zh"]):
                    errors.append(err("upgrades", i, pair["zhField"], f"{label}：{pair['zhRequired']}（本地化 key={b['key']} 的中文为空）"))
                if is_blank(b["en"]):
                    errors.append(err("upgrades", i, pair["enField"], f"{label}：{pair['enRequired']}（本地化 key={b['key']} 的英文为空）"))

        if is_blank(raw.get("tag")):
            errors.append(err("upgrades", i, "tag", label + "：tag 不能为空"))
        ml = to_int(raw.get("maxLevel"))
        bc = to_int(raw.get("baseCost"))
        cs = to_number(raw.get("costScale"))
        stp = to_number(raw.get("step"))
        if ml is None or ml < 1 or ml > 99:
            errors.append(err("upgrades", i, "maxLevel", label + "：最大等级 maxLevel 必须为 1–99 的整数"))
        if bc is None or bc <= 0:
            errors.append(err("upgrades", i, "baseCost", label + "：初始成本 baseCost 必须为正整数"))
        if cs is None or cs < 1 or cs > 3:
            errors.append(err("upgrades", i, "costScale", label + "：成本倍率 costScale 必须在 1–3 之间"))
        if stp is None or stp <= 0 or stp > 1:
            errors.append(err("upgrades", i, "step", label + "：每级数值 step 必须大于 0 且不超过 1"))

        ups_out.append({
            "id": uid, "name": binds["name"]["zh"], "tag": to_text(raw.get("tag")), "desc": binds["desc"]["zh"],
            "maxLevel": ml, "baseCost": bc, "costScale": cs, "step": stp,
        })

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
    cons_out: list[dict] = []
    for i, raw in enumerate(con_raw):
        if not isinstance(raw, dict):
            errors.append(err("consumables", i, None, f"第 {i + 1} 行不是对象"))
            raw = {}
        cid = to_text(raw.get("id"))
        label = f"第 {i + 1} 行" + (f"（{cid}）" if cid else "")

        if cid == "":
            errors.append(err("consumables", i, "id", label + "：缺少 id"))
        elif cid not in CONSUMABLE_IDS:
            errors.append(err("consumables", i, "id", f"{label}：不可新增 id「{cid}」（只允许两项道具）"))
        elif cid in seen_con_ids:
            errors.append(err("consumables", i, "id", f"道具表 id 重复：{cid}（第 {seen_con_ids[cid] + 1} 行与第 {i + 1} 行）"))
        else:
            seen_con_ids[cid] = i

        binds = {}
        for pair in CONSUMABLE_PAIRS:
            b = _bind_pair(errors, "consumables", i, raw, pair, label, loc_by_key, loc_by_zh)
            binds[pair["zhField"]] = b
            if b["ok"]:
                if is_blank(b["zh"]):
                    errors.append(err("consumables", i, pair["zhField"], f"{label}：{pair['zhRequired']}（本地化 key={b['key']} 的中文为空）"))
                if is_blank(b["en"]):
                    errors.append(err("consumables", i, pair["enField"], f"{label}：{pair['enRequired']}（本地化 key={b['key']} 的英文为空）"))

        if is_blank(raw.get("tag")):
            errors.append(err("consumables", i, "tag", label + "：tag 不能为空"))
        bc = to_int(raw.get("baseCost"))
        if bc is None or bc <= 0:
            errors.append(err("consumables", i, "baseCost", label + "：基础成本 baseCost 必须为正整数"))

        cons_out.append({
            "id": cid, "name": binds["name"]["zh"], "tag": to_text(raw.get("tag")), "desc": binds["desc"]["zh"], "baseCost": bc,
        })

    for cid in CONSUMABLE_IDS:
        if cid not in seen_con_ids:
            errors.append(err("consumables", None, "id", f"道具表缺少 id：{cid}（两项不可新增或删除）"))

    if errors:
        return {"errors": errors, "files": None}

    loc_out = [{"key": e["key"], "zh": e["zh"], "en": e["en"]} for e in loc_entries]
    return {
        "errors": [],
        "files": {
            "catalog": json.dumps({"items": items_out}, ensure_ascii=False, indent=2) + "\n",
            "config": json.dumps({"expectedAmount": expected_amount, "categories": cats_out, "rarities": rarities_out, "upgrades": ups_out, "consumables": cons_out}, ensure_ascii=False, indent=2) + "\n",
            "localization": json.dumps({"entries": loc_out}, ensure_ascii=False, indent=2) + "\n",
        },
        "counts": {
            "items": len(items_out),
            "categories": len(cats_out),
            "expectedAmount": expected_amount,
            "upgrades": len(ups_out),
            "consumables": len(cons_out),
            "localizationEntries": len(loc_out),
        },
    }


# ===================== 磁盘读写 / 工作区 =====================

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


def make_workspace(paths: dict, builtin_keys: list[str], translation_memory: list[dict]) -> dict:
    """读取磁盘三份文件，按「表内中文 == localization.zh」建立稳定 key 绑定，返回带 meta/glyphMap/memory 的工作区（不含 git）。

    rarities 缺失（旧 schema）→ 默认 4 行；物品的 accent/sub 一律按星级表派生（忽略磁盘不一致值，不报错）。
    """
    cat = read_json_or_error(paths["catalog"], "物品表 catalog.json")
    cfg = read_json_or_error(paths["config"], "强化/道具表 game-config.json")
    loc = read_json_or_error(paths["localization"], "本地化表 localization.json")
    return workspace_from_docs(cat, cfg, loc, builtin_keys, translation_memory, paths)


def workspace_from_docs(cat, cfg, loc, builtin_keys, translation_memory=None, paths=None) -> dict:
    """与 make_workspace 同口径，但直接接收已解析的三份 JSON（HEAD 基线也用它归一化）。"""
    translation_memory = translation_memory or []
    if not isinstance(cat, dict) or not isinstance(cat.get("items"), list):
        raise ValueError('catalog.json 结构应为 {"items": [...]}')
    if not isinstance(cfg, dict) or not isinstance(cfg.get("upgrades"), list) or not isinstance(cfg.get("consumables"), list):
        raise ValueError('game-config.json 结构应为 {"upgrades": [...], "consumables": [...]}')
    if not isinstance(loc, dict) or not isinstance(loc.get("entries"), list):
        raise ValueError('localization.json 结构应为 {"entries": [{"key": "...", "zh": "...", "en": "..."}]}')

    raw_rarities = cfg.get("rarities") if "rarities" in cfg else None
    if raw_rarities is None:
        rarities_ws = [dict(r) for r in DEFAULT_RARITIES]
    elif not isinstance(raw_rarities, list):
        raise ValueError('game-config.json 的 rarities 必须为数组（4 行：rarity 3/4/5/6）')
    else:
        rarities_ws = []
        for i, rr in enumerate(raw_rarities):
            if not isinstance(rr, dict):
                raise ValueError(f"game-config.json rarities 第 {i + 1} 项不是对象")
            rarities_ws.append({
                "rarity": rr.get("rarity"), "accent": rr.get("accent"), "sub": rr.get("sub"),
                "baseWeight": rr.get("baseWeight"), "priceWeightExponent": rr.get("priceWeightExponent"),
            })
    rarity_colors: dict[int, dict] = {}
    for rr in rarities_ws:
        rv = to_int(rr.get("rarity"))
        if rv is not None and rv not in rarity_colors:
            rarity_colors[rv] = {"accent": to_text(rr.get("accent")).upper(), "sub": to_text(rr.get("sub")).upper()}

    raw_cats = cfg.get("categories")
    if not isinstance(raw_cats, list):
        raise ValueError('game-config.json 缺少 categories 数组（v0.2.12 类别表）')
    categories_ws: list[dict] = []
    cat_by_id: dict[str, dict] = {}
    cat_by_zh: dict[str, dict] = {}
    for ci, cr in enumerate(raw_cats):
        if not isinstance(cr, dict):
            raise ValueError(f"game-config.json categories 第 {ci + 1} 项不是对象")
        cw = {"id": to_text(cr.get("id")), "zh": to_text(cr.get("zh")), "en": to_text(cr.get("en"))}
        categories_ws.append(cw)
        if cw["id"] and cw["id"] not in cat_by_id:
            cat_by_id[cw["id"]] = cw
        if cw["zh"] and cw["zh"] not in cat_by_zh:
            cat_by_zh[cw["zh"]] = cw

    loc_entries: list[dict] = []
    loc_by_key: dict[str, dict] = {}
    loc_by_zh: dict[str, dict] = {}
    for i, raw in enumerate(loc["entries"]):
        if not isinstance(raw, dict):
            raise ValueError(f"localization.json entries 第 {i + 1} 项不是对象")
        key = to_text(raw.get("key")) if ("key" in raw and raw.get("key") is not None) else to_text(raw.get("zh"))
        entry = {"key": key, "zh": to_text(raw.get("zh")), "en": to_text(raw.get("en"))}
        loc_entries.append(entry)
        if key not in loc_by_key:
            loc_by_key[key] = entry
        if entry["zh"] not in loc_by_zh:
            loc_by_zh[entry["zh"]] = entry

    def bind_keys(table, i, raw, pairs):
        """返回 (keys, texts)：keys 用于 GET 输出；texts 为绑定的 zh/en。匹配失败报错。"""
        keys = {}
        texts = {}
        for pair in pairs:
            k = raw.get(pair["keyField"])
            entry = loc_by_key.get(k) if isinstance(k, str) else None
            if entry is None:
                zh = to_text(raw.get(pair["zhField"]))
                entry = loc_by_zh.get(zh)
            if entry is None:
                row_id = to_text(raw.get("id"))
                raise ValueError(
                    f"无法建立绑定：{TABLE_LABELS[table]}第 {i + 1} 行" + (f"（{row_id}）" if row_id else "") +
                    f"的 {pair['zhField']} 中文「{to_text(raw.get(pair['zhField']))}」在 localization.json 中找不到对应 zh（或给了不存在的 {pair['keyField']}）"
                )
            keys[pair["keyField"]] = entry["key"]
            texts[pair["zhField"]] = entry["zh"]
            texts[pair["enField"]] = entry["en"]
        return keys, texts

    items_ws = []
    for i, raw in enumerate(cat["items"]):
        if not isinstance(raw, dict):
            raise ValueError(f"catalog.json items 第 {i + 1} 项不是对象")
        keys, texts = bind_keys("items", i, raw, ITEM_PAIRS)
        cat_id = to_text(raw.get("categoryId"))
        cat_row = cat_by_id.get(cat_id) if cat_id else cat_by_zh.get(to_text(raw.get("category")))
        if cat_row is None:
            raise ValueError(f"无法建立类别引用：物品表第 {i + 1} 行" + (f"（{to_text(raw.get('id'))}）" if raw.get("id") else "") + f" 的 categoryId「{cat_id}」在 game-config categories 中找不到")
        cat_id = cat_row["id"]
        colors = rarity_colors.get(to_int(raw.get("rarity")))
        # 只认星级表派生值：磁盘 catalog 里与星级表不一致的 accent/sub 直接忽略（不报错）。
        accent = colors["accent"] if colors else to_text(raw.get("accent"))
        sub = colors["sub"] if colors else to_text(raw.get("sub"))
        row = {
            "id": raw.get("id"), "rarity": raw.get("rarity"),
            "name": texts["name"], "categoryId": cat_id, "category": cat_row["zh"], "basePrice": raw.get("basePrice"),
            "price_unchanged": to_bool(raw.get("price_unchanged", False)),
            "desc": texts["desc"], "glyph": raw.get("glyph"), "accent": accent, "sub": sub,
            "icon": to_text(raw.get("icon")),
            "nameKey": keys["nameKey"], "descKey": keys["descKey"],
            "nameEn": texts["nameEn"], "descEn": texts["descEn"],
        }
        items_ws.append(row)

    ups_ws = []
    for i, raw in enumerate(cfg["upgrades"]):
        if not isinstance(raw, dict):
            raise ValueError(f"game-config.json upgrades 第 {i + 1} 项不是对象")
        keys, texts = bind_keys("upgrades", i, raw, UPGRADE_PAIRS)
        row = {
            "id": raw.get("id"), "name": texts["name"], "tag": raw.get("tag"), "desc": texts["desc"],
            "maxLevel": raw.get("maxLevel"), "baseCost": raw.get("baseCost"), "costScale": raw.get("costScale"), "step": raw.get("step"),
            "nameKey": keys["nameKey"], "descKey": keys["descKey"], "nameEn": texts["nameEn"], "descEn": texts["descEn"],
        }
        ups_ws.append(row)

    cons_ws = []
    for i, raw in enumerate(cfg["consumables"]):
        if not isinstance(raw, dict):
            raise ValueError(f"game-config.json consumables 第 {i + 1} 项不是对象")
        keys, texts = bind_keys("consumables", i, raw, CONSUMABLE_PAIRS)
        row = {
            "id": raw.get("id"), "name": texts["name"], "tag": raw.get("tag"), "desc": texts["desc"], "baseCost": raw.get("baseCost"),
            "nameKey": keys["nameKey"], "descKey": keys["descKey"], "nameEn": texts["nameEn"], "descEn": texts["descEn"],
        }
        cons_ws.append(row)

    return {
        "schemaVersion": 2,
        "catalog": {"items": items_ws},
        "config": {"expectedAmount": cfg.get("expectedAmount", 1), "categories": categories_ws, "rarities": rarities_ws, "upgrades": ups_ws, "consumables": cons_ws},
        "localization": {"entries": loc_entries},
        "glyphMap": dict(GLYPH_MAP, glyphs=list(GLYPH_MAP["glyphs"])),
        "translationMemory": [{"zh": e["zh"], "en": e["en"]} for e in translation_memory],
        "meta": {
            "builtinKeys": list(builtin_keys),
            "paths": {k: str(v) for k, v in (paths or {}).items()},
            "loadedAt": now_iso(),
        },
    }


def workspace_to_payload(ws: dict) -> dict:
    return {"catalog": ws.get("catalog"), "config": ws.get("config"), "localization": ws.get("localization")}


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


def preserve_eol(text: str, path: Path) -> str:
    """沿用现有文件的换行风格（如 CRLF 的 game-config.json），避免无修改回存时整文件换行被改写。"""
    try:
        raw = path.read_bytes()
    except OSError:
        return text
    if b"\r\n" in raw:
        return text.replace("\r\n", "\n").replace("\n", "\r\n")
    return text


# ===================== 清单 / 翻译记忆 / 图集 =====================

def load_builtin_keys(manifest_path: Path) -> tuple[list[str], str | None]:
    if not manifest_path.exists():
        return [], f"找不到内置键清单 {manifest_path}；内置 key 保护将不可用（请重新运行 migrate-v2.py / extract-localization.py 生成）"
    try:
        data = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
        keys = data.get("keys") if isinstance(data, dict) else data
        if not isinstance(keys, list):
            return [], f"内置键清单格式无效：{manifest_path}（应为 {{\"keys\": [...]}}）"
        out: list[str] = []
        for k in keys:
            if isinstance(k, str) and k not in out:
                out.append(k)
        return out, None
    except Exception as exc:
        return [], f"读取内置键清单失败：{exc}"


def load_translation_memory(memory_path: Path) -> tuple[list[dict], str | None]:
    if not memory_path.exists():
        return [], f"找不到翻译记忆 {memory_path}；英文同步按钮将始终提示未找到（请运行 migrate-v2.py 生成）"
    try:
        raw = json.loads(memory_path.read_text(encoding="utf-8-sig"))
    except Exception as exc:
        return [], f"读取翻译记忆失败：{exc}"
    pairs: list = []
    if isinstance(raw, list):
        pairs = raw
    elif isinstance(raw, dict) and isinstance(raw.get("entries"), list):
        pairs = raw["entries"]
    elif isinstance(raw, dict):
        pairs = [{"zh": k, "en": v} for k, v in raw.items()]
    ordered: dict[str, str] = {}
    for e in pairs:
        if isinstance(e, dict) and isinstance(e.get("zh"), str) and isinstance(e.get("en"), str):
            if e["zh"].strip() and e["en"].strip():
                ordered[e["zh"]] = e["en"]
    return [{"zh": zh, "en": en} for zh, en in ordered.items()], None


# ===================== Git 基线 / 提交 =====================

class GitError(RuntimeError):
    pass


def _git_env():
    env = os.environ.copy()
    env["GIT_TERMINAL_PROMPT"] = "0"
    return env


def run_git(project_root: Path, args: list[str], timeout: int = 30) -> subprocess.CompletedProcess:
    """通过参数列表调用 git（绝不 shell=True）；返回 CompletedProcess(bytes stdout/stderr)。"""
    try:
        return subprocess.run(
            ["git", "-C", str(project_root)] + list(args),
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            timeout=timeout,
            env=_git_env(),
        )
    except FileNotFoundError as exc:
        raise GitError("找不到 git 命令（请安装 Git 并加入 PATH）") from exc
    except subprocess.TimeoutExpired as exc:
        raise GitError("git 命令执行超时") from exc


def _git_text(proc: subprocess.CompletedProcess) -> tuple[str, str]:
    return (
        (proc.stdout or b"").decode("utf-8", "replace").strip(),
        (proc.stderr or b"").decode("utf-8", "replace").strip(),
    )


def _git_show_bytes(project_root: Path, rel: str):
    try:
        r = run_git(project_root, ["show", "HEAD:" + rel])
    except GitError:
        return None
    if r.returncode != 0:
        return None
    return r.stdout


def get_git_status(project_root: Path) -> dict:
    """读取当前分支 / HEAD / 三份数据文件的 HEAD 基线（旧 schema 原样返回，由前端兼容）。"""
    info = {
        "available": False,
        "reason": None,
        "branch": None,
        "head": None,
        "baseline": None,
        "repoRoot": None,
        "files": list(DATA_RELS.values()),
        "upstream": None,
        "hasUpstream": False,
        "ahead": None,
    }
    try:
        r = run_git(project_root, ["rev-parse", "--is-inside-work-tree"])
        out, err = _git_text(r)
        if r.returncode != 0 or out != "true":
            info["reason"] = "当前工程目录不是 Git 仓库（或 git 不可用）" + (("：" + err) if err else "")
            return info
        r = run_git(project_root, ["rev-parse", "--show-toplevel"])
        top, _ = _git_text(r)
        info["repoRoot"] = top or None
        r = run_git(project_root, ["rev-parse", "--abbrev-ref", "HEAD"])
        branch, _ = _git_text(r)
        info["branch"] = branch if r.returncode == 0 and branch else None
        r = run_git(project_root, ["rev-parse", "HEAD"])
        head_hash, _ = _git_text(r)
        if r.returncode != 0 or not head_hash:
            info["reason"] = "Git 仓库还没有任何提交（HEAD 不存在）"
            return info
        r = run_git(project_root, ["log", "-1", "--format=%s", "HEAD"])
        msg, _ = _git_text(r)
        info["head"] = {"hash": head_hash, "short": head_hash[:7], "message": msg}
        baseline = {}
        missing = []
        for key, rel in DATA_RELS.items():
            raw = _git_show_bytes(project_root, rel)
            if raw is None:
                missing.append(rel)
                continue
            try:
                baseline[key] = json.loads(raw.decode("utf-8-sig"))
            except Exception:
                missing.append(rel + "（JSON 解析失败）")
        if missing:
            info["reason"] = "HEAD 中缺少可用的配表数据文件：" + "、".join(missing)
            return info
        info["baseline"] = baseline
        # 上游 / 待推送数量（ahead>0 时前端显示「推送到远端」可点）
        r = run_git(project_root, ["rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{u}"])
        upstream, _ = _git_text(r)
        if r.returncode == 0 and upstream:
            info["upstream"] = upstream
            info["hasUpstream"] = True
            r = run_git(project_root, ["rev-list", "--count", upstream + "..HEAD"])
            count_text, _ = _git_text(r)
            if r.returncode == 0 and count_text.isdigit():
                info["ahead"] = int(count_text)
        info["available"] = True
        return info
    except GitError as exc:
        info["reason"] = str(exc)
        return info
    except Exception as exc:
        info["reason"] = "读取 Git 状态失败：" + str(exc)
        return info


def git_push_current(project_root: Path, timeout: int = 60) -> tuple[bool, str | None]:
    """把当前分支 push 到已配置的 upstream（普通 git push，不 force、不 pull/rebase）。"""
    st = get_git_status(project_root)
    if not st.get("available"):
        return False, "无法推送：" + (st.get("reason") or "Git 不可用")
    if not st.get("hasUpstream") or not st.get("upstream"):
        return False, "当前分支未配置 upstream（上游分支），无法 push；请先设置 upstream（如 git push -u origin main）"
    try:
        proc = run_git(project_root, ["push"], timeout=timeout)
    except GitError as exc:
        return False, str(exc) or "git push 失败"
    out, err = _git_text(proc)
    if proc.returncode != 0:
        detail = (err or out or f"exit code {proc.returncode}").strip()
        return False, "git push 失败：" + detail
    return True, None


def changed_data_files(project_root: Path, paths: dict) -> list[str]:
    """比较磁盘三份数据文件与 HEAD 内容，返回有变化的相对路径列表。"""
    changed = []
    for key, rel in DATA_RELS.items():
        head_bytes = _git_show_bytes(project_root, rel)
        if head_bytes is None:
            continue
        try:
            cur = Path(paths[key]).read_bytes()
        except OSError:
            continue
        if cur != head_bytes:
            changed.append(rel)
    return changed


# ===================== deepseek-flash AI（唯一允许的模型） =====================

class AiError(RuntimeError):
    def __init__(self, message: str, status: int = 502):
        super().__init__(message)
        self.status = status


def read_deepseek_api_key() -> str:
    """DEEPSEEK_API_KEY：环境变量优先，其次 ~/.dsh/.credentials.yaml（只读，绝不打印/写日志）。"""
    env = os.environ.get("DEEPSEEK_API_KEY", "").strip()
    if env:
        return env
    try:
        text = (Path.home() / ".dsh" / ".credentials.yaml").read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return ""
    m = re.search(r"(?m)^\s*DEEPSEEK_API_KEY\s*:\s*(.+?)\s*$", text)
    if not m:
        return ""
    value = m.group(1).strip()
    if len(value) >= 2 and value[0] == value[-1] and value[0] in "\"'":
        value = value[1:-1]
    return value.strip()


def ds_chat(messages: list[dict], *, max_tokens: int, temperature: float, timeout: int) -> str:
    """调用网关 /chat/completions；模型永远只用 deepseek-flash。"""
    key = read_deepseek_api_key()
    if not key:
        raise AiError("未配置 DEEPSEEK_API_KEY（环境变量或 ~/.dsh/.credentials.yaml）", 503)
    base = (os.environ.get("DS_GATEWAY_URL") or AI_GATEWAY_DEFAULT).rstrip("/")
    payload = {
        "model": AI_MODEL,
        "messages": messages,
        "reasoning_effort": "high",
        "max_tokens": max_tokens,
        "temperature": temperature,
    }
    request = urllib.request.Request(
        base + "/chat/completions",
        data=json.dumps(payload, ensure_ascii=False).encode("utf-8"),
        headers={"Content-Type": "application/json", "Authorization": "Bearer " + key},
        method="POST",
    )
    try:
        with urllib.request.urlopen(request, timeout=timeout) as resp:
            raw = resp.read()
    except urllib.error.HTTPError as exc:
        raise AiError(f"deepseek-flash 网关返回 HTTP {exc.code}，请稍后重试", 502) from exc
    except (urllib.error.URLError, TimeoutError, OSError) as exc:
        raise AiError("deepseek-flash 网关请求超时或连接失败，请重试", 504) from exc
    try:
        data = json.loads(raw.decode("utf-8"))
        choices = data.get("choices") if isinstance(data, dict) else None
        choice = choices[0] if isinstance(choices, list) and choices and isinstance(choices[0], dict) else {}
        message = choice.get("message")
        content = message.get("content") if isinstance(message, dict) else None
        finish_reason = choice.get("finish_reason")
    except Exception as exc:
        raise AiError("deepseek-flash 返回了无法解析的响应，请重试", 502) from exc
    return (content if isinstance(content, str) else ""), finish_reason


AI_TRANSLATE_SYSTEM = (
    "你是游戏本地化译者。请把用户给出的简体中文游戏文本译成自然、简洁的英文，保留原意、数字、换行与专有名词；"
    "只输出英文译文本身，不要解释、不要加引号、不要 Markdown、不要任何额外文字。"
)

AI_ICON_SYSTEM = """你是“亿万娃娃屋”配表工坊的图标设计师。请根据用户提供的物品资料，只输出一个完整、可直接渲染的 SVG 文档（从 <svg 开始到 </svg> 结束），不要 Markdown 代码围栏，不要解释，不要任何 SVG 之外的文字。

硬性要求：
- 根 <svg> 必须带 xmlns="http://www.w3.org/2000/svg"、viewBox="0 0 512 512"、width="512"、height="512"。
- **透明背景是硬性要求**：画布背景必须完全透明，只画物品主体这一枚独立贴纸图标。禁止铺任何整幅背景色/背景渐变/奶油底，禁止背景大圆、色块、光斑、圆点、星星、彩带、云、地面、投影、相框等背景装饰；不要添加与物品主体无关的装饰元素。根 <svg> 不要写 background 样式/属性，不要用覆盖画布的 <rect>/<path> 作底。四周保留透明空白；主体居中、约占画面 80%，轮廓清晰、易读。
- 风格：只作用于物品主体本身——明亮奶油草莓游园会的可爱扁平贴纸风；暖可可棕粗描边；粉彩配色（草莓粉、薄荷、奶黄、浅紫、天蓝、蜜桃）；主体内部可有柔和高光、浅阴影、细腻渐变；认真设计，精细但保持可读性，不吝啬 SVG 代码。
- 物品名称、类别、星级、完整中文描述、当前 glyph（仅作参考）和星级主色/深色都要纳入设计考量；造型需让玩家一眼看出物品是什么。物品主体可以带奶白色贴纸描边，但贴纸外必须是透明。
- 可以使用 defs、linearGradient、radialGradient、clipPath、path、circle、ellipse、rect、polygon、polyline、line、g、use、mask、filter 等；只使用内部引用（如 url(#id)、href="#id"）。
- 画面中禁止出现任何文字、字母、数字、水印或相框；禁止 <script>、<foreignObject>、<image>、任何 on* 事件属性、javascript:、外部 href 或 url(http...)。不要使用 <rect> 铺满画布当作背景（这里没有背景，只有透明画布上的物品主体）。
- 只输出 SVG，不要说明自己做了什么。"""


def mock_translate(text: str) -> str:
    """CONFIG_EDITOR_AI_MOCK=1 时的确定性翻译占位（不触网，不调用任何模型）。"""
    m = re.fullmatch(r"新物品 (\d+)", text)
    if m:
        return "New Item " + m.group(1)
    m = re.fullmatch(r"新类别 (\d+)", text)
    if m:
        return "New Category " + m.group(1)
    m = re.fullmatch(r"新物品 (\d+) 的占位描述。", text)
    if m:
        return "Placeholder description for New Item " + m.group(1) + "."
    if text == "开始游戏":
        return "Start Game"
    return "[EN] " + text


def extract_svg(content: str) -> str:
    """从模型 content 中提取 <svg>...</svg>，做安全清理与 viewBox 归一；不合规直接拒绝。"""
    m = re.search(r"<svg\b[^>]*>.*?</svg\s*>", content or "", re.S | re.I)
    if not m:
        raise AiError("deepseek-flash 图标生成未完成（模型未返回完整 SVG），请重试", 502)
    svg = m.group(0).strip()
    forbidden = [
        (r"<\s*script\b", "<script>"), (r"<\s*foreignObject\b", "<foreignObject>"),
        (r"<\s*image\b", "<image>"), (r"<\s*(?:iframe|object|embed|audio|video|form|meta|link)\b", "不允许的嵌入标签"),
        (r"\son[a-z]+\s*=", "on* 事件属性"), (r"javascript\s*:", "javascript:"),
        (r"(?:href|src)\s*=\s*[\"']\s*(?!#)", "外部 href/src"),
        (r"url\(\s*[\"']?\s*(?!#)", "外部 url(...)"),
        (r"<!\s*(?:DOCTYPE|ENTITY)\b", "DOCTYPE/ENTITY"),
    ]
    for pattern, label in forbidden:
        if re.search(pattern, svg, re.I):
            raise AiError("deepseek-flash 输出的 SVG 未通过安全检查（含 " + label + "），请重试", 502)
    head_match = re.search(r"<svg\b[^>]*>", svg, re.S | re.I)
    if not head_match:
        raise AiError("deepseek-flash 输出的 SVG 缺少根标签，请重试", 502)
    head = head_match.group(0)
    vb = re.search(r"viewBox\s*=\s*[\"']([^\"']*)[\"']", head, re.I)
    if vb:
        parts = []
        for token in re.split(r"[\s,]+", vb.group(1).strip()):
            if token == "":
                continue
            try:
                parts.append(float(token))
            except ValueError as exc:
                raise AiError("deepseek-flash 输出的 SVG viewBox 无法归一，请重试", 502) from exc
        if len(parts) != 4 or not all(math.isfinite(x) for x in parts) or abs(parts[0]) > 1e-9 or abs(parts[1]) > 1e-9 or parts[2] <= 0 or parts[3] <= 0:
            raise AiError("deepseek-flash 输出的 SVG viewBox 无法归一（需 0 0 512 512），请重试", 502)
        new_head = re.sub(r"viewBox\s*=\s*[\"'][^\"']*[\"']", 'viewBox="0 0 512 512"', head, count=1, flags=re.I)
    else:
        new_head = head[:4] + ' viewBox="0 0 512 512"' + head[4:]
    svg = svg[:head_match.start()] + new_head + svg[head_match.end():]
    return svg


def find_browser() -> str | None:
    """与 verify.cjs 的 findChrome 同口径（另支持 EDGE 环境变量）。"""
    candidates = [
        os.environ.get("CHROME_PATH"), os.environ.get("EDGE"),
        "C:/Program Files/Google/Chrome/Application/chrome.exe",
        "C:/Program Files (x86)/Google/Chrome/Application/chrome.exe",
        "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
        "C:/Program Files/Microsoft/Edge/Application/msedge.exe",
        "/usr/bin/google-chrome", "/usr/bin/chromium", "/usr/bin/chromium-browser",
        "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
    ]
    for candidate in candidates:
        if candidate and Path(candidate).is_file():
            return candidate
    return None


def render_svg_to_png(svg: str) -> bytes:
    """本地无头 Chrome/Edge 以透明页面渲染内联 SVG → 保留 alpha 的 384×384 PNG（不用 PyMuPDF）。
    图标必须是透明底的主体贴纸（与 48 个图集图标同口径）；若仍烤出不透明整幅背景直接 502 请重试。"""
    browser = find_browser()
    if not browser:
        raise AiError("找不到本机 Chrome/Edge，无法渲染 SVG 图标（可设置 CHROME_PATH）", 500)
    tempdir = Path(tempfile.mkdtemp(prefix="config-editor-icon-"))
    try:
        html_path = tempdir / "icon.html"
        shot_path = tempdir / "icon.png"
        out_path = tempdir / "icon_alpha.png"
        html = (
            '<!doctype html><html><head><meta charset="utf-8"><style>'
            "html,body{width:384px;height:384px;margin:0;background:transparent;overflow:hidden}"
            "svg{width:384px!important;height:384px!important;display:block}"
            "</style></head><body>" + svg + "</body></html>"
        )
        html_path.write_text(html, encoding="utf-8")
        profile = tempdir / "profile"
        cmd = [
            browser, "--headless=new", "--disable-gpu", "--hide-scrollbars",
            "--force-device-scale-factor=1", "--window-size=384,384",
            "--no-first-run", "--no-default-browser-check", "--disable-extensions",
            "--default-background-color=00000000",
            "--user-data-dir=" + str(profile),
            "--screenshot=" + str(shot_path), html_path.resolve().as_uri(),
        ]
        try:
            proc = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=120)
        except subprocess.TimeoutExpired as exc:
            raise AiError("deepseek-flash 图标渲染超时，请重试", 504) from exc
        if not shot_path.is_file() or not shot_path.read_bytes().startswith(PNG_SIGNATURE):
            raise AiError("deepseek-flash 图标渲染失败，请重试", 502)
        try:
            from PIL import Image
        except Exception as exc:  # pragma: no cover - 环境依赖
            raise AiError("缺少 Pillow，无法处理渲染结果的透明通道", 500) from exc
        with Image.open(shot_path) as im:
            rgba = im.convert("RGBA").resize((384, 384), Image.Resampling.LANCZOS)
            alpha = rgba.getchannel("A")
            if alpha.getbbox() is None:
                raise AiError("deepseek-flash 图标渲染结果完全透明，请重试", 502)
            w, h = rgba.size
            if any(alpha.getpixel(pt) >= 32 for pt in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1))):
                raise AiError("deepseek-flash 图标仍带不透明背景（四角未透明）；只允许透明底主体图，请重试", 502)
            hist = alpha.histogram()
            clear_ratio = sum(hist[:16]) / float(w * h)
            if clear_ratio < 0.05:
                raise AiError("deepseek-flash 图标透明背景面积过小（疑似仍带背景/底色），请重试", 502)
            rgba.save(out_path, format="PNG", optimize=True)
        png = out_path.read_bytes()
        if not png.startswith(PNG_SIGNATURE):
            raise AiError("deepseek-flash 图标保存失败（PNG 无效），请重试", 502)
        if len(png) > MAX_ICON_BYTES:
            raise AiError("deepseek-flash 图标 PNG 超过 512KB，请重试", 502)
        return png
    finally:
        shutil.rmtree(tempdir, ignore_errors=True)


def ai_icon_failure_marker(data: dict) -> bool:
    for key in ("name", "category", "desc", "glyph"):
        if isinstance(data.get(key), str) and "__AI_FAIL__" in data[key]:
            return True
    return False


# ===================== 按逻辑表部分提交：只应用所选表的最终三文件 =====================

def _baseline_is_v2(baseline: dict) -> bool:
    cfg = baseline.get("config") if isinstance(baseline, dict) else None
    loc = baseline.get("localization") if isinstance(baseline, dict) else None
    if not isinstance(cfg, dict) or not isinstance(cfg.get("rarities"), list) or not isinstance(cfg.get("categories"), list):
        return False
    if not isinstance(loc, dict) or not isinstance(loc.get("entries"), list):
        return False
    for e in loc["entries"]:
        if not isinstance(e, dict) or not isinstance(e.get("key"), str) or e.get("key") == "":
            return False
    return True


def _ws_owner_tables(ws: dict) -> dict:
    """key → 引用它的 owning 表集合（items / upgrades / consumables）。"""
    owners: dict[str, set] = {}
    catalog = ws.get("catalog") if isinstance(ws.get("catalog"), dict) else {}
    config = ws.get("config") if isinstance(ws.get("config"), dict) else {}
    rows_by_table = {
        "items": catalog.get("items") or [],
        "upgrades": config.get("upgrades") or [],
        "consumables": config.get("consumables") or [],
    }
    key_fields = {
        "items": ("nameKey", "descKey"),
        "upgrades": ("nameKey", "descKey"),
        "consumables": ("nameKey", "descKey"),
    }
    for table, fields in key_fields.items():
        rows = rows_by_table.get(table) or []
        for row in rows:
            for field in fields:
                key = row.get(field)
                if isinstance(key, str) and key:
                    owners.setdefault(key, set()).add(table)
    return owners


def build_partial_commit_plan(baseline: dict, cur_ws: dict, selected: list[str], builtin_keys: list[str]) -> dict:
    """依据 HEAD 基线与当前工作区，构造“只应用所选逻辑表”的最终三文件（尚未校验）。

    返回 {"errors": [...], "files": {...}}；errors 非空时 files 为 None。
    """
    if not _baseline_is_v2(baseline):
        return {"errors": [err(None, None, None, "当前 HEAD 基线为旧 schema（缺少稳定 key 或星级表），暂不支持按表部分提交；请先完整提交一次（不传 tables）")], "files": None}
    try:
        base_ws = workspace_from_docs(
            json.loads(json.dumps(baseline["catalog"])),
            json.loads(json.dumps(baseline["config"])),
            json.loads(json.dumps(baseline["localization"])),
            builtin_keys, [], None,
        )
    except ValueError as exc:
        return {"errors": [err(None, None, None, "无法解析 HEAD 基线：" + str(exc))], "files": None}
    sel = set(selected)
    base_owner = _ws_owner_tables(base_ws)
    cur_owner = _ws_owner_tables(cur_ws)
    all_owner: dict[str, set] = {}
    for owners in (base_owner, cur_owner):
        for key, tables in owners.items():
            all_owner.setdefault(key, set()).update(tables)

    def use_current(key: str) -> bool:
        owners = all_owner.get(key, set())
        if owners:
            return bool(owners & sel)
        return "localization" in sel

    cur_loc = {e["key"]: e for e in cur_ws["localization"]["entries"]}
    base_loc = base_ws["localization"]["entries"]
    base_keys = {e["key"] for e in base_loc}
    final_loc: list[dict] = []
    for be in base_loc:
        if use_current(be["key"]):
            if be["key"] in cur_loc:
                final_loc.append(dict(cur_loc[be["key"]]))
        else:
            final_loc.append(dict(be))
    for ce in cur_ws["localization"]["entries"]:
        if ce["key"] in base_keys:
            continue
        if use_current(ce["key"]):
            final_loc.append(dict(ce))

    final_items = cur_ws["catalog"]["items"] if "items" in sel else base_ws["catalog"]["items"]
    final_expected = cur_ws["config"].get("expectedAmount", 1) if "settings" in sel else base_ws["config"].get("expectedAmount", 1)
    final_categories = cur_ws["config"]["categories"] if "categories" in sel else base_ws["config"]["categories"]
    final_rarities = cur_ws["config"]["rarities"] if "rarities" in sel else base_ws["config"]["rarities"]
    final_ups = cur_ws["config"]["upgrades"] if "upgrades" in sel else base_ws["config"]["upgrades"]
    final_cons = cur_ws["config"]["consumables"] if "consumables" in sel else base_ws["config"]["consumables"]
    payload = {
        "catalog": {"items": [dict(r) for r in final_items]},
        "config": {
            "expectedAmount": final_expected,
            "categories": [dict(r) for r in final_categories],
            "rarities": [dict(r) for r in final_rarities],
            "upgrades": [dict(r) for r in final_ups],
            "consumables": [dict(r) for r in final_cons],
        },
        "localization": {"entries": final_loc},
    }
    result = prepare_save(payload, builtin_keys)
    if result["errors"]:
        return {"errors": result["errors"], "files": None}
    return {"errors": [], "files": result["files"]}


# ===================== HTTP 服务 =====================

class ConfigEditorServer(ThreadingHTTPServer):
    allow_reuse_address = True
    daemon_threads = True

    def __init__(self, addr, handler, paths: dict, builtin_keys: list[str], translation_memory: list[dict],
                 manifest_path: Path, memory_path: Path, project_root: Path, atlas_path):
        super().__init__(addr, handler)
        self.paths = paths
        self.builtin_keys = builtin_keys
        self.translation_memory = translation_memory
        self.manifest_path = manifest_path
        self.memory_path = memory_path
        self.project_root = project_root
        self.atlas_path = atlas_path
        self.save_lock = threading.Lock()
        self.ai_mock = os.environ.get("CONFIG_EDITOR_AI_MOCK", "") == "1"
        self.ai_mock_fail = os.environ.get("CONFIG_EDITOR_AI_MOCK_FAIL", "") == "1"
        self.ai_cache: dict[str, str] = {}
        self.ai_cache_lock = threading.Lock()


class ConfigEditorHandler(SimpleHTTPRequestHandler):
    server_version = "ConfigEditor/2.0"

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

    def _send_bytes(self, status: int, data: bytes, content_type: str) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        try:
            self.wfile.write(data)
        except (BrokenPipeError, ConnectionResetError):
            pass

    def _read_json_body(self):
        """解析 POST JSON body；失败时已发送响应并返回 None。"""
        content_type = (self.headers.get("Content-Type") or "").lower()
        if "application/json" not in content_type:
            self._send_json(415, {"ok": False, "error": "Content-Type 必须为 application/json"})
            return None
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = 0
        if length <= 0:
            self._send_json(400, {"ok": False, "error": "请求体为空"})
            return None
        if length > MAX_BODY:
            self._send_json(413, {"ok": False, "error": f"请求体过大（上限 {MAX_BODY // (1024 * 1024)}MB）"})
            return None
        try:
            raw = self.rfile.read(length)
        except OSError as exc:
            self._send_json(400, {"ok": False, "error": "读取请求体失败：" + str(exc)})
            return None
        try:
            data = json.loads(raw.decode("utf-8-sig"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            self._send_json(400, {"ok": False, "error": "JSON 解析失败：" + str(exc)})
            return None
        if not isinstance(data, dict):
            self._send_json(400, {"ok": False, "error": "请求体必须为 JSON 对象"})
            return None
        return data

    def _workspace(self) -> dict:
        return make_workspace(self.server.paths, self.server.builtin_keys, self.server.translation_memory)

    def _data_response(self, ws: dict) -> dict:
        resp = {"ok": True}
        resp.update(ws)
        resp["git"] = get_git_status(self.server.project_root)
        resp["server"] = {"appVersion": APP_VERSION, "pid": os.getpid(), "features": list(SERVER_FEATURES)}
        return resp

    def _summary(self, ws: dict, elapsed_ms: int, bytes_map: dict | None = None) -> dict:
        paths = self.server.paths
        if bytes_map is None:
            bytes_map = {k: os.path.getsize(paths[k]) for k in ("catalog", "config", "localization")}
        return {
            "savedAt": now_iso(),
            "elapsedMs": int(elapsed_ms),
            "items": len(ws["catalog"]["items"]),
            "categories": len(ws["config"].get("categories", [])),
            "expectedAmount": ws["config"].get("expectedAmount", 1),
            "rarities": len(ws["config"].get("rarities", [])),
            "upgrades": len(ws["config"]["upgrades"]),
            "consumables": len(ws["config"]["consumables"]),
            "localizationEntries": len(ws["localization"]["entries"]),
            "bytes": bytes_map,
            "totalBytes": sum(bytes_map.values()),
            "paths": {k: str(v) for k, v in paths.items()},
        }

    def do_GET(self):
        parsed = urlparse(self.path)
        path = parsed.path
        if path == "/api/health":
            git = get_git_status(self.server.project_root)
            self._send_json(200, {
                "ok": True,
                "name": "config-editor",
                "version": 2,
                "appVersion": APP_VERSION,
                "features": list(SERVER_FEATURES),
                "schemaVersion": 2,
                "paths": {k: str(v) for k, v in self.server.paths.items()},
                "builtinCount": len(self.server.builtin_keys),
                "memoryCount": len(self.server.translation_memory),
                "atlasAvailable": bool(self.server.atlas_path and Path(self.server.atlas_path).is_file()),
                "aiModel": AI_MODEL,
                "aiMock": bool(self.server.ai_mock),
                "git": {"available": git["available"], "branch": git["branch"], "head": git["head"], "reason": git["reason"]},
                "now": now_iso(),
            })
            return
        if path == "/api/data":
            try:
                ws = self._workspace()
            except ValueError as exc:
                self._send_json(500, {"ok": False, "error": str(exc)})
                return
            self._send_json(200, self._data_response(ws))
            return
        if path == "/api/git/status":
            self._send_json(200, {"ok": True, "git": get_git_status(self.server.project_root)})
            return
        if path == "/api/translation-memory":
            self._send_json(200, {"ok": True, "entries": self.server.translation_memory})
            return
        if path == "/api/glyph-map":
            payload = {"ok": True}
            payload.update(GLYPH_MAP)
            self._send_json(200, payload)
            return
        if path == "/api/atlas.png":
            atlas = Path(self.server.atlas_path) if self.server.atlas_path else None
            if atlas is None or not atlas.is_file():
                self._send_json(404, {"ok": False, "error": "找不到图集文件 Assets/Resources/FairgroundIcons/Treasures.png"})
                return
            try:
                data = atlas.read_bytes()
            except OSError as exc:
                self._send_json(500, {"ok": False, "error": "读取图集失败：" + str(exc)})
                return
            self._send_bytes(200, data, "image/png")
            return
        if path.startswith("/api/"):
            self._send_json(404, {"ok": False, "error": "未找到接口：" + path})
            return
        if path in ("/", ""):
            self.path = "/index.html"
        super().do_GET()

    def do_POST(self):
        parsed = urlparse(self.path)
        if parsed.path == "/api/save":
            self._handle_save()
        elif parsed.path == "/api/commit":
            self._handle_commit()
        elif parsed.path == "/api/push":
            self._handle_push()
        elif parsed.path == "/api/ai/translate":
            self._handle_ai_translate()
        elif parsed.path == "/api/ai/icon":
            self._handle_ai_icon()
        else:
            self._send_json(404, {"ok": False, "error": "未找到接口：" + parsed.path})

    def _handle_save(self):
        payload = self._read_json_body()
        if payload is None:
            return
        with self.server.save_lock:
            started = time.perf_counter()
            result = prepare_save(payload, self.server.builtin_keys)
            if result["errors"]:
                self._send_json(400, {
                    "ok": False,
                    "error": "校验未通过，未写入任何文件",
                    "errors": result["errors"],
                })
                return
            files = {k: preserve_eol(v, self.server.paths[k]) for k, v in result["files"].items()}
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
                ws = self._workspace()
            except ValueError as exc:
                self._send_json(500, {"ok": False, "error": "已写入但回读失败：" + str(exc)})
                return
            bytes_map = {
                "catalog": len(files["catalog"].encode("utf-8")),
                "config": len(files["config"].encode("utf-8")),
                "localization": len(files["localization"].encode("utf-8")),
            }
            elapsed = int(round((time.perf_counter() - started) * 1000))
            summary = self._summary(ws, elapsed, bytes_map)
            resp = self._data_response(ws)
            resp["summary"] = summary
            self._send_json(200, resp)

    def _handle_ai_translate(self):
        body = self._read_json_body()
        if body is None:
            return
        text = body.get("text")
        if not isinstance(text, str) or text.strip() == "":
            self._send_json(400, {"ok": False, "error": "中文不能为空"})
            return
        if self.server.ai_mock:
            if self.server.ai_mock_fail or "__AI_FAIL__" in text:
                self._send_json(502, {"ok": False, "error": "mock 模式：模拟翻译失败，请重试"})
                return
            self._send_json(200, {"ok": True, "en": mock_translate(text).strip(), "text": text,
                                   "model": AI_MODEL, "cached": False, "mock": True})
            return
        with self.server.ai_cache_lock:
            cached = self.server.ai_cache.get(text)
        if cached:
            self._send_json(200, {"ok": True, "en": cached, "text": text, "model": AI_MODEL, "cached": True})
            return
        try:
            content, _finish_reason = ds_chat([
                {"role": "system", "content": AI_TRANSLATE_SYSTEM},
                {"role": "user", "content": text},
            ], max_tokens=AI_TRANSLATE_MAX_TOKENS, temperature=0.4, timeout=AI_TRANSLATE_TIMEOUT)
        except AiError as exc:
            self._send_json(exc.status, {"ok": False, "error": str(exc)})
            return
        except Exception:
            self._send_json(500, {"ok": False, "error": "deepseek-flash 翻译请求失败，请重试"})
            return
        en = (content or "").strip()
        if en == "":
            self._send_json(502, {"ok": False, "error": "deepseek-flash 返回空译文，请重试"})
            return
        with self.server.ai_cache_lock:
            self.server.ai_cache[text] = en
        self._send_json(200, {"ok": True, "en": en, "text": text, "model": AI_MODEL, "cached": False})

    def _handle_ai_icon(self):
        body = self._read_json_body()
        if body is None:
            return
        fields = {}
        for key in ("name", "category", "desc", "glyph", "accent", "sub"):
            value = body.get(key)
            if not isinstance(value, str) or value.strip() == "":
                self._send_json(400, {"ok": False, "error": "图标请求缺少必要字段：" + key})
                return
            fields[key] = value.strip()
        rarity = to_int(body.get("rarity"))
        if rarity not in RARITIES:
            self._send_json(400, {"ok": False, "error": "图标请求的 rarity 必须为 3–6 的整数"})
            return
        if not HEX_COLOR_RE.match(fields["accent"]) or not HEX_COLOR_RE.match(fields["sub"]):
            self._send_json(400, {"ok": False, "error": "图标请求的 accent / sub 必须为 #RRGGBB 颜色"})
            return
        fields["rarity"] = rarity
        if self.server.ai_mock:
            if self.server.ai_mock_fail or ai_icon_failure_marker(fields):
                self._send_json(502, {"ok": False, "error": "mock 模式：模拟 deepseek-flash 图标生成失败，请重试"})
                return
            try:
                png = ICON_FIXTURE.read_bytes()
            except OSError:
                self._send_json(500, {"ok": False, "error": "找不到 mock 图标 fixture：evidence/fixtures/ds-icon-sample.png"})
                return
            if not png.startswith(PNG_SIGNATURE) or len(png) > MAX_ICON_BYTES:
                self._send_json(500, {"ok": False, "error": "mock 图标 fixture 无效"})
                return
            data_url = ICON_PREFIX + base64.b64encode(png).decode("ascii")
            self._send_json(200, {"ok": True, "dataUrl": data_url, "model": AI_MODEL, "kind": "svg",
                                   "width": 384, "height": 384, "bytes": len(png), "mock": True})
            return
        user_prompt = (
            "物品名称：" + fields["name"] + "\n类别：" + fields["category"] + "\n星级：" + str(rarity) + "★\n"
            "中文描述：" + fields["desc"] + "\n当前 glyph（仅作参考）：" + fields["glyph"] + "\n"
            "星级主色 accent：" + fields["accent"].upper() + "\n星级深色 sub：" + fields["sub"].upper() + "\n"
            "请为这件物品设计一枚 512×512、透明背景的可爱贴纸风图标，只输出完整 SVG。"
        )
        try:
            content, finish_reason = ds_chat([
                {"role": "system", "content": AI_ICON_SYSTEM},
                {"role": "user", "content": user_prompt},
            ], max_tokens=AI_ICON_MAX_TOKENS, temperature=0.4, timeout=AI_ICON_TIMEOUT)
            if finish_reason == "length":
                raise AiError("deepseek-flash 图标生成未完成（finish_reason=length，输出被截断），请重试", 502)
            svg = extract_svg(content)
            png = render_svg_to_png(svg)
        except AiError as exc:
            self._send_json(exc.status, {"ok": False, "error": str(exc)})
            return
        except Exception:
            self._send_json(500, {"ok": False, "error": "deepseek-flash 图标生成失败，请重试"})
            return
        data_url = ICON_PREFIX + base64.b64encode(png).decode("ascii")
        self._send_json(200, {"ok": True, "dataUrl": data_url, "model": AI_MODEL, "kind": "svg",
                               "width": 384, "height": 384, "bytes": len(png)})

    def _handle_push(self):
        """POST /api/push：不 commit，只推送当前分支到 upstream。失败返回 409（无 Git/无 upstream）或 502（push 被拒/网络）。"""
        body = self._read_json_body()
        if body is None:
            return
        root = self.server.project_root
        paths = self.server.paths
        for key, rel in DATA_RELS.items():
            try:
                same = Path(paths[key]).resolve() == (root / rel).resolve()
            except OSError:
                same = False
            if not same:
                self._send_json(409, {"ok": False, "pushed": False, "error": "推送仅支持工程根目录下的标准配表路径；请用 --root 指向仓库根目录"})
                return
        with self.server.save_lock:
            before = get_git_status(root)
            if not before.get("available"):
                self._send_json(409, {"ok": False, "pushed": False, "error": "无法推送：" + (before.get("reason") or "Git 不可用"), "git": before})
                return
            if not before.get("hasUpstream") or not before.get("upstream"):
                self._send_json(409, {"ok": False, "pushed": False, "error": "当前分支未配置 upstream（上游分支），无法 push", "git": before})
                return
            push_ok, push_error = git_push_current(root, timeout=60)
            git_after = get_git_status(root)
            head_hash = (git_after.get("head") or {}).get("hash") or ""
            if not push_ok:
                self._send_json(502, {
                    "ok": False, "pushed": False,
                    "error": push_error or "git push 失败",
                    "head": head_hash, "short": head_hash[:7],
                    "branch": git_after.get("branch"), "git": git_after,
                })
                return
            self._send_json(200, {
                "ok": True, "pushed": True,
                "head": head_hash, "short": head_hash[:7],
                "branch": git_after.get("branch"),
                "upstream": git_after.get("upstream"),
                "ahead": git_after.get("ahead"),
                "git": git_after,
            })

    def _handle_commit(self):
        body = self._read_json_body()
        if body is None:
            return
        message = body.get("message")
        if not isinstance(message, str) or message.strip() == "":
            self._send_json(400, {"ok": False, "error": "提交说明不能为空"})
            return
        message = message.strip()
        if len(message) > MAX_COMMIT_MESSAGE:
            self._send_json(400, {"ok": False, "error": f"提交说明过长（最多 {MAX_COMMIT_MESSAGE} 字）"})
            return
        workspace = body.get("workspace")
        if workspace is not None and not isinstance(workspace, dict):
            self._send_json(400, {"ok": False, "error": "workspace 必须为 JSON 对象"})
            return
        tables_raw = body.get("tables")
        tables = None
        if tables_raw is not None:
            if not isinstance(tables_raw, list):
                self._send_json(400, {"ok": False, "error": "tables 必须为逻辑表 id 数组：items / categories / upgrades / consumables / rarities / localization"})
                return
            bad = [t for t in tables_raw if not isinstance(t, str) or t not in LOGICAL_TABLES]
            if bad:
                self._send_json(400, {"ok": False, "error": "未知的逻辑表：" + "、".join(str(t) for t in bad)})
                return
            selected_set = set(tables_raw)
            if not selected_set:
                self._send_json(400, {"ok": False, "error": "至少选择一张要提交的逻辑表"})
                return
            tables = [t for t in LOGICAL_TABLES if t in selected_set]

        root = self.server.project_root
        paths = self.server.paths
        # 提交只针对仓库根目录下的标准三路径；若用 --catalog 等改到别处则拒绝，避免提交错文件。
        for key, rel in DATA_RELS.items():
            try:
                same = Path(paths[key]).resolve() == (root / rel).resolve()
            except OSError:
                same = False
            if not same:
                self._send_json(400, {"ok": False, "error": "提交仅支持工程根目录下的标准配表数据路径，请用 --root 指向仓库根目录"})
                return

        with self.server.save_lock:
            started = time.perf_counter()
            git_before = get_git_status(root)
            if not git_before.get("available"):
                self._send_json(409, {"ok": False, "error": "无法提交：" + (git_before.get("reason") or "Git 不可用"), "git": git_before})
                return
            saved = False
            files = None
            changed: list[str] = []
            commit_tables: list[str] = list(LOGICAL_TABLES)
            try:
                if workspace is not None:
                    result = prepare_save(workspace, self.server.builtin_keys)
                    if result["errors"]:
                        self._send_json(400, {"ok": False, "error": "校验未通过，未写入任何文件，也未提交", "errors": result["errors"]})
                        return
                    files = {k: preserve_eol(v, paths[k]) for k, v in result["files"].items()}
                    write_three_atomic([
                        (paths["catalog"], files["catalog"]),
                        (paths["config"], files["config"]),
                        (paths["localization"], files["localization"]),
                    ])
                    saved = True
                else:
                    try:
                        ws_now = self._workspace()
                    except ValueError as exc:
                        self._send_json(400, {"ok": False, "error": "校验未通过，未提交：" + str(exc)})
                        return
                    result = prepare_save(workspace_to_payload(ws_now), self.server.builtin_keys)
                    if result["errors"]:
                        self._send_json(400, {"ok": False, "error": "校验未通过，未写入任何文件，也未提交", "errors": result["errors"]})
                        return

                rels = list(DATA_RELS.values())
                if tables is None:
                    # 兼容旧调用：不传 tables = 提交全部有变更的逻辑表（三份文件整体）。
                    changed = changed_data_files(root, paths)
                    if not changed:
                        self._send_json(409, {"ok": False, "error": "没有可提交的配表变更（三份数据与 HEAD 一致）", "git": git_before})
                        return
                    r_add = run_git(root, ["add", "--"] + rels)
                    if r_add.returncode != 0:
                        _, errtxt = _git_text(r_add)
                        raise GitError("git add 失败：" + (errtxt or "未知错误"))
                    r_commit = run_git(root, ["commit", "--only", "-m", message, "--"] + rels)
                    if r_commit.returncode != 0:
                        outtxt, errtxt = _git_text(r_commit)
                        raise GitError("git commit 失败：" + (errtxt or outtxt or "未知错误"))
                    commit_tables = list(LOGICAL_TABLES)
                else:
                    # 按逻辑表部分提交：先按 HEAD 基线 + 当前工作区构造“只应用所选表”的最终三文件。
                    if not _baseline_is_v2(git_before.get("baseline") or {}):
                        self._send_json(409, {"ok": False, "error": "当前 HEAD 基线为旧 schema（缺少稳定 key 或星级表），暂不支持按表部分提交；请先完整提交一次（不传 tables）", "saved": saved, "git": git_before})
                        return
                    cur_ws = self._workspace()
                    plan = build_partial_commit_plan(git_before["baseline"], cur_ws, tables, self.server.builtin_keys)
                    if plan["errors"]:
                        self._send_json(400, {"ok": False, "error": "所选表组合后的最终配置未通过校验，未提交", "errors": plan["errors"], "saved": saved})
                        return
                    final_files = {k: preserve_eol(v, paths[k]) for k, v in plan["files"].items()}
                    head_blobs = {k: _git_show_bytes(root, DATA_RELS[k]) for k in ("catalog", "config", "localization")}
                    changed = [DATA_RELS[k] for k in ("catalog", "config", "localization")
                               if head_blobs[k] is None or final_files[k].encode("utf-8") != head_blobs[k]]
                    if not changed:
                        self._send_json(409, {"ok": False, "error": "所选表没有实际可提交的变更（与 HEAD 对比无差异，未提交）", "saved": saved, "git": git_before})
                        return
                    backups = {k: paths[k].read_bytes() for k in ("catalog", "config", "localization")}
                    try:
                        write_three_atomic([(paths[k], final_files[k]) for k in ("catalog", "config", "localization")])
                        r_commit = run_git(root, ["commit", "--only", "-m", message, "--"] + rels)
                        if r_commit.returncode != 0:
                            outtxt, errtxt = _git_text(r_commit)
                            raise GitError("git commit 失败：" + (errtxt or outtxt or "未知错误"))
                    finally:
                        restore_error = None
                        for k in ("catalog", "config", "localization"):
                            try:
                                _write_bytes_atomic(paths[k], backups[k])
                            except Exception as exc:  # pragma: no cover - 磁盘故障兜底
                                restore_error = exc
                        if restore_error is not None:
                            raise GitError("恢复当前工作区三文件失败：" + str(restore_error))
                    commit_tables = list(tables)
            except GitError as exc:
                self._send_json(500, {
                    "ok": False,
                    "error": str(exc) + ("（数据已保存，但未提交；可修正后重试提交）" if saved else "（数据未写入、未提交）"),
                    "saved": saved,
                })
                return
            except Exception as exc:
                self._send_json(500, {"ok": False, "error": "提交过程失败：" + str(exc), "saved": saved})
                return

            # 本地 commit 已成功：自动 push（失败不影响本地 commit，返回 pushed:false + pushError 供 UI 提示/补救）
            push_ok, push_error = git_push_current(root, timeout=60)
            try:
                ws = self._workspace()
            except ValueError as exc:
                self._send_json(500, {"ok": False, "error": "Git 提交成功但回读数据失败：" + str(exc)})
                return
            git_after = get_git_status(root)
            head_hash = (git_after.get("head") or {}).get("hash") or ""
            commit = {
                "hash": head_hash,
                "short": head_hash[:7],
                "message": message,
                "tables": commit_tables,
                "files": changed,
                "branch": git_after.get("branch"),
                "pushed": bool(push_ok),
            }
            if not push_ok:
                commit["pushError"] = push_error or "git push 失败"
            elapsed = int(round((time.perf_counter() - started) * 1000))
            resp = self._data_response(ws)
            resp["commit"] = commit
            resp["summary"] = self._summary(ws, elapsed)
            resp["saved"] = saved
            self._send_json(200, resp)


# ===================== CLI =====================

def run_check(paths: dict, builtin_keys: list[str], translation_memory: list[dict]) -> int:
    print("校验目标：")
    for k in ("catalog", "config", "localization"):
        print(f"  {k}: {paths[k]}")
    try:
        ws = make_workspace(paths, builtin_keys, translation_memory)
    except ValueError as exc:
        print("校验失败：" + str(exc), file=sys.stderr)
        return 1
    result = prepare_save(workspace_to_payload(ws), builtin_keys)
    if result["errors"]:
        print(f"校验失败：{len(result['errors'])} 项问题")
        for e in result["errors"]:
            print("  - " + e["message"])
        return 1
    print(
        f"校验通过：物品 {len(ws['catalog']['items'])} 条 / 类别 {len(ws['config'].get('categories', []))} 条 / 星级 {len(ws['config'].get('rarities', []))} 条 / 强化 {len(ws['config']['upgrades'])} 条 / "
        f"道具 {len(ws['config']['consumables'])} 条 / 全局配置预期金额 {ws['config'].get('expectedAmount', 1)} 亿 / 本地化 {len(ws['localization']['entries'])} 条"
    )
    return 0


def build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="亿万娃娃屋 · 配表工坊本地服务器 v0.2.15（仅标准库；AI 只用 deepseek-flash）")
    parser.add_argument("--host", default="127.0.0.1", help="监听地址，默认 127.0.0.1（仅本机）")
    parser.add_argument("--port", type=int, default=DEFAULT_PORT, help=f"监听端口，默认 {DEFAULT_PORT}；0 表示自动选空闲端口")
    parser.add_argument("--open", action="store_true", help="启动成功后打开系统默认浏览器")
    parser.add_argument("--root", default=None, help="替代工程根目录（也决定 Git 仓库根）；验证/测试用临时副本时使用")
    parser.add_argument("--catalog", default=None, help="覆盖 catalog.json 路径（默认 <root>/Assets/Resources/Catalog/catalog.json）")
    parser.add_argument("--config", default=None, help="覆盖 game-config.json 路径（默认 <root>/Assets/Resources/Config/game-config.json）")
    parser.add_argument("--localization", default=None, help="覆盖 localization.json 路径（默认 <root>/Assets/Resources/Config/localization.json）")
    parser.add_argument("--builtin-keys", default=None, help="内置键清单路径（默认 tools/config-editor/builtin-keys.json）")
    parser.add_argument("--memory", default=None, help="翻译记忆路径（默认 tools/config-editor/translation-memory.json）")
    parser.add_argument("--atlas", default=None, help="glyph 图集 PNG 路径（默认 <root>/Assets/Resources/FairgroundIcons/Treasures.png，找不到则用真实工程图集）")
    parser.add_argument("--check", action="store_true", help="只校验当前三份文件后退出（不启动服务器、不写盘、不提交）")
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
    memory_path = Path(args.memory).resolve() if args.memory else DEFAULT_MEMORY

    atlas_path = None
    if args.atlas:
        atlas_path = Path(args.atlas).resolve()
    else:
        for cand in (root / DEFAULT_ATLAS_REL, PROJECT_ROOT / DEFAULT_ATLAS_REL):
            if cand.is_file():
                atlas_path = cand
                break

    builtin_keys, warning = load_builtin_keys(manifest_path)
    if warning:
        print("警告：" + warning, file=sys.stderr)
        sys.stderr.flush()
    translation_memory, mem_warning = load_translation_memory(memory_path)
    if mem_warning:
        print("警告：" + mem_warning, file=sys.stderr)
        sys.stderr.flush()

    if args.check:
        return run_check(paths, builtin_keys, translation_memory)

    try:
        server = ConfigEditorServer((args.host, args.port), ConfigEditorHandler, paths, builtin_keys, translation_memory,
                                    manifest_path, memory_path, root, atlas_path)
    except OSError as exc:
        print(f"启动失败：无法监听 {args.host}:{args.port}：{exc}", file=sys.stderr)
        print("提示：可能端口被占用，可改用 --port 0 自动选空闲端口。", file=sys.stderr)
        return 1

    actual_port = server.server_address[1]
    print("亿万娃娃屋 · 配表工坊（本地服务器 v0.2.15 · 全局配置预期金额 + 透明背景 RGBA 图标 + 类别表 English 同步/统一右键 + 类别表 + 物品类别下拉 + 表/单元格右键回退 + 按行差异网格 + 按表提交并自动 push + 唯一占位 glyph + deepseek-flash 翻译/图标）")
    print(f"页面地址：http://{args.host}:{actual_port}/")
    print(f"物品表：{paths['catalog']}")
    print(f"强化/道具表：{paths['config']}")
    print(f"本地化表：{paths['localization']}")
    print(f"内置词条 key：{len(builtin_keys)} 条；翻译记忆：{len(translation_memory)} 条；图集：{atlas_path or '（未找到）'}")
    if os.environ.get("CONFIG_EDITOR_AI_MOCK", "") == "1":
        print("AI：CONFIG_EDITOR_AI_MOCK=1（mock 模式：不触网；模型名仍为 deepseek-flash）")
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
