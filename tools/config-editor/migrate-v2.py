#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v0.2.5 迁移脚本：localization.json 从「zh 即 key」迁到稳定 key 结构，并生成内置键清单与翻译记忆。

旧结构：{"entries": [{"zh": "中文", "en": "English"}, ...]}           （zh 即键）
新结构：{"entries": [{"key": "稳定键", "zh": "中文", "en": "English"}, ...]}

迁移规则（只做一次；已经是新结构时跳过结构迁移，不覆盖已有 key/zh/en）：
  * 每条旧条目 → { key: 旧 zh, zh: 旧 zh, en: 旧 en }，顺序不变；key 从此固定，改中文不再改 key。
  * builtin-keys.json = 迁移时全部稳定 key（旧数据中的 304 条，含用户改过中文的「狂热幸运券 」）。
  * translation-memory.json = 迁移前 C# Exact 精确词典 ∪ 迁移时 localization 条目 ∪ 已有记忆；
    同一 zh 冲突以当前 localization 为准（旧代码词条如「狂热幸运券 (下15抽)」→「Fever Ticket (15 pulls)」保留）。
  * 校验所有物品/强化/道具中文文本都能在迁移后的 localization.zh 中找到（否则报错退出）。

用法：
  python tools/config-editor/migrate-v2.py                 # 迁移真实工程（只运行一次）
  python tools/config-editor/migrate-v2.py --root D:/tmp/repo --report D:/tmp/r.json
  python tools/config-editor/migrate-v2.py --memory-only   # 仅重建翻译记忆（不碰 localization/builtin-keys）
