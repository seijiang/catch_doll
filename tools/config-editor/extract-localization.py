#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从 C# 本地化源码提取「精确词条」，维护 Assets/Resources/Config/localization.json（v0.2.5 稳定 key 结构）。

数据源（UTF-8）：
  * Assets/Scripts/UI/GameLocalization.cs          —— Exact 字典初始化器：{ "中文", "English" },
  * Assets/Scripts/UI/GameLocalization.Content.cs  —— Partial 方法 AddExtra：Exact["中文"] = "English";

localization.json（新结构）：
  {"entries": [{"key": "稳定键", "zh": "当前中文", "en": "English"}, ...]}
  key 永不因改中文而变；zh 可编辑；en 可编辑。迁移旧 zh 键结构请先运行 migrate-v2.py。

合并规则：
  * 代码 exact 按出现顺序合并；同 zh 冲突以 Content 为准；
  * 已在 localization 中（按 key 或 zh 匹配）的代码词条不新增；英文不同只在 --check 报告，--missing-only 不覆盖；
  * 仅存在于翻译记忆 translation-memory.json 的旧代码词条（例如用户已改名的「狂热幸运券 (下15抽)」）视为已覆盖，不重新补回；
  * 新代码词条（不在 localization、也不在翻译记忆）会新增为 key = 中文（若冲突则 code_1…），并加入 builtin-keys.json。

运行模式（默认 --missing-only）：
  --missing-only  只把 localization 里还没有、翻译记忆也未覆盖的代码词条补进去；已有条目不改（保护手工编辑）。
  --resync        用代码英文重写已匹配的代码词条（Content 优先），并补充缺失的新代码词条；保留自定义词条与用户改过的 zh/key。
  --check         只读检查：localization 是否覆盖全部代码精确词条（或由翻译记忆覆盖）且英文一致、内置键是否齐全；不改任何文件；不通过退出码 1。

写入 localization.json 时同步写入 tools/config-editor/builtin-keys.json（稳定内置 key 列表；保留已有内置 key，只追加新代码词条的 key）。
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
DEFAULT_ROOT = HERE.parent.parent

REL_MAIN = Path("Assets/Scripts/UI/GameLocalization.cs")
REL_CONTENT = Path("Assets/Scripts/UI/GameLocalization.Content.cs")
REL_OUT = Path("Assets/Resources/Config/localization.json")
REL_CATALOG = Path("Assets/Resources/Catalog/catalog.json")
REL_CONFIG = Path("Assets/Resources/Config/game-config.json")
REL_MANIFEST = Path("tools/config-editor/builtin-keys.json")
REL_MEMORY = Path("tools/config-editor/translation-memory.json")

_ESCAPES = {
    "'": "'", '"': '"', "\\": "\\", "0": "\0", "a": "\a", "b": "\b", "f": "\f",
    "n": "\n", "r": "\r", "t": "\t", "v": "\v",
}
_HEX = "0123456789abcdefABCDEF"


def _error_with_pos(text: str, pos: int, message: str) -> ValueError:
    line = text.count("\n", 0, pos) + 1
    col = pos - (text.rfind("\n", 0, pos) + 1) + 1
    return ValueError(f"{message}（第 {line} 行第 {col} 列）")


