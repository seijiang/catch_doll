#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""亿万娃娃屋 · 藏品配表工坊 本地服务器（仅标准库，离线可用）。

功能：
  * 在 http://127.0.0.1:8765/ 提供 tools/catalog-editor 静态页面；
  * 启动时从工程 Assets/Resources/Catalog/catalog.json 同步 catalog.json / catalog-data.js（离线内嵌数据）；
  * POST /api/save：把页面导出的目录校验后写回工程 catalog.json，并同步镜像与内嵌数据。

用法：
  python tools/catalog-editor/serve.py                 # 默认端口 8765，写入工程 catalog.json
  python tools/catalog-editor/serve.py --port 9000
  python tools/catalog-editor/serve.py --sync-only     # 只同步镜像与 catalog-data.js 后退出
  # 验证/测试时可用 --catalog 指向临时副本，避免改动正式工程文件：
  python serve.py --port 8765 --catalog D:/tmp/catalog.json --mirror D:/tmp/mirror.json --data-js D:/tmp/catalog-data.js

注意：默认只监听 127.0.0.1；不带 --catalog 时才会写回工程文件。
"""
from __future__ import annotations

import argparse
import base64
import json
import os
import re
import sys
import tempfile
import threading
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlparse

HERE = Path(__file__).resolve().parent
PROJECT_ROOT = HERE.parent.parent
DEFAULT_CATALOG = PROJECT_ROOT / "Assets" / "Resources" / "Catalog" / "catalog.json"
DEFAULT_MIRROR = HERE / "catalog.json"
DEFAULT_DATA_JS = HERE / "catalog-data.js"

ITEM_COUNT = 48
FIELDS = ["id", "rarity", "name", "category", "basePrice", "desc", "glyph", "accent", "sub"]
HEX_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")
RARITIES = (3, 4, 5, 6)


def to_int(value):
    if isinstance(value, bool):
        return None
    if isinstance(value, int):
        return value
    if isinstance(value, float) and value.is_integer():
        return int(value)
    if isinstance(value, str) and value.strip():
        try:
            f = float(value.strip())
        except ValueError:
            return None
        if f.is_integer():
            return int(f)
    return None


def to_text(value):
    return "" if value is None else str(value)


def validate_catalog(data):
    """与 catalog-core.js / CollectibleDatabase.ValidateCatalog 对齐的校验。

    返回 (errors, normalized_items)；errors 非空时 normalized_items 为 None。
    """
    errors = []
    if not isinstance(data, dict) or not isinstance(data.get("items"), list):
        return ["JSON 缺少 items 数组（应形如 {\"items\": [...]}）"], None
    raw_items = data["items"]
    if len(raw_items) != ITEM_COUNT:
        errors.append(f"目录应为 {ITEM_COUNT} 件藏品，当前 {len(raw_items)} 件")
    seen = set()
    bands = {r: {"min": None, "max": None, "count": 0} for r in RARITIES}
    items = []
    for i, raw in enumerate(raw_items):
        if not isinstance(raw, dict):
            errors.append(f"第 {i + 1} 项不是对象")
            continue
        it = {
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
        items.append(it)
        label = it["id"].strip() or f"第 {i + 1} 项"
        if not it["id"].strip():
            errors.append(f"第 {i + 1} 项缺少 id")
        elif it["id"].strip() in seen:
            errors.append(f"重复 id：{it['id'].strip()}")
        else:
            seen.add(it["id"].strip())
        for field, text in (("name", "名称 name"), ("category", "类别 category"), ("desc", "描述 desc"), ("glyph", "glyph（缺字）")):
            if not it[field].strip():
                errors.append(f"{label}：缺少{text}")
        if it["rarity"] not in RARITIES:
            errors.append(f"{label}：星级必须为 3–6 的整数")
        if it["basePrice"] is None or it["basePrice"] <= 0:
            errors.append(f"{label}：basePrice 必须为正整数")
        if not HEX_RE.match(it["accent"]):
            errors.append(f"{label}：accent 颜色应为 #RRGGBB")
        if not HEX_RE.match(it["sub"]):
            errors.append(f"{label}：sub 颜色应为 #RRGGBB")
        if it["rarity"] in RARITIES and it["basePrice"] is not None and it["basePrice"] > 0:
            b = bands[it["rarity"]]
            b["min"] = it["basePrice"] if b["min"] is None else min(b["min"], it["basePrice"])
            b["max"] = it["basePrice"] if b["max"] is None else max(b["max"], it["basePrice"])
            b["count"] += 1
    for r in RARITIES:
        if bands[r]["count"] == 0:
            errors.append(f"{r}★ 没有任何物品")
        elif r < 6 and bands[r + 1]["count"] and bands[r]["max"] >= bands[r + 1]["min"]:
            errors.append(f"价格带重叠：{r}★ 上限 {bands[r]['max']} 不低于 {r + 1}★ 下限 {bands[r + 1]['min']}")
    if errors:
        return errors, None
    return [], items


def canonical_json(items):
    """与 CollectibleDatabase.ExportCatalogJson() / CatalogCore.serializeCatalog() 逐字一致。"""
    ordered = []
    for it in items:
        ordered.append({k: (int(it[k]) if k in ("rarity", "basePrice") else str(it[k])) for k in FIELDS})
    return json.dumps({"items": ordered}, ensure_ascii=False, indent=2) + "\n"


def data_js_text(catalog_text):
    return ("// 自动生成：与 Assets/Resources/Catalog/catalog.json 同步；请勿手工编辑。\n"
            "window.CATALOG_DATA = " + catalog_text.rstrip("\n") + ";\n")


def write_text_atomic(path: Path, text: str):
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp_name = tempfile.mkstemp(prefix=path.name + ".", suffix=".tmp", dir=str(path.parent))
    try:
        with os.fdopen(fd, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text)
            fh.flush()
            os.fsync(fh.fileno())
        os.replace(tmp_name, path)
    finally:
        if os.path.exists(tmp_name):
            try:
                os.remove(tmp_name)
            except OSError:
                pass


def read_catalog(path: Path):
    """读取并校验目录文件；返回 (text, items) 或抛出 ValueError。"""
    text = path.read_text(encoding="utf-8")
    try:
        data = json.loads(text)
    except json.JSONDecodeError as exc:
        raise ValueError(f"JSON 解析失败：{exc}") from exc
    errors, items = validate_catalog(data)
    if errors:
        raise ValueError("目录校验失败：\n" + "\n".join(errors))
    return canonical_json(items), items


def sync_outputs(catalog: Path, mirror: Path, data_js: Path):
    """从工程 catalog.json 生成镜像与内嵌数据；返回规范化后的 catalog 文本。"""
    text, _items = read_catalog(catalog)
    if mirror.resolve() != catalog.resolve():
        write_text_atomic(mirror, text)
    write_text_atomic(data_js, data_js_text(text))
    atlas = DEFAULT_CATALOG.parent.parent / 'FairgroundIcons' / 'Treasures.png'
    if atlas.exists():
        target = HERE / 'catalog-atlas.js'
        data = base64.b64encode(atlas.read_bytes()).decode('ascii')
        script = 'window.CATALOG_ATLAS_DATA = "data:image/png;base64,' + data + '";\n'
        if not target.exists() or target.read_text('utf-8') != script:
            write_text_atomic(target, script)
    return text


class EditorServer(ThreadingHTTPServer):
    allow_reuse_address = True
    daemon_threads = True

    def __init__(self, addr, handler, catalog_path: Path, mirror_path: Path, data_js_path: Path):
        super().__init__(addr, handler)
        self.catalog_path = catalog_path
        self.mirror_path = mirror_path
        self.data_js_path = data_js_path


class EditorHandler(SimpleHTTPRequestHandler):
    server_version = "CatalogEditor/1.0"

    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(HERE), **kwargs)

    def log_message(self, fmt, *args):
        sys.stdout.write("[catalog-editor] " + (fmt % args) + "\n")
        sys.stdout.flush()

    def end_headers(self):
        # 本地开发工具：禁用缓存，避免保存/同步后浏览器仍读旧文件。
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def _send_json(self, status, payload):
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        parsed = urlparse(self.path)
        if parsed.path == "/api/health":
            self._send_json(200, {
                "ok": True,
                "catalogPath": str(self.server.catalog_path),
                "mirrorPath": str(self.server.mirror_path),
                "dataJsPath": str(self.server.data_js_path),
                "catalogExists": self.server.catalog_path.exists(),
            })
            return
        if parsed.path in ("/", ""):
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
        if length <= 0 or length > 2_000_000:
            self._send_json(400, {"ok": False, "error": "请求体为空或过大（上限 2MB）"})
            return
        raw = self.rfile.read(length)
        try:
            data = json.loads(raw.decode("utf-8-sig"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            self._send_json(400, {"ok": False, "error": "JSON 解析失败：" + str(exc)})
            return
        errors, items = validate_catalog(data)
        if errors:
            self._send_json(400, {"ok": False, "errors": errors})
            return
        text = canonical_json(items)
        try:
            write_text_atomic(self.server.catalog_path, text)
            if self.server.mirror_path.resolve() != self.server.catalog_path.resolve():
                write_text_atomic(self.server.mirror_path, text)
            write_text_atomic(self.server.data_js_path, data_js_text(text))
        except OSError as exc:
            self._send_json(500, {"ok": False, "error": "写入失败：" + str(exc)})
            return
        self._send_json(200, {
            "ok": True,
            "items": len(items),
            "bytes": len(text.encode("utf-8")),
            "catalogPath": str(self.server.catalog_path),
            "mirrorPath": str(self.server.mirror_path),
            "dataJsPath": str(self.server.data_js_path),
        })


def main(argv=None):
    parser = argparse.ArgumentParser(description="藏品配表工坊本地服务器（仅标准库）")
    parser.add_argument("--host", default="127.0.0.1", help="监听地址，默认 127.0.0.1")
    parser.add_argument("--port", type=int, default=8765, help="监听端口，默认 8765")
    parser.add_argument("--open", action="store_true", help="启动成功后打开系统浏览器")
    parser.add_argument("--catalog", default=str(DEFAULT_CATALOG), help="写回的 catalog.json 路径（默认指向工程 Assets/Resources/Catalog/catalog.json）")
    parser.add_argument("--mirror", default=str(DEFAULT_MIRROR), help="同步的镜像 catalog.json 路径（默认本目录）")
    parser.add_argument("--data-js", default=str(DEFAULT_DATA_JS), help="同步的离线内嵌数据 catalog-data.js（默认本目录）")
    parser.add_argument("--sync-only", action="store_true", help="只从 catalog.json 同步镜像与 catalog-data.js 后退出")
    args = parser.parse_args(argv)

    catalog = Path(args.catalog).resolve()
    mirror = Path(args.mirror).resolve()
    data_js = Path(args.data_js).resolve()

    if args.sync_only:
        try:
            if not catalog.exists():
                print(f"找不到 catalog.json：{catalog}", file=sys.stderr)
                return 1
            sync_outputs(catalog, mirror, data_js)
            print(f"已同步：{catalog} -> {mirror} / {data_js}")
            return 0
        except (OSError, ValueError) as exc:
            print(f"同步失败：{exc}", file=sys.stderr)
            return 1

    # 启动时如工程 catalog.json 存在则同步镜像与离线内嵌数据；损坏时保留旧镜像并继续启动，便于页面查看/修复。
    if catalog.exists():
        try:
            sync_outputs(catalog, mirror, data_js)
            print(f"已从 {catalog} 同步 catalog.json / catalog-data.js")
        except (OSError, ValueError) as exc:
            print(f"警告：启动同步失败（继续启动，写入时仍会校验）：{exc}", file=sys.stderr)

    server = EditorServer((args.host, args.port), EditorHandler, catalog, mirror, data_js)
    actual_port = server.server_address[1]
    print(f"亿万娃娃屋 · 藏品配表工坊：http://{args.host}:{actual_port}/")
    print(f"写回目标：{catalog}")
    print("按 Ctrl+C 停止。")
    if args.open:
        import webbrowser
        webbrowser.open(f"http://127.0.0.1:{actual_port}/")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\n已停止。")
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