"""
from __future__ import annotations

import argparse
import importlib.util
import json
import os
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
DEFAULT_ROOT = HERE.parent.parent

REL_LOCALIZATION = Path("Assets/Resources/Config/localization.json")
REL_CATALOG = Path("Assets/Resources/Catalog/catalog.json")
REL_CONFIG = Path("Assets/Resources/Config/game-config.json")
REL_MANIFEST = Path("tools/config-editor/builtin-keys.json")
REL_MEMORY = Path("tools/config-editor/translation-memory.json")

ITEM_TEXT_FIELDS = ("name", "category", "desc")
UPGRADE_TEXT_FIELDS = ("name", "desc")
CONSUMABLE_TEXT_FIELDS = ("name", "desc")


def load_extractor():
    path = HERE / "extract-localization.py"
    spec = importlib.util.spec_from_file_location("config_editor_extract_localization", str(path))
    if spec is None or spec.loader is None:
        raise RuntimeError("无法加载 extract-localization.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def read_json(path: Path, label: str):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except FileNotFoundError as exc:
        raise ValueError(f"找不到{label}：{path}") from exc
    except json.JSONDecodeError as exc:
        raise ValueError(f"{label} JSON 解析失败：{exc}") from exc


def write_text_atomic(path: Path, text: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp = tempfile.mkstemp(prefix=path.name + ".", suffix=".tmp", dir=str(path.parent))
    try:
        with os.fdopen(fd, "wb") as fh:
            fh.write(text.encode("utf-8"))
            fh.flush()
            os.fsync(fh.fileno())
        os.replace(tmp, path)
    finally:
        if os.path.exists(tmp):
            try:
                os.remove(tmp)
            except OSError:
                pass


def canonical_localization(entries: list[dict]) -> str:
    out = [{"key": e["key"], "zh": e["zh"], "en": e["en"]} for e in entries]
    return json.dumps({"entries": out}, ensure_ascii=False, indent=2) + "\n"


def canonical_manifest(keys: list[str]) -> str:
    return json.dumps({"keys": list(keys)}, ensure_ascii=False, indent=2) + "\n"


def canonical_memory(memory: list[dict]) -> str:
    return json.dumps([{"zh": e["zh"], "en": e["en"]} for e in memory], ensure_ascii=False, indent=2) + "\n"


def normalize_entries(loc_data, require_old: bool = False):
    """解析 localization.json（旧/新结构均可），返回 (entries, was_old_schema, problems)。"""
    if not isinstance(loc_data, dict) or not isinstance(loc_data.get("entries"), list):
        raise ValueError('localization.json 必须形如 {"entries": [...]}')
    entries: list[dict] = []
    problems: list[str] = []
    seen_keys: set[str] = set()
    seen_zh: dict[str, int] = {}
    was_old = False
    for i, raw in enumerate(loc_data["entries"]):
        if not isinstance(raw, dict):
            raise ValueError(f"entries 第 {i + 1} 项不是对象")
        zh = raw.get("zh")
        en = raw.get("en")
        if not isinstance(zh, str) or not zh.strip():
            raise ValueError(f"entries 第 {i + 1} 项 zh 为空或不是字符串")
        if not isinstance(en, str) or not en.strip():
            raise ValueError(f"entries 第 {i + 1} 项 en 为空或不是字符串")
        if "key" in raw:
            key = raw.get("key")
            if not isinstance(key, str) or not key.strip():
                raise ValueError(f"entries 第 {i + 1} 项 key 为空或不是字符串")
        else:
            was_old = True
            key = zh
        if key in seen_keys:
            problems.append(f"key 重复：{key!r}")
        seen_keys.add(key)
        if zh in seen_zh:
            problems.append(f"zh 重复：{zh!r}（第 {seen_zh[zh] + 1} 行与第 {i + 1} 行）")
        else:
            seen_zh[zh] = i
        entries.append({"key": key, "zh": zh, "en": en})
    if require_old and not was_old:
        pass
    return entries, was_old, problems


def collect_table_texts(cat_data, cfg_data) -> list[dict]:
    """收集表内全部中文文本，用于校验绑定。返回 [{table, id, field, zh}]。"""
    out: list[dict] = []
    if isinstance(cat_data, dict) and isinstance(cat_data.get("items"), list):
        for raw in cat_data["items"]:
            if isinstance(raw, dict):
                for f in ITEM_TEXT_FIELDS:
                    v = raw.get(f)
                    if isinstance(v, str) and v.strip():
                        out.append({"table": "items", "id": str(raw.get("id", "")), "field": f, "zh": v})
    if isinstance(cfg_data, dict):
        for sec, fields in (("upgrades", UPGRADE_TEXT_FIELDS), ("consumables", CONSUMABLE_TEXT_FIELDS)):
            rows = cfg_data.get(sec)
            if isinstance(rows, list):
                for raw in rows:
                    if isinstance(raw, dict):
                        for f in fields:
                            v = raw.get(f)
                            if isinstance(v, str) and v.strip():
                                out.append({"table": sec, "id": str(raw.get("id", "")), "field": f, "zh": v})
    return out


def build_memory(existing: list[dict], code_entries: list[tuple[str, str]], loc_entries: list[dict]) -> tuple[list[dict], list[dict]]:
    """合并翻译记忆：已有记忆 + 代码 exact + 当前 localization（localization 优先）。返回 (memory, conflicts)。"""
    mem: dict[str, str] = {}
    origin: dict[str, str] = {}

    def put(zh: str, en: str, overwrite: bool, src: str):
        if not isinstance(zh, str) or not zh.strip():
            return
        if not isinstance(en, str) or not en.strip():
            return
        if zh in mem and not overwrite:
            return
        mem[zh] = en
        origin[zh] = src

    for e in existing:
        if isinstance(e, dict) and isinstance(e.get("zh"), str) and isinstance(e.get("en"), str):
            put(e["zh"], e["en"], False, "existing-memory")
    for zh, en in code_entries:
        put(zh, en, False, "code-exact")
    conflicts: list[dict] = []
    for e in loc_entries:
        zh, en = e["zh"], e["en"]
        if zh in mem and mem[zh] != en:
            conflicts.append({"zh": zh, "previousEn": mem[zh], "previousSource": origin.get(zh), "localizationEn": en})
        put(zh, en, True, "localization")
    return [{"zh": zh, "en": en} for zh, en in mem.items()], conflicts


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="配表工坊 v0.2.5 迁移：localization 稳定 key / builtin keys / translation memory")
    parser.add_argument("--root", default=None, help="工程根目录（默认 tools/config-editor 的上上级）")
    parser.add_argument("--localization", default=None)
    parser.add_argument("--catalog", default=None)
    parser.add_argument("--config", default=None)
    parser.add_argument("--manifest", default=None)
    parser.add_argument("--memory", default=None)
    parser.add_argument("--main-cs", default=None)
    parser.add_argument("--content-cs", default=None)
    parser.add_argument("--memory-only", action="store_true", help="仅重建 translation-memory.json，不迁移 localization/builtin-keys")
    parser.add_argument("--report", default=None, help="把迁移统计写成 JSON 文件")
    args = parser.parse_args(argv)

    root = Path(args.root).resolve() if args.root else DEFAULT_ROOT
    loc_path = Path(args.localization).resolve() if args.localization else root / REL_LOCALIZATION
    cat_path = Path(args.catalog).resolve() if args.catalog else root / REL_CATALOG
    cfg_path = Path(args.config).resolve() if args.config else root / REL_CONFIG
    manifest_path = Path(args.manifest).resolve() if args.manifest else root / REL_MANIFEST
    memory_path = Path(args.memory).resolve() if args.memory else root / REL_MEMORY
    main_cs = Path(args.main_cs).resolve() if args.main_cs else root / "Assets/Scripts/UI/GameLocalization.cs"
    content_cs = Path(args.content_cs).resolve() if args.content_cs else root / "Assets/Scripts/UI/GameLocalization.Content.cs"

    try:
        loc_data = read_json(loc_path, "localization.json")
        entries, was_old, problems = normalize_entries(loc_data)
        if problems:
            raise ValueError("localization.json 存在问题：\n  - " + "\n  - ".join(problems))
        cat_data = read_json(cat_path, "catalog.json")
        cfg_data = read_json(cfg_path, "game-config.json")

        # 绑定校验：所有表内中文必须在 localization.zh 中
        zh_set = {e["zh"] for e in entries}
        unbound = [t for t in collect_table_texts(cat_data, cfg_data) if t["zh"] not in zh_set]
        if unbound:
            lines = [f"{t['table']} {t['id']}.{t['field']}：{t['zh']!r}" for t in unbound[:10]]
            raise ValueError("以下表内中文在 localization.zh 中找不到，无法建立绑定：\n  - " + "\n  - ".join(lines))

        # 代码 exact（迁移前内置词典，含旧 key，例如「狂热幸运券 (下15抽)」）
        extractor = load_extractor()
        extracted = extractor.extract_from_files(main_cs, content_cs)
        code_entries = extracted["entries"]

        existing_memory: list[dict] = []
        if memory_path.exists():
            try:
                raw_mem = json.loads(memory_path.read_text(encoding="utf-8-sig"))
                if isinstance(raw_mem, dict) and isinstance(raw_mem.get("entries"), list):
                    raw_mem = raw_mem["entries"]
                if isinstance(raw_mem, list):
                    existing_memory = [e for e in raw_mem if isinstance(e, dict)]
            except Exception:
                existing_memory = []

        memory, mem_conflicts = build_memory(existing_memory, code_entries, entries)

        builtin_existed = False
        existing_manifest_keys: list[str] = []
        if manifest_path.exists():
            try:
                raw_man = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
                keys = raw_man.get("keys") if isinstance(raw_man, dict) else raw_man
                if isinstance(keys, list):
                    existing_manifest_keys = [k for k in keys if isinstance(k, str)]
                    builtin_existed = True
            except Exception:
                pass

        loc_keys = [e["key"] for e in entries]
        if args.memory_only:
            builtin_keys = existing_manifest_keys if builtin_existed else list(loc_keys)
            migrated = False
            written_loc = False
            written_manifest = False
        elif was_old:
            # 迁移：旧数据全部条目视为内置键；key = 旧 zh（含用户改过中文的「狂热幸运券 」）
            builtin_keys = list(loc_keys)
            migrated = True
        else:
            # 已迁移：保留现有 builtin 清单（不把自定义 key 变内置），只补齐缺失
            builtin_keys = [k for k in existing_manifest_keys if k in set(loc_keys)]
            migrated = False

        # 写盘
        if not args.memory_only:
            write_text_atomic(loc_path, canonical_localization(entries))
            write_text_atomic(manifest_path, canonical_manifest(builtin_keys))
            written_loc = True
            written_manifest = True
        write_text_atomic(memory_path, canonical_memory(memory))

        report = {
            "ok": True,
            "root": str(root),
            "wasOldSchema": was_old,
            "migrated": migrated,
            "memoryOnly": bool(args.memory_only),
            "entries": len(entries),
            "builtinKeys": len(builtin_keys),
            "builtinKeysAdded": [k for k in builtin_keys if k not in existing_manifest_keys],
            "builtinKeysRemoved": [k for k in existing_manifest_keys if k not in set(builtin_keys)],
            "codeExact": len(code_entries),
            "memoryEntries": len(memory),
            "memoryCodeOnly": len([m for m in memory if m["zh"] not in zh_set]),
            "memoryConflicts": mem_conflicts,
            "localization": str(loc_path),
            "manifest": str(manifest_path),
            "memory": str(memory_path),
            "filesWritten": {"localization": written_loc, "manifest": written_manifest, "memory": True},
        }
        if args.report:
            rp = Path(args.report)
            rp.parent.mkdir(parents=True, exist_ok=True)
            rp.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

        if migrated:
            print(f"[migrate-v2] 已迁移：localization {len(entries)} 条（key = 旧 zh，zh 初值 = key）；"
                  f"builtin-keys {len(builtin_keys)} 条；translation-memory {len(memory)} 条"
                  f"（含仅代码旧词条 {report['memoryCodeOnly']} 条；localization 优先冲突 {len(mem_conflicts)} 条）")
        elif args.memory_only:
            print(f"[migrate-v2] memory-only：translation-memory {len(memory)} 条（localization {len(entries)} 条 + 代码旧词条 {report['memoryCodeOnly']} 条）")
        else:
            print(f"[migrate-v2] localization 已是 key 结构，未改 key/zh/en；builtin-keys {len(builtin_keys)} 条；"
                  f"translation-memory {len(memory)} 条")
        print(f"[migrate-v2] 写入：{loc_path if not args.memory_only else '（跳过）'} / {manifest_path if not args.memory_only else '（跳过）'} / {memory_path}")
        return 0
    except (ValueError, OSError) as exc:
        print(f"[migrate-v2] 失败：{exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