def decode_cs_string(text: str, i: int) -> tuple[str, int]:
    """从 text[i] 解析一个 C# 字符串字面量，返回 (解码后的文本, 字面量之后的下标)。

    支持普通字符串（含 \\" \\\\ \\n \\t \\uXXXX \\UXXXXXXXX \\xXX 等转义）与逐字字符串 @"..."（"" 表示一个引号）。
    """
    n = len(text)
    verbatim = False
    if text.startswith('@"', i):
        verbatim = True
        i += 2
    elif i < n and text[i] == '"':
        i += 1
    else:
        raise _error_with_pos(text, i, f"不是字符串字面量：{text[i:i + 24]!r}")

    out: list[str] = []
    while i < n:
        ch = text[i]
        if verbatim:
            if ch == '"':
                if i + 1 < n and text[i + 1] == '"':
                    out.append('"')
                    i += 2
                    continue
                return "".join(out), i + 1
            out.append(ch)
            i += 1
            continue
        if ch == '"':
            return "".join(out), i + 1
        if ch == "\n" or ch == "\r":
            raise _error_with_pos(text, i, "字符串中出现未转义换行")
        if ch != "\\":
            out.append(ch)
            i += 1
            continue

        i += 1
        if i >= n:
            raise _error_with_pos(text, i, "字符串未结束（转义符在文件末尾）")
        esc = text[i]
        if esc in _ESCAPES:
            out.append(_ESCAPES[esc])
            i += 1
        elif esc == "u":
            code = _read_hex(text, i + 1, 4, i)
            i += 5
            if 0xD800 <= code <= 0xDBFF and text.startswith("\\u", i):
                low = _read_hex(text, i + 2, 4, i)
                if 0xDC00 <= low <= 0xDFFF:
                    code = 0x10000 + ((code - 0xD800) << 10) + (low - 0xDC00)
                    i += 6
            out.append(chr(code))
        elif esc == "U":
            code = _read_hex(text, i + 1, 8, i)
            out.append(chr(code))
            i += 9
        elif esc == "x":
            j = i + 1
            while j < n and j < i + 5 and text[j] in _HEX:
                j += 1
            if j == i + 1:
                raise _error_with_pos(text, i, "非法的 \\x 转义")
            out.append(chr(int(text[i + 1:j], 16)))
            i = j
        else:
            raise _error_with_pos(text, i, f"不支持的转义：\\{esc}")
    raise _error_with_pos(text, i, "字符串未结束（到文件尾）")


def _read_hex(text: str, start: int, count: int, err_pos: int) -> int:
    seg = text[start:start + count]
    if len(seg) != count or any(c not in _HEX for c in seg):
        raise _error_with_pos(text, err_pos, f"非法的十六进制转义：{seg!r}")
    return int(seg, 16)


def _skip_ws_comments(text: str, i: int) -> int:
    n = len(text)
    while i < n:
        if text[i].isspace():
            i += 1
        elif text.startswith("//", i):
            j = text.find("\n", i)
            i = n if j < 0 else j + 1
        elif text.startswith("/*", i):
            j = text.find("*/", i + 2)
            if j < 0:
                raise ValueError("未闭合的块注释")
            i = j + 2
        else:
            break
    return i


def parse_main_exact(text: str) -> list[tuple[str, str]]:
    """解析 GameLocalization.cs 中的 Exact = new Dictionary<string, string>(...) { ... }。"""
    m = re.search(r"Exact\s*=\s*new\s+Dictionary\s*<\s*string\s*,\s*string\s*>\s*\([^)]*\)\s*\{", text)
    if not m:
        raise ValueError("找不到 Exact 字典定义（期望 Exact = new Dictionary<string, string>(...) { ... }）")
    i = m.end()
    n = len(text)
    entries: list[tuple[str, str]] = []
    while True:
        i = _skip_ws_comments(text, i)
        if i >= n:
            raise _error_with_pos(text, i, "Exact 字典初始化器没有闭合")
        if text[i] == "}":
            return entries
        if text[i] == ",":
            i += 1
            continue
        if text[i] != "{":
            raise _error_with_pos(text, i, f"Exact 字典初始化器中出现意外字符：{text[i:i + 40]!r}")
        i += 1
        i = _skip_ws_comments(text, i)
        zh, i = decode_cs_string(text, i)
        i = _skip_ws_comments(text, i)
        if i >= n or text[i] != ",":
            raise _error_with_pos(text, i, "Exact 字典条目的两个字符串之间缺少逗号")
        i = _skip_ws_comments(text, i + 1)
        en, i = decode_cs_string(text, i)
        i = _skip_ws_comments(text, i)
        if i >= n or text[i] != "}":
            raise _error_with_pos(text, i, "Exact 字典条目没有闭合（缺少 }）")
        i += 1
        entries.append((zh, en))


