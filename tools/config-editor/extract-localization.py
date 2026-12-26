#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从 C# 本地化源码提取「精确词条」，维护 Assets/Resources/Config/localization.json。

数据源（UTF-8）：
  * Assets/Scripts/UI/GameLocalization.cs          —— Exact 字典初始化器：{ "中文", "English" },
  * Assets/Scripts/UI/GameLocalization.Content.cs  —— Partial 方法 AddExtra：Exact["中文"] = "English";

合并规则：
  * 主字典按出现顺序在前，Content 的精确词条按出现顺序追加；
  * 同一个 zh 在两边都有时，以 GameLocalization.Content.cs 的英文为准（并报告冲突）；
  * 同一个 zh 只保留一条；动态正则 / 片段替换规则不导出。

运行模式（默认 --missing-only）：
  --missing-only  只把 JSON 里还没有的代码词条补进去；已有条目的英文一律不改（保护手工编辑）。
  --resync        用代码里的英文重写所有代码词条（Content 优先），保留 JSON 里代码之外的自定义词条。
  --check         只读检查：JSON 是否覆盖全部精确词条且英文一致；不改任何文件；有缺口时退出码 1。

每次写入 localization.json 时，同步写入 tools/config-editor/builtin-keys.json（内置键清单），
供配表工坊网页识别「内置键 / 可删除的新增行」以及阻止删除内置词条。

用法：
  python tools/config-editor/extract-localization.py                  # 补齐缺失词条（默认）
  python tools/config-editor/extract-localization.py --resync         # 用代码英文重写内置词条
  python tools/config-editor/extract-localization.py --check          # 仅检查
  python tools/config-editor/extract-localization.py --root D:/tmp/project
  python tools/config-editor/extract-localization.py --out D:/tmp/localization.json --manifest D:/tmp/builtin-keys.json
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
REL_MANIFEST = Path("tools/config-editor/builtin-keys.json")

# C# 常规字符串转义（没有列出的转义会报错，避免静默误读）。
_ESCAPES = {
    "'": "'",
    '"': '"',
    "\\": "\\",
    "0": "\0",
    "a": "\a",
    "b": "\b",
    "f": "\f",
    "n": "\n",
    "r": "\r",
    "t": "\t",
    "v": "\v",
}
_HEX = "0123456789abcdefABCDEF"


def _error_with_pos(text: str, pos: int, message: str) -> ValueError:
    line = text.count("\n", 0, pos) + 1
    col = pos - (text.rfind("\n", 0, pos) + 1) + 1
    return ValueError(f"{message}（第 {line} 行第 {col} 列）")