def parse_content_exact(text: str) -> list[tuple[str, str]]:
    """解析 GameLocalization.Content.cs 中所有 Exact["中文"] = "English"; 赋值。"""
    entries: list[tuple[str, str]] = []
    n = len(text)
    i = 0
    pattern = re.compile(r"\bExact\s*\[")
    while True:
        m = pattern.search(text, i)
        if not m:
            return entries
        j = m.end()
        zh, j = decode_cs_string(text, j)
        j = _skip_ws_comments(text, j)
        if j >= n or text[j] != "]":
            raise _error_with_pos(text, j, "Exact[...] 之后缺少 ]")
        j = _skip_ws_comments(text, j + 1)
        if j >= n or text[j] != "=":
            raise _error_with_pos(text, j, "Exact[...] 之后缺少 =")
        j = _skip_ws_comments(text, j + 1)
        en, j = decode_cs_string(text, j)
        j = _skip_ws_comments(text, j)
        if j >= n or text[j] != ";":
            raise _error_with_pos(text, j, "Exact[...] = ... 之后缺少 ;")
        entries.append((zh, en))
        i = j + 1


def extract_from_sources(main_text: str, content_text: str) -> dict:
    """提取并合并两份源码中的精确词条，返回含冲突/警告信息的结构化结果。"""
    main_entries = parse_main_exact(main_text)
    content_entries = parse_content_exact(content_text)

    warnings: list[str] = []

    main_map: dict[str, str] = {}
    for idx, (zh, en) in enumerate(main_entries):
        if zh in main_map:
            if main_map[zh] != en:
                warnings.append(f"GameLocalization.cs 内重复键且英文不同：{zh!r}（第 {idx + 1} 条采用后者）")
            else:
                warnings.append(f"GameLocalization.cs 内重复键：{zh!r}")
        main_map[zh] = en

    content_map: dict[str, str] = {}
    for idx, (zh, en) in enumerate(content_entries):
        if zh in content_map:
            if content_map[zh] != en:
                warnings.append(f"GameLocalization.Content.cs 内重复键且英文不同：{zh!r}（第 {idx + 1} 条采用后者）")
            else:
                warnings.append(f"GameLocalization.Content.cs 内重复键：{zh!r}")
        content_map[zh] = en

    merged: dict[str, str] = dict(main_map)
    overlap: list[str] = []
    conflicts: list[dict] = []
    for zh, en in content_map.items():
        if zh in merged:
            overlap.append(zh)
            if merged[zh] != en:
                conflicts.append({"zh": zh, "mainEn": merged[zh], "contentEn": en})
        merged[zh] = en  # Content 优先

    return {
        "entries": list(merged.items()),
        "mainCount": len(main_entries),
        "contentCount": len(content_entries),
        "mainUnique": len(main_map),
        "contentUnique": len(content_map),
        "overlap": overlap,
        "conflicts": conflicts,
        "warnings": warnings,
    }


def extract_from_files(main_path: Path, content_path: Path) -> dict:
    try:
        main_text = main_path.read_text(encoding="utf-8-sig")
    except OSError as exc:
        raise ValueError(f"读取失败：{main_path}：{exc}") from exc
    try:
        content_text = content_path.read_text(encoding="utf-8-sig")
    except OSError as exc:
        raise ValueError(f"读取失败：{content_path}：{exc}") from exc
    return extract_from_sources(main_text, content_text)


# ===================== 新 schema（稳定 key）读写 =====================

def parse_entries_json(data) -> list[dict]:
    """解析新结构 localization.json：entries[{key, zh, en}]。旧结构（无 key）请先运行 migrate-v2.py。"""
    if not isinstance(data, dict) or not isinstance(data.get("entries"), list):
        raise ValueError('localization.json 必须形如 {"entries": [{"key": "...", "zh": "...", "en": "..."}]}')
    result: list[dict] = []
    seen_keys: set[str] = set()
    seen_zh: set[str] = set()
    for i, raw in enumerate(data["entries"]):
        if not isinstance(raw, dict):
            raise ValueError(f"entries 第 {i + 1} 项不是对象")
        if "key" not in raw:
            raise ValueError("localization.json 是旧 zh-key 结构（缺 key 字段）；请先运行 python tools/config-editor/migrate-v2.py 迁移")
        key = raw.get("key")
        zh = raw.get("zh")
        en = raw.get("en")
        if not isinstance(key, str) or not key.strip():
            raise ValueError(f"entries 第 {i + 1} 项 key 为空或不是字符串")
        if not isinstance(zh, str) or not zh.strip():
            raise ValueError(f"entries 第 {i + 1} 项 zh 为空或不是字符串")
        if not isinstance(en, str) or not en.strip():
            raise ValueError(f"entries 第 {i + 1} 项 en 为空或不是字符串")
        if key in seen_keys:
            raise ValueError(f"entries 第 {i + 1} 项 key 重复：{key!r}")
        if zh in seen_zh:
            raise ValueError(f"entries 第 {i + 1} 项 zh 重复：{zh!r}")
        seen_keys.add(key)
        seen_zh.add(zh)
        result.append({"key": key, "zh": zh, "en": en})
    return result


def load_existing(path: Path) -> tuple[list[dict], bool]:
    if not path.exists():
        return [], False
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        raise ValueError(f"读取现有 localization.json 失败：{path}：{exc}") from exc
    return parse_entries_json(data), True


def load_manifest(path: Path) -> tuple[list[str], bool]:
    if not path.exists():
        return [], False
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        raise ValueError(f"读取内置键清单失败：{path}：{exc}") from exc
    keys = data.get("keys") if isinstance(data, dict) else data
    if not isinstance(keys, list):
        raise ValueError(f"内置键清单格式无效：{path}（应为 {{\"keys\": [...]}}）")
    out: list[str] = []
    for k in keys:
        if isinstance(k, str) and k not in out:
            out.append(k)
    return out, True


def load_memory(path: Path) -> dict[str, str]:
    """读取翻译记忆（接受 [{zh,en}] / {entries:[...]} / {zh:en} 三种格式）。"""
    if not path.exists():
        return {}
    try:
        raw = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError):
        return {}
    pairs: list[dict] = []
    if isinstance(raw, list):
        pairs = [e for e in raw if isinstance(e, dict)]
    elif isinstance(raw, dict) and isinstance(raw.get("entries"), list):
        pairs = [e for e in raw["entries"] if isinstance(e, dict)]
    elif isinstance(raw, dict):
        pairs = [{"zh": k, "en": v} for k, v in raw.items()]
    mem: dict[str, str] = {}
    for e in pairs:
        zh, en = e.get("zh"), e.get("en")
        if isinstance(zh, str) and isinstance(en, str):
            mem[zh] = en
    return mem


def load_table_texts(root: Path) -> set[str]:
    """读取三张表当前引用的中文文本（items name/desc + upgrades/consumables name/desc）。

    用于判定「表内词条由 owning 表拥有」：被表引用的代码词条归表，不再算内置通用 key。
    v0.2.12：类别已独立成 game-config categories（zh/en），不再是 localization 词条，不参与这里统计。
    文件缺失/格式异常时返回空集合（只影响内置键分类，不阻断 C# 词条提取）。
    """
    used: set[str] = set()
    try:
        cat = json.loads((root / REL_CATALOG).read_text(encoding="utf-8-sig"))
        if isinstance(cat, dict) and isinstance(cat.get("items"), list):
            for it in cat["items"]:
                if not isinstance(it, dict):
                    continue
                for f in ("name", "desc"):
                    v = it.get(f)
                    if isinstance(v, str) and v:
                        used.add(v)
    except (OSError, ValueError):
        pass
    try:
        cfg = json.loads((root / REL_CONFIG).read_text(encoding="utf-8-sig"))
        if isinstance(cfg, dict):
            for table in ("upgrades", "consumables"):
                rows = cfg.get(table)
                if not isinstance(rows, list):
                    continue
                for row in rows:
                    if not isinstance(row, dict):
                        continue
                    for f in ("name", "desc"):
                        v = row.get(f)
                        if isinstance(v, str) and v:
                            used.add(v)
    except (OSError, ValueError):
        pass
    return used


def canonical_localization(entries: list[dict]) -> str:
    payload = {"entries": [{"key": e["key"], "zh": e["zh"], "en": e["en"]} for e in entries]}
    return json.dumps(payload, ensure_ascii=False, indent=2) + "\n"