def decode_cs_string(text: str, i: int) -> tuple[str, int]:
    """从 text[i] 解析一个 C# 字符串字面量，返回 (解码后的文本, 字面量之后的下标)。

    支持：普通字符串 "..."（含 \\" \\\\ \\n \\t \\uXXXX \\UXXXXXXXX \\xXX 等转义）、
    逐字字符串 @"..."（"" 表示一个引号）。不支持插值 / 原始字符串，遇到会报错。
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
            # 处理 UTF-16 代理对（\uD83D\uDE00 → 一个码点）。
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
        main_map[zh] = en  # 保留首次出现的位置，后者覆盖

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
        "builtinKeys": list(merged.keys()),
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


def parse_entries_json(data) -> list[tuple[str, str]]:
    """解析 localization.json 结构，返回 (zh, en) 列表；结构不合法时抛 ValueError。"""
    if not isinstance(data, dict) or not isinstance(data.get("entries"), list):
        raise ValueError('localization.json 必须形如 {"entries": [{"zh": "...", "en": "..."}]}')
    result: list[tuple[str, str]] = []
    seen: set[str] = set()
    for i, raw in enumerate(data["entries"]):
        if not isinstance(raw, dict):
            raise ValueError(f"entries 第 {i + 1} 项不是对象")
        zh = raw.get("zh")
        en = raw.get("en")
        if not isinstance(zh, str) or not zh.strip():
            raise ValueError(f"entries 第 {i + 1} 项 zh 为空或不是字符串")
        if not isinstance(en, str) or not en.strip():
            raise ValueError(f"entries 第 {i + 1} 项 en 为空或不是字符串")
        if zh in seen:
            raise ValueError(f"entries 第 {i + 1} 项 zh 重复：{zh!r}")
        seen.add(zh)
        result.append((zh, en))
    return result


def load_existing(path: Path) -> tuple[list[tuple[str, str]], bool]:
    """读取现有 localization.json；文件不存在时返回 ([], False)。"""
    if not path.exists():
        return [], False
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        raise ValueError(f"读取现有 localization.json 失败：{path}：{exc}") from exc
    return parse_entries_json(data), True


def canonical_localization(entries: list[tuple[str, str]]) -> str:
    """统一格式：{"entries":[{"zh","en"}]}，2 空格缩进、UTF-8 无 BOM、末尾换行。"""
    payload = {"entries": [{"zh": zh, "en": en} for zh, en in entries]}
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


def run_mode(mode: str, existing: list[tuple[str, str]], existing_found: bool,
             extracted: dict) -> dict:
    """根据模式计算输出条目与统计。返回 dict：entries / added / updated / keptCustom / ...。"""
    code_entries: list[tuple[str, str]] = extracted["entries"]
    code_map = dict(code_entries)
    existing_map = dict(existing)
    code_keys = set(code_map)
    existing_keys = set(existing_map)

    if mode == "check":
        missing = [zh for zh in code_map if zh not in existing_keys]
        mismatch = [
            {"zh": zh, "fileEn": existing_map[zh], "codeEn": code_map[zh]}
            for zh in code_map
            if zh in existing_keys and existing_map[zh] != code_map[zh]
        ]
        extra = [zh for zh in existing_map if zh not in code_keys]
        return {
            "ok": existing_found and not missing and not mismatch,
            "output": None,
            "missing": missing,
            "mismatch": mismatch,
            "extra": extra,
            "added": [],
            "updated": [],
        }

    if mode == "resync":
        output = list(code_entries)
        updated = [
            {"zh": zh, "oldEn": existing_map[zh], "newEn": en}
            for zh, en in code_entries
            if zh in existing_map and existing_map[zh] != en
        ]
        added = [zh for zh, _ in code_entries if zh not in existing_keys]
        kept_custom = [(zh, en) for zh, en in existing if zh not in code_keys]
        output.extend(kept_custom)
        return {
            "ok": True,
            "output": output,
            "added": added,
            "updated": updated,
            "keptCustom": [zh for zh, _ in kept_custom],
        }

    # missing-only（默认）
    output = list(existing)
    added: list[str] = []
    for zh, en in code_entries:
        if zh not in existing_keys:
            output.append((zh, en))
            added.append(zh)
    kept_custom = [(zh, en) for zh, en in existing if zh not in code_keys]
    different = [
        {"zh": zh, "fileEn": existing_map[zh], "codeEn": code_map[zh]}
        for zh in code_map
        if zh in existing_keys and existing_map[zh] != code_map[zh]
    ]
    return {
        "ok": True,
        "output": output,
        "added": added,
        "updated": [],
        "keptCustom": [zh for zh, _ in kept_custom],
        "keptExistingDiff": different,
    }


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(
        description="从 GameLocalization*.cs 提取精确词条并维护 Assets/Resources/Config/localization.json（默认 --missing-only）。"
    )
    parser.add_argument("--root", default=None, help="工程根目录（默认：tools/config-editor 的上上级）")
    parser.add_argument("--main-cs", default=None, help="主本地化源码路径（默认 <root>/Assets/Scripts/UI/GameLocalization.cs）")
    parser.add_argument("--content-cs", default=None, help="Content 本地化源码路径（默认 <root>/Assets/Scripts/UI/GameLocalization.Content.cs）")
    parser.add_argument("--out", default=None, help="localization.json 输出路径（默认 <root>/Assets/Resources/Config/localization.json）")
    parser.add_argument("--manifest", default=None, help="内置键清单输出路径（默认 <root>/tools/config-editor/builtin-keys.json）")
    parser.add_argument("--report", default=None, help="可选：把本次统计写成 JSON 文件（供验证脚本读取）")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--missing-only", dest="mode", action="store_const", const="missing-only",
                       help="默认：只补齐 JSON 中缺失的代码词条，不改已有条目英文")
    group.add_argument("--resync", dest="mode", action="store_const", const="resync",
                       help="用代码英文重写全部代码词条（Content 优先），保留自定义词条")
    group.add_argument("--check", dest="mode", action="store_const", const="check",
                       help="只读检查 localization.json 是否覆盖全部精确词条且英文一致")
    parser.set_defaults(mode="missing-only")
    args = parser.parse_args(argv)

    root = Path(args.root).resolve() if args.root else DEFAULT_ROOT
    main_path = Path(args.main_cs).resolve() if args.main_cs else root / REL_MAIN
    content_path = Path(args.content_cs).resolve() if args.content_cs else root / REL_CONTENT
    out_path = Path(args.out).resolve() if args.out else root / REL_OUT
    manifest_path = Path(args.manifest).resolve() if args.manifest else root / REL_MANIFEST

    try:
        extracted = extract_from_files(main_path, content_path)
        existing, existing_found = load_existing(out_path)
    except ValueError as exc:
        print(f"[extract-localization] 失败：{exc}", file=sys.stderr)
        return 1

    mode = args.mode
    try:
        result = run_mode(mode, existing, existing_found, extracted)
    except Exception as exc:  # pragma: no cover - 防御性
        print(f"[extract-localization] 失败：{exc}", file=sys.stderr)
        return 1

    summary = {
        "mode": mode,
        "root": str(root),
        "mainCs": str(main_path),
        "contentCs": str(content_path),
        "out": str(out_path),
        "manifest": str(manifest_path),
        "mainCount": extracted["mainCount"],
        "contentCount": extracted["contentCount"],
        "overlap": extracted["overlap"],
        "conflicts": extracted["conflicts"],
        "warnings": extracted["warnings"],
        "builtinCount": len(extracted["builtinKeys"]),
        "existingFound": existing_found,
        "existingCount": len(existing),
        "outputCount": len(result["output"]) if result["output"] is not None else None,
        "added": result["added"],
        "updated": result["updated"],
        "missing": result.get("missing", []),
        "mismatch": result.get("mismatch", []),
        "extra": result.get("extra", []),
        "keptCustom": result.get("keptCustom", []),
        "keptExistingDiff": result.get("keptExistingDiff", []),
        "ok": result["ok"],
    }

    head = (
        f"[extract-localization] main {extracted['mainCount']} 条 + content {extracted['contentCount']} 条"
        f" → 合并 {len(extracted['entries'])} 条精确词条；重叠 {len(extracted['overlap'])} 条；"
        f"Content 优先冲突 {len(extracted['conflicts'])} 条"
    )
    print(head)
    for w in extracted["warnings"]:
        print(f"  警告：{w}")
    for c in extracted["conflicts"]:
        print(f"  冲突（已采用 Content）：{c['zh']!r}  main={c['mainEn']!r}  content={c['contentEn']!r}")

    def emit_report() -> None:
        if args.report:
            rp = Path(args.report)
            rp.parent.mkdir(parents=True, exist_ok=True)
            rp.write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    if mode == "check":
        if not existing_found:
            print(f"[check] 失败：找不到 {out_path}")
            emit_report()
            return 1
        if result["missing"] or result["mismatch"]:
            if result["missing"]:
                print(f"[check] 缺少 {len(result['missing'])} 条精确词条：")
                for zh in result["missing"]:
                    print(f"  - {zh!r}")
            if result["mismatch"]:
                print(f"[check] {len(result['mismatch'])} 条英文与代码不一致：")
                for m in result["mismatch"]:
                    print(f"  - {m['zh']!r}: 文件={m['fileEn']!r} / 代码={m['codeEn']!r}")
            print("提示：运行 --missing-only 补齐缺失项，或 --resync 用代码英文重写内置词条；手工编辑请自行确认。")
            emit_report()
            return 1
        print(f"[check] 通过：{len(existing)} 条词条覆盖全部 {len(extracted['entries'])} 条代码精确词条"
              f"（自定义 {len(result['extra'])} 条；与代码英文不一致 0 条）。")
        emit_report()
        return 0

    output = result["output"]
    text = canonical_localization(output)
    try:
        write_text_atomic(out_path, text)
        write_text_atomic(manifest_path, canonical_manifest(extracted["builtinKeys"]))
    except OSError as exc:
        print(f"[extract-localization] 写入失败：{exc}", file=sys.stderr)
        emit_report()
        return 1

    if mode == "resync":
        print(f"[resync] 代码词条 {len(extracted['entries'])} 条（新增 {len(result['added'])}、更新英文 {len(result['updated'])}）；"
              f"保留自定义 {len(result['keptCustom'])} 条；写入 {out_path}（{len(text.encode('utf-8'))} 字节）")
    else:
        print(f"[missing-only] 新增 {len(result['added'])} 条；保留现有 {len(existing)} 条"
              f"（其中 {len(result['keptExistingDiff'])} 条英文与代码不同，未覆盖）；"
              f"写入 {out_path}（{len(text.encode('utf-8'))} 字节）")
        if result["keptExistingDiff"]:
            print("  以下条目保留 JSON 现有英文（如确认要用代码英文，请运行 --resync）：")
            for d in result["keptExistingDiff"]:
                print(f"  - {d['zh']!r}: 文件={d['fileEn']!r} / 代码={d['codeEn']!r}")
    print(f"[extract-localization] 内置键清单 {len(extracted['builtinKeys'])} 条 → {manifest_path}")
    emit_report()
    return 0


if __name__ == "__main__":
    sys.exit(main())