def canonical_manifest(keys: list[str]) -> str:
    return json.dumps({"keys": list(keys)}, ensure_ascii=False, indent=2) + "\n"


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


def _unique_key(base: str, used_keys: set[str], used_zh: set[str]) -> str:
    if base not in used_keys and base not in used_zh:
        return base
    n = 1
    while True:
        cand = f"code_{n}"
        if cand not in used_keys and cand not in used_zh:
            return cand
        n += 1


def analyze(code_entries: list[tuple[str, str]], existing: list[dict], memory: dict[str, str]):
    """按 key / zh 匹配代码词条；返回匹配信息。"""
    by_key = {e["key"]: e for e in existing}
    by_zh = {e["zh"]: e for e in existing}
    matched: list[tuple[tuple[str, str], dict, str]] = []   # (code, entry, how)
    memory_covered: list[tuple[str, str]] = []
    missing: list[tuple[str, str]] = []
    for zh, en in code_entries:
        entry = by_key.get(zh)
        how = "key"
        if entry is None:
            entry = by_zh.get(zh)
            how = "zh"
        if entry is not None:
            matched.append(((zh, en), entry, how))
        elif zh in memory:
            memory_covered.append((zh, en))
        else:
            missing.append((zh, en))
    return matched, memory_covered, missing


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(
        description="从 GameLocalization*.cs 提取精确词条并维护 localization.json（稳定 key 结构；默认 --missing-only）。"
    )
    parser.add_argument("--root", default=None, help="工程根目录（默认：tools/config-editor 的上上级）")
    parser.add_argument("--main-cs", default=None)
    parser.add_argument("--content-cs", default=None)
    parser.add_argument("--out", default=None)
    parser.add_argument("--manifest", default=None)
    parser.add_argument("--memory", default=None)
    parser.add_argument("--report", default=None, help="把本次统计写成 JSON 文件（供验证脚本读取）")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--missing-only", dest="mode", action="store_const", const="missing-only",
                       help="默认：只补缺的代码词条，不改已有条目英文")
    group.add_argument("--resync", dest="mode", action="store_const", const="resync",
                       help="用代码英文重写已匹配的代码词条（Content 优先），保留自定义/用户改过的 zh/key")
    group.add_argument("--check", dest="mode", action="store_const", const="check",
                       help="只读检查：覆盖、英文一致性、内置键齐全；不一致退出码 1")
    parser.set_defaults(mode="missing-only")
    args = parser.parse_args(argv)

    root = Path(args.root).resolve() if args.root else DEFAULT_ROOT
    main_path = Path(args.main_cs).resolve() if args.main_cs else root / REL_MAIN
    content_path = Path(args.content_cs).resolve() if args.content_cs else root / REL_CONTENT
    out_path = Path(args.out).resolve() if args.out else root / REL_OUT
    manifest_path = Path(args.manifest).resolve() if args.manifest else root / REL_MANIFEST
    memory_path = Path(args.memory).resolve() if args.memory else root / REL_MEMORY

    try:
        extracted = extract_from_files(main_path, content_path)
        existing, existing_found = load_existing(out_path)
        manifest_keys, manifest_found = load_manifest(manifest_path)
        memory = load_memory(memory_path)
        table_texts = load_table_texts(root)
    except ValueError as exc:
        print(f"[extract-localization] 失败：{exc}", file=sys.stderr)
        return 1

    code_entries: list[tuple[str, str]] = extracted["entries"]
    matched, memory_covered, missing = analyze(code_entries, existing, memory)
    # 被表引用的 key（按 zh 归属；改名后键仍是旧代码词的也识别）
    bound_keys = {e["key"] for e in existing if e["zh"] in table_texts}
    bound_by_key = {m[0][0] for m in matched if m[1]["key"] in bound_keys}
    generic_code_count = sum(1 for zh, _en in code_entries if zh not in table_texts and zh not in bound_by_key)
    matched_entries = {id(m[1]) for m in matched}
    missing_set = {zh for zh, _ in missing}

    mismatches = [
        {"key": entry["key"], "zh": entry["zh"], "fileEn": entry["en"], "codeEn": en, "codeZh": zh}
        for (zh, en), entry, _how in matched
        if entry["en"] != en
    ]
    memory_diff = [
        {"zh": zh, "codeEn": en, "memoryEn": memory[zh]}
        for zh, en in memory_covered if memory.get(zh) != en
    ]
    custom_keys = [e["key"] for e in existing if e["key"] not in set(manifest_keys)]
    missing_builtin = [k for k in manifest_keys if k not in {e["key"] for e in existing}]
    extra_code = [
        {"zh": zh, "en": en}
        for zh, en in code_entries
        if zh not in {e["key"] for e in existing} and zh not in {e["zh"] for e in existing} and zh not in memory
    ]

    summary = {
        "mode": args.mode,
        "root": str(root),
        "mainCs": str(main_path),
        "contentCs": str(content_path),
        "out": str(out_path),
        "manifest": str(manifest_path),
        "memory": str(memory_path),
        "mainCount": extracted["mainCount"],
        "contentCount": extracted["contentCount"],
        "codeCount": len(code_entries),
        "overlap": extracted["overlap"],
        "conflicts": extracted["conflicts"],
        "warnings": extracted["warnings"],
        "existingFound": existing_found,
        "existingCount": len(existing),
        "memoryEntries": len(memory),
        "memoryCovered": [{"zh": zh, "en": en} for zh, en in memory_covered],
        "memoryDiff": memory_diff,
        "matched": len(matched),
        "customKeys": custom_keys,
        "missingBuiltin": missing_builtin,
        "added": [],
        "updated": [],
        "keptExistingDiff": [],
        "missing": [
            {"zh": zh, "en": en} for zh, en in missing
        ],
        "mismatches": mismatches,
        "builtinCount": len(manifest_keys),
        "builtinAdded": [],
        "tableTextCount": len(table_texts),
        "tableBoundCodeCount": len(code_entries) - generic_code_count,
        "genericCodeCount": generic_code_count,
        "ok": False,
    }

    head = (
        f"[extract-localization] main {extracted['mainCount']} 条 + content {extracted['contentCount']} 条 → "
        f"合并 {len(code_entries)} 条精确词条；重叠 {len(extracted['overlap'])} 条；Content 优先冲突 {len(extracted['conflicts'])} 条"
    )
    print(head)
    for w in extracted["warnings"]:
        print(f"  警告：{w}")
    for c in extracted["conflicts"]:
        print(f"  冲突（已采用 Content）：{c['zh']!r}  main={c['mainEn']!r}  content={c['contentEn']!r}")
    print(f"  localization {len(existing)} 条；内置键 {len(manifest_keys)} 条；翻译记忆 {len(memory)} 条；"
          f"匹配代码词条 {len(matched)} 条" + (f"；翻译记忆覆盖旧词条 {len(memory_covered)} 条" if memory_covered else ""))

    def emit_report() -> None:
        if args.report:
            rp = Path(args.report)
            rp.parent.mkdir(parents=True, exist_ok=True)
            rp.write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    if args.mode == "check":
        if not existing_found:
            print(f"[check] 失败：找不到 {out_path}")
            emit_report()
            return 1
        problems = False
        if missing:
            problems = True
            print(f"[check] 缺少 {len(missing)} 条精确词条（localization 与翻译记忆均未覆盖）：")
            for zh, en in missing:
                print(f"  - {zh!r} → {en!r}")
        if mismatches:
            problems = True
            print(f"[check] {len(mismatches)} 条英文与代码不一致：")
            for m in mismatches:
                print(f"  - key={m['key']!r} zh={m['zh']!r}: 文件={m['fileEn']!r} / 代码={m['codeEn']!r}")
        if missing_builtin:
            problems = True
            print(f"[check] builtin-keys 中有 {len(missing_builtin)} 个 key 不在 localization 中：")
            for k in missing_builtin:
                print(f"  - {k!r}")
        if problems:
            print("提示：新代码词条可用 --missing-only 补齐；用户已改过中文/英文的条目用 --resync 会按代码覆盖英文，请运行后核对。")
            emit_report()
            return 1
        summary["ok"] = True
        print(f"[check] 通过：localization {len(existing)} 条覆盖全部 {len(code_entries)} 条代码精确词条"
              f"（匹配 {len(matched)} 条 + 翻译记忆旧词条 {len(memory_covered)} 条；自定义/非代码 key {len(custom_keys)} 条；"
              f"英文不一致 0 条；内置通用词条 {len(manifest_keys)} 条齐全，表内词条 {len(bound_keys)} 个由表拥有）。")
        emit_report()
        return 0

    # ---------- 写模式：--missing-only / --resync ----------
    out_entries: list[dict] = [dict(e) for e in existing]
    by_key = {e["key"]: e for e in out_entries}
    by_zh = {e["zh"]: e for e in out_entries}
    used_keys = set(by_key.keys())
    used_zh = set(by_zh.keys())
    added: list[dict] = []
    updated: list[dict] = []
    kept_diff: list[dict] = []
    generic_keys: list[str] = []

    def mark_generic(key: str) -> None:
        if key not in generic_keys:
            generic_keys.append(key)

    for (zh, en), entry, how in matched:
        target = by_key.get(entry["key"]) or by_zh.get(entry["zh"])
        if target is None:
            target = entry
        if args.mode == "resync" and target["en"] != en:
            old = target["en"]
            target["en"] = en
            updated.append({"key": target["key"], "zh": target["zh"], "oldEn": old, "newEn": en})
        elif args.mode == "missing-only" and target["en"] != en:
            kept_diff.append({"key": target["key"], "zh": target["zh"], "fileEn": target["en"], "codeEn": en})
        # 内置只收「未被表引用的代码词条」：被表引用（按 zh 或改名后仍被引用的 key）归 owning 表，可随行删除/重建。
        if zh not in table_texts and target["key"] not in bound_keys:
            mark_generic(target["key"])

    for zh, en in missing:
        key = _unique_key(zh, used_keys, used_zh)
        new_entry = {"key": key, "zh": zh, "en": en}
        out_entries.append(new_entry)
        used_keys.add(key)
        used_zh.add(zh)
        if zh not in table_texts:
            mark_generic(key)
        added.append({"key": key, "zh": zh, "en": en})

    generic_set = set(generic_keys)
    builtin_out: list[str] = [e["key"] for e in out_entries if e["key"] in generic_set]

    # --missing-only 且未新增/未更新时也统一写盘（内容等价、格式化一致）
    loc_text = canonical_localization(out_entries)
    manifest_text = canonical_manifest(builtin_out)
    try:
        write_text_atomic(out_path, loc_text)
        write_text_atomic(manifest_path, manifest_text)
    except OSError as exc:
        print(f"[extract-localization] 写入失败：{exc}", file=sys.stderr)
        emit_report()
        return 1

    summary.update({
        "ok": True,
        "added": added,
        "updated": updated,
        "keptExistingDiff": kept_diff,
        "outputCount": len(out_entries),
        "builtinCount": len(builtin_out),
        "builtinAdded": [k for k in builtin_out if k not in manifest_keys],
    })
    if args.mode == "resync":
        print(f"[resync] 已匹配代码词条 {len(matched)} 条（更新英文 {len(updated)} 条）；新增 {len(added)} 条；"
              f"保留自定义/用户改动 {len([e for e in out_entries if e['key'] not in {m[1]['key'] for m in matched} and e['key'] not in {a['key'] for a in added}])} 条；"
              f"写入 {out_path}（{len(loc_text.encode('utf-8'))} 字节）")
    else:
        print(f"[missing-only] 新增 {len(added)} 条；保留现有 {len(existing)} 条（其中 {len(kept_diff)} 条英文与代码不同，未覆盖）；"
              f"写入 {out_path}（{len(loc_text.encode('utf-8'))} 字节）")
        if kept_diff:
            print("  以下条目保留 JSON 现有英文（如确认要用代码英文，请运行 --resync）：")
            for d in kept_diff:
                print(f"  - key={d['key']!r} zh={d['zh']!r}: 文件={d['fileEn']!r} / 代码={d['codeEn']!r}")
    print(f"[extract-localization] 内置键清单 {len(builtin_out)} 条 → {manifest_path}")
    emit_report()
    return 0


if __name__ == "__main__":
    sys.exit(main())
