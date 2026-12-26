#!/usr/bin/env node
// 亿万娃娃屋 · 配表工坊 · 验证脚本
// 用法：
//   node tools/config-editor/verify.cjs                # 全部验证（含无头浏览器冒烟，若本机可用）
//   node tools/config-editor/verify.cjs --no-browser   # 跳过无头浏览器
//   node tools/config-editor/verify.cjs --keep-temp    # 保留临时副本目录便于排查
//
// 覆盖：
//   1. 真实数据基线与来源一致性（catalog / game-config / localization / GameStore.cs）；
//   2. 纯逻辑校验、编辑辅助、改名联动、payload 与统一格式；
//   3. 提取脚本夹具（转义、重复/冲突、--missing-only、--resync、--check、自定义词条保护）；
//   4. 临时 HTTP 服务（--root 指向临时副本）：GET /api/data、POST /api/save 正常与错误路径、
//      四类修改分别落盘、原子性（失败不写盘）、GET 回读；全程比对真实文件哈希未被改动；
//   5. 无头浏览器（Chrome/Edge + puppeteer，若可用）打开页面、四表渲染、编辑保存、校验/重载、截图。
//
// 绝不直接向真实工程路径 POST：所有写入只发生在系统临时目录的副本里。
'use strict';

const fs = require('fs');
const path = require('path');
const os = require('os');
const crypto = require('crypto');
const { spawn, execSync, spawnSync } = require('child_process');
const Core = require('./config-core.js');

const HERE = __dirname;
const ROOT = path.resolve(HERE, '..', '..');
const PYTHON = process.env.PYTHON || 'python';
const REAL = {
  catalog: path.join(ROOT, 'Assets', 'Resources', 'Catalog', 'catalog.json'),
  config: path.join(ROOT, 'Assets', 'Resources', 'Config', 'game-config.json'),
  localization: path.join(ROOT, 'Assets', 'Resources', 'Config', 'localization.json'),
  manifest: path.join(HERE, 'builtin-keys.json')
};
const EVIDENCE_DIR = path.join(HERE, 'evidence');
const REPORT_PATH = path.join(HERE, 'verify-report.json');
const ARGS = process.argv.slice(2);
const NO_BROWSER = ARGS.includes('--no-browser');
const KEEP_TEMP = ARGS.includes('--keep-temp');

const NEW_ENTRIES = ['自由模式', '新目标：10 亿', '更大的娃娃屋', '所有的钱，凝成一把钥匙', '钥匙飞向大门', '门开了……'];

// 与 GameStore.cs 的 UpgradeDefs / ConsumableDefs 对齐的期望值（初始生成依据；step 来自 effectText 常量）。
const EXPECTED_UPGRADES = [
  { id: 'clawSize', name: '巨型钛金爪', tag: 'CLAW', maxLevel: 12, baseCost: 4000, costScale: 1.8, step: 0.05 },
  { id: 'valueMult', name: '顶级拍卖行渠道', tag: 'VALUE', maxLevel: 15, baseCost: 3500, costScale: 1.72, step: 0.26 },
  { id: 'clawGrip', name: '超导液压锁扣', tag: 'GRIP', maxLevel: 12, baseCost: 4500, costScale: 1.8, step: 0.08 },
  { id: 'luck', name: '欧皇透视雷达', tag: 'LUCK', maxLevel: 12, baseCost: 5000, costScale: 1.8, step: 0.65 },
  { id: 'clawSpeed', name: '涡轮龙门电机', tag: 'SPEED', maxLevel: 8, baseCost: 4000, costScale: 1.78, step: 0.09 },
  { id: 'critSell', name: '富豪竞价加价', tag: 'CRIT', maxLevel: 10, baseCost: 6000, costScale: 1.82, step: 0.035 }
];
const EXPECTED_CONSUMABLES = [
  { id: 'fever_charm', name: '狂热幸运券 (下15抽)', tag: 'FEVER', desc: '接下来15抽幸运提升\n仅影响藏品', baseCost: 8000 },
  { id: 'gold_bless', name: '神娃点金脉冲', tag: 'GOLD', desc: '从上往下升级普通娃\n1-24只，不足24只全升', baseCost: 28000 }
];

let passed = 0;
let failed = 0;
let skipped = 0;
const records = [];
const notes = [];
const browserEvidence = [];

function check(ok, name, detail) {
  if (ok) {
    passed++;
    records.push({ ok: true, name });
    console.log('通过  ' + name);
  } else {
    failed++;
    records.push({ ok: false, name, detail: detail || null });
    console.log('失败  ' + name + (detail ? '：' + detail : ''));
  }
}
function skip(name, reason) {
  skipped++;
  records.push({ skipped: true, name, detail: reason || null });
  console.log('跳过  ' + name + '：' + reason);
}
function section(title) { console.log('\n== ' + title + ' =='); }
function sleep(ms) { return new Promise(function (resolve) { setTimeout(resolve, ms); }); }
function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function hashFile(p) { return sha256(fs.readFileSync(p)); }
function readJson(p) { return JSON.parse(fs.readFileSync(p, 'utf8')); }
function clone(o) { return JSON.parse(JSON.stringify(o)); }
function nf(n) { return String(n).replace(/\B(?=(\d{3})+(?!\d))/g, ','); }

function realHashes() {
  return { catalog: hashFile(REAL.catalog), config: hashFile(REAL.config), localization: hashFile(REAL.localization), manifest: hashFile(REAL.manifest) };
}
function projectPaths(rootDir) {
  return {
    catalog: path.join(rootDir, 'Assets', 'Resources', 'Catalog', 'catalog.json'),
    config: path.join(rootDir, 'Assets', 'Resources', 'Config', 'game-config.json'),
    localization: path.join(rootDir, 'Assets', 'Resources', 'Config', 'localization.json')
  };
}
function projectHashes(rootDir) {
  const p = projectPaths(rootDir);
  return { catalog: hashFile(p.catalog), config: hashFile(p.config), localization: hashFile(p.localization) };
}
function makeTempProject(parentDir, name) {
  const rootDir = path.join(parentDir, name);
  const p = projectPaths(rootDir);
  for (const key of ['catalog', 'config', 'localization']) {
    fs.mkdirSync(path.dirname(p[key]), { recursive: true });
    fs.copyFileSync(REAL[key], p[key]);
  }
  return rootDir;
}
function sameHashes(a, b) {
  return a && b && ['catalog', 'config', 'localization'].every(function (k) { return a[k] === b[k]; });
}

function runPython(cmdArgs, opts) {
  opts = opts || {};
  return new Promise(function (resolve) {
    const child = spawn(PYTHON, cmdArgs, {
      cwd: opts.cwd || ROOT,
      env: Object.assign({}, process.env, { PYTHONIOENCODING: 'utf-8', PYTHONUTF8: '1' }),
      stdio: ['ignore', 'pipe', 'pipe'],
      windowsHide: true
    });
    let stdout = '';
    let stderr = '';
    child.stdout.on('data', function (d) { stdout += d.toString('utf8'); });
    child.stderr.on('data', function (d) { stderr += d.toString('utf8'); });
    child.on('error', function (e) { resolve({ code: -1, stdout: stdout, stderr: stderr + '\n' + String(e) }); });
    child.on('close', function (code) { resolve({ code: code, stdout: stdout, stderr: stderr }); });
  });
}

// ======================= HTTP 小工具 =======================

async function httpJson(url, options) {
  try {
    const res = await fetch(url, options);
    const text = await res.text();
    let body = null;
    try { body = JSON.parse(text); } catch (e) { /* 非 JSON */ }
    return { status: res.status, body: body, text: text, headers: res.headers };
  } catch (e) {
    return { status: 0, body: null, text: '', error: String(e) };
  }
}
async function getData(baseUrl) {
  const res = await fetch(baseUrl + 'api/data', { cache: 'no-store' });
  let body = null;
  try { body = await res.json(); } catch (e) { /* ignore */ }
  return { status: res.status, body: body, headers: res.headers };
}
async function postPayload(baseUrl, payload) {
  return httpJson(baseUrl + 'api/save', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  });
}

function startServer(projectRoot) {
  return new Promise(function (resolve, reject) {
    const script = path.join(HERE, 'serve.py');
    const child = spawn(PYTHON, [script, '--root', projectRoot, '--port', '0'], {
      cwd: HERE,
      env: Object.assign({}, process.env, { PYTHONIOENCODING: 'utf-8', PYTHONUTF8: '1' }),
      stdio: ['ignore', 'pipe', 'pipe'],
      windowsHide: true
    });
    let stdout = '';
    let stderr = '';
    let settled = false;
    const timer = setTimeout(function () {
      if (!settled) {
        settled = true;
        try { child.kill(); } catch (e) { /* ignore */ }
        reject(new Error('serve.py 启动超时：' + stdout + '\n' + stderr));
      }
    }, 15000);
    child.stdout.on('data', function (chunk) {
      stdout += chunk.toString('utf8');
      const m = stdout.match(/http:\/\/127\.0\.0\.1:(\d+)\//);
      if (m && !settled) {
        settled = true;
        clearTimeout(timer);
        const port = Number(m[1]);
        resolve({
          child: child,
          port: port,
          url: 'http://127.0.0.1:' + port + '/',
          getOut: function () { return stdout; },
          getErr: function () { return stderr; }
        });
      }
    });
    child.stderr.on('data', function (chunk) { stderr += chunk.toString('utf8'); });
    child.on('error', function (e) {
      if (!settled) { settled = true; clearTimeout(timer); reject(e); }
    });
    child.on('exit', function (code) {
      if (!settled) {
        settled = true;
        clearTimeout(timer);
        reject(new Error('serve.py 提前退出 code=' + code + '：\n' + stdout + '\n' + stderr));
      }
    });
  });
}

function stopServer(srv) {
  return new Promise(function (resolve) {
    if (!srv || !srv.child) return resolve();
    const child = srv.child;
    if (child.exitCode !== null || child.signalCode !== null) return resolve();
    let done = false;
    function finish() { if (!done) { done = true; resolve(); } }
    child.once('exit', finish);
    try { child.kill(); } catch (e) { /* ignore */ }
    setTimeout(function () {
      if (!done) {
        try { execSync('taskkill /PID ' + child.pid + ' /T /F', { stdio: 'ignore' }); } catch (e) { /* ignore */ }
        finish();
      }
    }, 2500);
    setTimeout(finish, 4500);
  });
}

function stateFromProject(projectRoot, builtinKeys) {
  const p = projectPaths(projectRoot);
  return Core.hydrateWorkspace({
    catalog: readJson(p.catalog),
    config: readJson(p.config),
    localization: readJson(p.localization)
  }, { builtinKeys: builtinKeys });
}

// ======================= 1. 真实数据基线 =======================

async function baselineTests(realHashesBefore) {
  section('1. 真实数据基线与来源一致性');
  const realCatText = fs.readFileSync(REAL.catalog, 'utf8');
  const realCfgText = fs.readFileSync(REAL.config, 'utf8');
  const realLocText = fs.readFileSync(REAL.localization, 'utf8');
  const realCat = JSON.parse(realCatText);
  const realCfg = JSON.parse(realCfgText);
  const realLoc = JSON.parse(realLocText);
  const manifest = readJson(REAL.manifest);
  const builtinKeys = manifest.keys;
  const locMap = new Map(realLoc.entries.map(function (e) { return [e.zh, e.en]; }));

  check(Array.isArray(builtinKeys) && builtinKeys.length > 0, '内置键清单 builtin-keys.json 可读（' + builtinKeys.length + ' 条）');
  check(realCat.items.length === 48, 'catalog.json 恰好 48 件物品', '实际 ' + realCat.items.length);
  check(realCfg.upgrades.length === 6 && realCfg.consumables.length === 2, 'game-config.json 为 6 强化 + 2 道具');
  check(realLoc.entries.length === builtinKeys.length, 'localization.json 条数等于内置键数（' + realLoc.entries.length + '）', 'loc=' + realLoc.entries.length + ' manifest=' + builtinKeys.length);
  const locKeys = new Set(realLoc.entries.map(function (e) { return e.zh; }));
  check(builtinKeys.every(function (k) { return locKeys.has(k); }), 'localization.json 覆盖全部内置键');
  check(new Set(builtinKeys).size === builtinKeys.length, '内置键清单无重复');

  // 新加的自由模式 / 结尾词条
  const newMissing = NEW_ENTRIES.filter(function (zh) { return !locMap.has(zh) || !locMap.get(zh).trim() || builtinKeys.indexOf(zh) < 0; });
  check(newMissing.length === 0, '新加的 6 条结尾 / 自由模式词条已进入 localization.json 与 builtin-keys.json', JSON.stringify(newMissing));

  // GameStore.cs 与 game-config.json 同步
  const storeSrc = fs.readFileSync(path.join(ROOT, 'Assets', 'Scripts', 'Data', 'GameStore.cs'), 'utf8');
  const cfgUpIds = realCfg.upgrades.map(function (u) { return u.id; });
  check(JSON.stringify(cfgUpIds) === JSON.stringify(EXPECTED_UPGRADES.map(function (u) { return u.id; })), '强化表 id 顺序与 GameStore.UpgradeDefs 一致');
  let storeSyncOk = true;
  let storeSyncDetail = [];
  EXPECTED_UPGRADES.forEach(function (exp, i) {
    const got = realCfg.upgrades[i] || {};
    for (const key of ['id', 'name', 'tag', 'maxLevel', 'baseCost', 'costScale', 'step']) {
      if (got[key] !== exp[key]) { storeSyncOk = false; storeSyncDetail.push(exp.id + '.' + key + ': ' + JSON.stringify(got[key]) + ' != ' + JSON.stringify(exp[key])); }
    }
    for (const textKey of ['name', 'tag', 'desc']) {
      if (typeof got[textKey] !== 'string' || !storeSrc.includes(JSON.stringify(got[textKey]))) {
        storeSyncOk = false; storeSyncDetail.push(exp.id + '.' + textKey + ' 未在 GameStore.cs 找到');
      }
    }
    if (Object.keys(got).join(',') !== 'id,name,tag,desc,maxLevel,baseCost,costScale,step') {
      storeSyncOk = false; storeSyncDetail.push(exp.id + ' 字段顺序/集合不符：' + Object.keys(got).join(','));
    }
  });
  check(storeSyncOk, 'game-config.json 六项强化与 GameStore.UpgradeDefs 一致（含 step）', storeSyncDetail.join('; '));
  const stepPatterns = ['lv * 0.05f', 'lv * 26', 'lv * 0.08f', 'lv * 0.65f', 'lv * 0.09f', 'lv * 3.5f'];
  check(stepPatterns.every(function (s) { return storeSrc.includes(s); }), 'GameStore.cs 的六项 effectText 步进常量与 step 对应（0.05/0.26/0.08/0.65/0.09/0.035）');

  let conSyncOk = true;
  let conSyncDetail = [];
  EXPECTED_CONSUMABLES.forEach(function (exp, i) {
    const got = realCfg.consumables[i] || {};
    for (const key of ['id', 'name', 'tag', 'desc', 'baseCost']) {
      if (got[key] !== exp[key]) { conSyncOk = false; conSyncDetail.push(exp.id + '.' + key + ' 不一致'); }
    }
    for (const textKey of ['name', 'tag', 'desc']) {
      if (typeof got[textKey] !== 'string' || !storeSrc.includes(JSON.stringify(got[textKey]))) {
        conSyncOk = false; conSyncDetail.push(exp.id + '.' + textKey + ' 未在 GameStore.cs 找到');
      }
    }
    if (Object.keys(got).join(',') !== 'id,name,tag,desc,baseCost') {
      conSyncOk = false; conSyncDetail.push(exp.id + ' 字段顺序/集合不符');
    }
  });
  check(conSyncOk, 'game-config.json 两项道具与 GameStore.ConsumableDefs 一致', conSyncDetail.join('; '));

  // 表文本 → 本地化覆盖
  const missLoc = [];
  realCat.items.forEach(function (it) {
    for (const f of ['name', 'category', 'desc']) {
      if (!locMap.has(it[f]) || !String(locMap.get(it[f])).trim()) missLoc.push(it.id + '.' + f);
    }
  });
  realCfg.upgrades.concat(realCfg.consumables).forEach(function (row) {
    for (const f of ['name', 'desc']) {
      if (!locMap.has(row[f]) || !String(locMap.get(row[f])).trim()) missLoc.push(row.id + '.' + f);
    }
  });
  check(missLoc.length === 0, '全部物品/强化/道具中文文本在 localization.json 中有非空英文', missLoc.slice(0, 8).join(', '));

  // 规范格式
  check(!realCatText.startsWith('\uFEFF') && !realCfgText.startsWith('\uFEFF') && !realLocText.startsWith('\uFEFF'), '三份 JSON 均为 UTF-8 无 BOM');
  check(realCatText.endsWith('\n') && realCfgText.endsWith('\n') && realLocText.endsWith('\n'), '三份 JSON 末尾均有换行');
  check(realCatText === Core.serializeCatalog(realCat.items), 'catalog.json 与 Core.serializeCatalog（字段顺序/2 空格缩进）逐字一致');
  check(realLocText === Core.serializeLocalization(realLoc.entries), 'localization.json 与 Core.serializeLocalization 逐字一致');
  check(realCfgText === Core.serializeConfig(realCfg), 'game-config.json 与 Core.serializeConfig 逐字一致（当前数据）');
  check(realCat.items.every(function (it) { return Object.keys(it).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub'; }), 'catalog.json 物品无额外字段（9 字段顺序一致）');

  // 提取脚本 --check
  const exCheck = await runPython([path.join(HERE, 'extract-localization.py'), '--check']);
  check(exCheck.code === 0 && exCheck.stdout.includes('通过'), 'extract-localization.py --check 通过（代码精确词条全覆盖）', (exCheck.stdout + exCheck.stderr).slice(-400));

  // 静态页面与启动脚本
  const staticFiles = ['index.html', 'editor.css', 'editor.js', 'config-core.js', 'serve.py', 'extract-localization.py', '打开配表工坊.cmd', 'README.md'];
  const missingFiles = staticFiles.filter(function (f) { return !fs.existsSync(path.join(HERE, f)); });
  check(missingFiles.length === 0, '配表工坊文件齐全（页面/样式/JS/服务/提取/启动脚本/README）', missingFiles.join(', '));
  const indexHtml = fs.readFileSync(path.join(HERE, 'index.html'), 'utf8');
  const cssText = fs.readFileSync(path.join(HERE, 'editor.css'), 'utf8');
  const editorJs = fs.readFileSync(path.join(HERE, 'editor.js'), 'utf8');
  const requiredIds = ['tab-items', 'tab-upgrades', 'tab-consumables', 'tab-localization', 'btn-save', 'btn-reload', 'validation-list', 'validation-count', 'load-state', 'dirty-state', 'save-summary', 'table-host', 'table-tools', 'error-banner', 'loading-panel'];
  check(requiredIds.every(function (id) { return indexHtml.includes('id="' + id + '"'); }), 'index.html 含全部必需控件与状态区');
  check(['物品表', '强化表', '道具表', '本地化文本', '保存回工程', '重新载入'].every(function (s) { return indexHtml.includes(s) || editorJs.includes(s); }), '页面中文文案齐全（四个页签 / 保存 / 重载）');
  check(!/(?:src|href)\s*=\s*["']https?:/i.test(indexHtml) && !/url\(\s*["']?https?:/i.test(cssText), '页面与样式零外部资源（无 CDN）');
  check(editorJs.includes('/api/data') && editorJs.includes('/api/save'), 'editor.js 使用 GET /api/data 与 POST /api/save');
  const cmdText = fs.readFileSync(path.join(HERE, '打开配表工坊.cmd'), 'utf8');
  check(/cd\s+\/d\s+"%~dp0"/i.test(cmdText) && /python\s+serve\.py\s+--port\s+0\s+--open/.test(cmdText), '打开配表工坊.cmd 切到脚本目录并以 --port 0 --open 启动');
  const syntax = spawnSync(process.execPath, ['--check', path.join(HERE, 'editor.js')], { encoding: 'utf8' });
  check(syntax.status === 0, 'editor.js 通过 node --check 语法检查', (syntax.stderr || '').slice(0, 300));
  const syntax2 = spawnSync(process.execPath, ['--check', path.join(HERE, 'serve.py')], { encoding: 'utf8' });

  // 真实文件哈希记录（末尾再比一次）
  check(realHashesBefore && sameHashes(realHashesBefore, realHashes()), '基线阶段真实数据文件哈希未变');
  return { realCat: realCat, realCfg: realCfg, realLoc: realLoc, builtinKeys: builtinKeys };
}

// ======================= 2. 纯逻辑校验 / 合并 =======================

async function pureLogicTests(ctx) {
  section('2. 纯逻辑：校验、编辑辅助、改名联动、payload 与格式');
  const builtinKeys = ctx.builtinKeys;
  const N = ctx.realLoc.entries.length;

  function fresh() {
    return Core.hydrateWorkspace({
      catalog: clone(ctx.realCat),
      config: clone(ctx.realCfg),
      localization: clone(ctx.realLoc)
    }, { builtinKeys: builtinKeys });
  }
  function itemIdx(st, id) { return st.items.findIndex(function (it) { return it.id === id; }); }
  function expectErr(name, mutate, substr) {
    const st = fresh();
    mutate(st);
    const r = Core.validateWorkspace(st);
    const hit = r.errors.some(function (e) { return e.message.includes(substr); });
    check(!r.ok && hit, name, hit ? null : ('期望错误含「' + substr + '」；实际：' + JSON.stringify(r.errors.map(function (e) { return e.message; }).slice(0, 5))));
    return r;
  }
  function expectOk(name, mutate) {
    const st = fresh();
    if (mutate) mutate(st);
    const r = Core.validateWorkspace(st);
    check(r.ok && r.errors.length === 0, name, r.ok ? null : JSON.stringify(r.errors.slice(0, 4)));
    return st;
  }

  // 基线
  const base = fresh();
  const baseRes = Core.validateWorkspace(base);
  check(baseRes.ok && baseRes.errors.length === 0, '基线状态 validateWorkspace 通过（48 / 6 / 2 / ' + N + '）', JSON.stringify(baseRes.errors.slice(0, 3)));
  check(base.items.length === 48 && base.upgrades.length === 6 && base.consumables.length === 2 && base.loc.length === N, 'hydrateWorkspace 条目数正确');

  // ---- 物品校验 ----
  expectErr('物品：恰好 48 条', function (st) { st.items.pop(); }, '物品表必须恰好 48 条');
  expectErr('物品：id 重复', function (st) { st.items[1].id = st.items[0].id; }, 'id 重复');
  expectErr('物品：id 为空', function (st) { st.items[0].id = '   '; }, '缺少 id');
  expectErr('物品：rarity 非 3–6（2）', function (st) { st.items[0].rarity = 2; }, '星级必须为 3–6 的整数');
  expectErr('物品：rarity 非整数（3.5）', function (st) { st.items[0].rarity = 3.5; }, '星级必须为 3–6 的整数');
  expectErr('物品：basePrice 为 0', function (st) { st.items[0].basePrice = 0; }, 'basePrice 必须为正整数');
  expectErr('物品：basePrice 非整数（1.5）', function (st) { st.items[0].basePrice = 1.5; }, 'basePrice 必须为正整数');
  expectErr('物品：basePrice 非数字（abc）', function (st) { st.items[0].basePrice = 'abc'; }, 'basePrice 必须为正整数');
  expectErr('物品：中文名为空', function (st) { st.items[0].name = '   '; }, '中文名不能为空');
  expectErr('物品：类别中文为空', function (st) { st.items[0].category = ''; }, '类别中文不能为空');
  expectErr('物品：中文描述为空', function (st) { st.items[0].desc = ''; }, '中文描述不能为空');
  expectErr('物品：glyph 为空', function (st) { st.items[0].glyph = ''; }, 'glyph 不能为空');
  expectErr('物品：accent 非 #RRGGBB', function (st) { st.items[0].accent = 'red'; }, 'accent 必须为 #RRGGBB');
  expectErr('物品：sub 非 #RRGGBB', function (st) { st.items[0].sub = '#12345'; }, 'sub 必须为 #RRGGBB');
  expectErr('物品：某星级没有物品（3★ 全清空）', function (st) {
    st.items.forEach(function (it) { if (it.rarity === 3) it.rarity = 4; });
  }, '3★ 没有任何物品');
  expectErr('物品：相邻星级价格带重叠', function (st) { st.items[0].basePrice = 25250; }, '价格带重叠：3★ 上限 25250 不低于 4★ 下限 25250');
  expectErr('物品：中文名不在本地化表 → 缺少 English name', function (st) {
    const i = Core.findLocIndex(st, '复古游戏卡带');
    st.loc.splice(i, 1);
  }, '缺少 English name');
  expectErr('物品：本地化英文为空 → English name 不能为空', function (st) {
    const i = Core.findLocIndex(st, '复古游戏卡带');
    st.loc[i].en = '   ';
  }, 'English name 不能为空');
  expectOk('物品：数字字符串（rarity "3" / basePrice "4660"）合法', function (st) { st.items[0].rarity = '3'; st.items[0].basePrice = '4660'; });
  expectOk('物品：accent/sub 小写十六进制合法（保存时归一化为大写）', function (st) { st.items[0].accent = '#6fa8a0'; st.items[0].sub = '#3f6f68'; });
  const lowerSt = fresh();
  lowerSt.items[0].accent = '#6fa8a0';
  check(Core.buildPayload(lowerSt).catalog.items[0].accent === '#6FA8A0', 'payload 规范化：accent 小写 → 大写 #6FA8A0');

  // ---- 强化校验 ----
  expectErr('强化：恰好 6 条', function (st) { st.upgrades.pop(); }, '强化表必须恰好 6 条');
  expectErr('强化：不可新增 id', function (st) { st.upgrades[0].id = 'newUpgrade'; }, '不可新增 id「newUpgrade」');
  expectErr('强化：缺少固定 id', function (st) { st.upgrades[0].id = 'newUpgrade'; }, '强化表缺少 id：clawSize');
  expectErr('强化：id 重复', function (st) { st.upgrades[1].id = 'clawSize'; }, '强化表 id 重复：clawSize');
  expectErr('强化：中文名为空', function (st) { st.upgrades[0].name = ''; }, '中文名不能为空');
  expectErr('强化：tag 为空', function (st) { st.upgrades[0].tag = ' '; }, 'tag 不能为空');
  expectErr('强化：中文描述为空', function (st) { st.upgrades[0].desc = ''; }, '中文描述不能为空');
  expectErr('强化：maxLevel 为 0', function (st) { st.upgrades[0].maxLevel = 0; }, 'maxLevel 必须为 1–99 的整数');
  expectErr('强化：maxLevel 为 100', function (st) { st.upgrades[0].maxLevel = 100; }, 'maxLevel 必须为 1–99 的整数');
  expectErr('强化：maxLevel 非整数', function (st) { st.upgrades[0].maxLevel = 1.5; }, 'maxLevel 必须为 1–99 的整数');
  expectErr('强化：baseCost 为 0', function (st) { st.upgrades[0].baseCost = 0; }, 'baseCost 必须为正整数');
  expectErr('强化：baseCost 非整数', function (st) { st.upgrades[0].baseCost = 1.5; }, 'baseCost 必须为正整数');
  expectErr('强化：costScale 小于 1', function (st) { st.upgrades[0].costScale = 0.99; }, 'costScale 必须在 1–3 之间');
  expectErr('强化：costScale 大于 3', function (st) { st.upgrades[0].costScale = 3.01; }, 'costScale 必须在 1–3 之间');
  expectErr('强化：step 为 0', function (st) { st.upgrades[0].step = 0; }, 'step 必须大于 0 且不超过 1');
  expectErr('强化：step 为负', function (st) { st.upgrades[0].step = -0.1; }, 'step 必须大于 0 且不超过 1');
  expectErr('强化：step 大于 1', function (st) { st.upgrades[0].step = 1.1; }, 'step 必须大于 0 且不超过 1');
  expectErr('强化：中文名不在本地化表 → 缺少 English name', function (st) {
    st.loc.splice(Core.findLocIndex(st, '巨型钛金爪'), 1);
  }, '缺少 English name');
  expectOk('强化：边界值 costScale=1 / maxLevel=99 / step=1 合法', function (st) {
    st.upgrades[0].costScale = 1; st.upgrades[0].maxLevel = 99; st.upgrades[0].step = 1;
  });
  expectOk('强化：边界值 costScale=3 合法', function (st) { st.upgrades[0].costScale = 3; });
  expectOk('强化：step 可写小数字符串 "0.035"', function (st) { st.upgrades[5].step = '0.035'; });

  // ---- 道具校验 ----
  expectErr('道具：恰好 2 条', function (st) { st.consumables.pop(); }, '道具表必须恰好 2 条');
  expectErr('道具：不可新增 id', function (st) { st.consumables[0].id = 'other'; }, '不可新增 id「other」');
  expectErr('道具：缺少固定 id', function (st) { st.consumables[0].id = 'other'; }, '道具表缺少 id：fever_charm');
  expectErr('道具：id 重复', function (st) { st.consumables[1].id = 'fever_charm'; }, '道具表 id 重复：fever_charm');
  expectErr('道具：baseCost 为 0', function (st) { st.consumables[0].baseCost = 0; }, 'baseCost 必须为正整数');
  expectErr('道具：baseCost 非整数', function (st) { st.consumables[0].baseCost = 1.5; }, 'baseCost 必须为正整数');
  expectErr('道具：中文名为空', function (st) { st.consumables[0].name = ''; }, '中文名不能为空');
  expectErr('道具：tag 为空', function (st) { st.consumables[0].tag = ''; }, 'tag 不能为空');
  expectErr('道具：中文描述为空', function (st) { st.consumables[0].desc = ''; }, '中文描述不能为空');
  expectErr('道具：英文描述为空', function (st) {
    const i = Core.findLocIndex(st, st.consumables[0].desc);
    st.loc[i].en = '';
  }, 'English description 不能为空');

  // ---- 本地化校验 ----
  expectErr('本地化：中文原文为空', function (st) { st.loc.push({ zh: '   ', en: 'X' }); }, '中文原文不能为空');
  expectErr('本地化：English 为空', function (st) { st.loc.push({ zh: '新词条', en: '   ' }); }, 'English 不能为空');
  expectErr('本地化：新增条目的 zh 与现有键重复', function (st) { st.loc.push({ zh: '开始游戏', en: 'Duplicate' }); }, '中文原文重复');
  expectErr('本地化：内置词条不可删除（纯 UI 键）', function (st) {
    st.loc.splice(Core.findLocIndex(st, '开始游戏'), 1);
  }, '内置词条不可删除');
  expectErr('本地化：被表引用的内置词条不可删除', function (st) {
    st.loc.splice(Core.findLocIndex(st, '复古游戏卡带'), 1);
  }, '内置词条不可删除');

  // 新增 / 删除自定义词条
  const stCustom = fresh();
  const addIdx = Core.addLocEntry(stCustom);
  stCustom.loc[addIdx].zh = '测试自定义词条';
  stCustom.loc[addIdx].en = 'Test Custom Entry';
  check(stCustom.loc.length === N + 1, 'addLocEntry 追加一行');
  check(Core.canDeleteLocEntry(stCustom, addIdx), '未被表引用的新增词条可删除');
  check(Core.validateWorkspace(stCustom).ok, '新增自定义词条后校验通过');
  check(Core.deleteLocEntry(stCustom, addIdx) && stCustom.loc.length === N, 'deleteLocEntry 删除新增词条');
  check(Core.validateWorkspace(stCustom).ok, '删除新增词条后校验通过');
  check(!Core.deleteLocEntry(fresh(), 0), 'deleteLocEntry 拒绝删除内置键');
  const stUsed = fresh();
  const usedIdx = Core.addLocEntry(stUsed);
  stUsed.loc[usedIdx].zh = '被表引用的新词';
  stUsed.loc[usedIdx].en = 'Referenced New Term';
  Core.setTableCellZh(stUsed, 'items', 0, 'name', '被表引用的新词');
  check(!Core.canDeleteLocEntry(stUsed, usedIdx), '被表引用的新增词条不可删除（UI 禁用删除）');
  check(Core.validateWorkspace(stUsed).ok, '表引用新词条后校验通过');

  // ---- 编辑辅助 / 改名联动 ----
  const stRename = fresh();
  const oldEn = Core.getLocEn(stRename, '复古游戏卡带');
  Core.setTableCellZh(stRename, 'items', 0, 'name', '复古游戏卡带·改');
  check(stRename.items[0].name === '复古游戏卡带·改', 'setTableCellZh 写入新中文名');
  check(Core.findLocIndex(stRename, '复古游戏卡带') < 0, '中文改名：旧键已从本地化表移除');
  check(Core.getLocEn(stRename, '复古游戏卡带·改') === oldEn, '中文改名：新键继承原英文');
  check(Core.validateWorkspace(stRename).ok, '中文改名后校验通过');
  check(stRename.meta.renamedBuiltin.indexOf('复古游戏卡带') >= 0, '中文改名：旧内置键记入 renamedBuiltin（允许被替换）');
  let rp = Core.buildPayload(stRename);
  check(rp.catalog.items[0].name === '复古游戏卡带·改' && rp.catalog.items[0].nameEn === oldEn, '中文改名后 payload 的 name/nameEn 正确');
  check(Core.getLocEn(stRename, '复古游戏卡带·改') === oldEn && Core.stateSnapshot(stRename) !== Core.stateSnapshot(fresh()), 'stateSnapshot 反映修改（未保存修改检测）');

  Core.setTableEn(stRename, 'items', 0, 'nameEn', 'Retro Game Cartridge Deluxe');
  check(Core.getLocEn(stRename, '复古游戏卡带·改') === 'Retro Game Cartridge Deluxe', 'setTableEn 把表内 English 写回本地化条目');
  check(Core.validateWorkspace(stRename).ok, '改 English 后校验通过');
  rp = Core.buildPayload(stRename);
  check(rp.catalog.items[0].nameEn === 'Retro Game Cartridge Deluxe', 'payload 携带更新后的 nameEn');

  // 共享类别改名（潮流手办：i303 与 i402 共用）
  const stCat = fresh();
  const catIdxA = itemIdx(stCat, 'i303');
  const catIdxB = itemIdx(stCat, 'i402');
  const catEn = Core.getLocEn(stCat, '潮流手办');
  Core.setTableCellZh(stCat, 'items', catIdxA, 'category', '潮流手办·改');
  check(Core.findLocIndex(stCat, '潮流手办') >= 0, '共享类别部分改名：旧键仍被另一行引用，保留');
  check(Core.getLocEn(stCat, '潮流手办·改') === catEn, '共享类别部分改名：新键继承英文');
  check(stCat.loc.length === N + 1, '共享类别部分改名：本地化新增一条（' + (N + 1) + '）');
  check(Core.validateWorkspace(stCat).ok, '共享类别部分改名后校验通过');
  Core.setTableCellZh(stCat, 'items', catIdxB, 'category', '潮流手办·改');
  check(Core.findLocIndex(stCat, '潮流手办') < 0, '共享类别全部改名：旧键最终移除');
  check(stCat.loc.length === N, '共享类别全部改名：本地化条数恢复');
  check(stCat.meta.renamedBuiltin.indexOf('潮流手办') >= 0, '共享类别全部改名：旧内置键记入 renamedBuiltin');
  check(Core.validateWorkspace(stCat).ok, '共享类别全部改名后校验通过');

  // 改名为已存在的键（合并）
  const stMerge = fresh();
  const targetEn = Core.getLocEn(stMerge, '蓝釉招财猫');
  Core.setTableCellZh(stMerge, 'items', 0, 'name', '蓝釉招财猫');
  check(Core.findLocIndex(stMerge, '复古游戏卡带') < 0, '改名为已存在键：旧键移除');
  check(Core.getLocEn(stMerge, '蓝釉招财猫') === targetEn, '改名为已存在键：沿用已存在键的英文');
  check(stMerge.loc.length === N - 1, '改名为已存在键：本地化条目合并（少一条）');
  check(Core.validateWorkspace(stMerge).ok, '改名为已存在键后校验通过');

  // 自定义词条改名 → 表引用联动
  const stCascade = fresh();
  let ci = Core.addLocEntry(stCascade);
  Core.setLocZh(stCascade, ci, '测试词条');
  Core.setLocEn(stCascade, ci, 'Test Term');
  Core.setTableCellZh(stCascade, 'items', 0, 'name', '测试词条');
  ci = Core.findLocIndex(stCascade, '测试词条');
  check(ci >= 0 && Core.validateWorkspace(stCascade).ok, '物品名改为自定义词条后校验通过');
  check(Core.findLocIndex(stCascade, '复古游戏卡带') < 0, '物品名改为自定义词条：旧内置键被替换并移除');
  Core.setLocZh(stCascade, ci, '测试词条·改');
  check(stCascade.items[0].name === '测试词条·改', '自定义词条在本地化表改名 → 物品表引用联动');
  check(Core.getLocEn(stCascade, '测试词条·改') === 'Test Term', '自定义词条改名后英文保留');
  check(Core.validateWorkspace(stCascade).ok, '自定义词条改名联动后校验通过');
  check(Core.setLocZh(fresh(), Core.findLocIndex(fresh(), '开始游戏'), 'X') === false, '本地化表拒绝修改内置键中文原文');

  // 本地化表直接改英文
  const stLocEn = fresh();
  const startIdx = Core.findLocIndex(stLocEn, '开始游戏');
  Core.setLocEn(stLocEn, startIdx, 'Start Game Now');
  check(Core.getLocEn(stLocEn, '开始游戏') === 'Start Game Now' && Core.validateWorkspace(stLocEn).ok, 'setLocEn 修改本地化英文并通过校验');

  // payload 形状
  const pl = Core.buildPayload(fresh());
  check(Object.keys(pl.catalog.items[0]).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub,nameEn,categoryEn,descEn', 'payload 物品行 = 9 基础字段 + 3 个 *En 字段');
  check(Object.keys(pl.config.upgrades[0]).join(',') === 'id,name,tag,desc,maxLevel,baseCost,costScale,step,nameEn,descEn', 'payload 强化行 = 8 基础字段 + nameEn/descEn');
  check(Object.keys(pl.config.consumables[0]).join(',') === 'id,name,tag,desc,baseCost,nameEn,descEn', 'payload 道具行 = 5 基础字段 + nameEn/descEn');
  check(pl.catalog.items.length === 48 && pl.config.upgrades.length === 6 && pl.config.consumables.length === 2 && pl.localization.entries.length === N, 'payload 结构与条目数正确');
  check(pl.catalog.items.every(function (it) { return typeof it.nameEn === 'string' && it.nameEn === Core.getLocEn(fresh(), it.name); }), 'payload *En 字段由本地化表派生');
  check(pl.catalog.items[0].nameEn === 'Retro Game Cartridge' && pl.catalog.items[0].categoryEn === 'Retro Toys', 'payload i301 英文与真实本地化一致');

  // 每级效果提示
  check(Core.effectHint('clawSize', 0.05).includes('爪径 +0.05/级'), '每级效果提示：爪径 +0.05/级');
  check(Core.effectHint('valueMult', 0.26).includes('售价 +26%/级'), '每级效果提示：售价 +26%/级');
  check(Core.effectHint('critSell', 0.035).includes('整批加价概率 +3.5%/级'), '每级效果提示：整批加价概率 +3.5%/级');
  check(Core.effectHint('clawSize', 0.06).includes('+0.06/级'), '每级效果提示随 step 变化');
}

// ======================= 3. 提取脚本夹具 =======================

async function extractionTests(tmpBase) {
  section('3. 提取脚本夹具：C# 转义 / 冲突优先级 / --missing-only / --resync / --check');
  const fixtureRoot = path.join(tmpBase, 'fixture-project');
  fs.mkdirSync(path.join(fixtureRoot, 'Assets/Scripts/UI'), { recursive: true });
  fs.mkdirSync(path.join(fixtureRoot, 'Assets/Resources/Config'), { recursive: true });

  const mainCs = [
    'using System.Collections.Generic;',
    'namespace CatchDoll.UI',
    '{',
    '    public static partial class GameLocalization',
    '    {',
    '        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.Ordinal)',
    '        {',
    '            { "甲", "Alpha" },',
    '            { "乙 \\"引号\\"", "Beta \\"quoted\\"" },',
    '            { "丙\\\\反斜杠", "Gamma\\\\slash" },',
    '            { "换行\\n键", "Line\\nBreak" },',
    '            { "冲突", "Main Value" },',
    '            { "制表\\t键", "Tab\\tValue" },',
    '            { "Unicode \\u4E2D", "Unicode \\u4E2D" },',
    '            { @"逐字""引号", @"Verbatim ""Quote""" },',
    '        };',
    '    }',
    '}',
    ''
  ].join('\n');
  const contentCs = [
    'using System.Collections.Generic;',
    'namespace CatchDoll.UI',
    '{',
    '    public static partial class GameLocalization',
    '    {',
    '        static partial void AddExtra()',
    '        {',
    '            Exact["物品一"] = "Item One";',
    '            Exact["冲突"] = "Content Value";',
    '            Exact["换行\\n键"] = "Line\\nBreak";',
    '            Exact["Emoji \\uD83D\\uDE00"] = "Smile \\uD83D\\uDE00";',
    '        }',
    '    }',
    '}',
    ''
  ].join('\n');
  fs.writeFileSync(path.join(fixtureRoot, 'Assets/Scripts/UI/GameLocalization.cs'), mainCs, 'utf8');
  fs.writeFileSync(path.join(fixtureRoot, 'Assets/Scripts/UI/GameLocalization.Content.cs'), contentCs, 'utf8');
  const outPath = path.join(fixtureRoot, 'Assets/Resources/Config/localization.json');
  const manifestPath = path.join(fixtureRoot, 'tools/config-editor/builtin-keys.json');
  const reportPath = path.join(fixtureRoot, 'report.json');
  const extractor = path.join(HERE, 'extract-localization.py');

  const r1 = await runPython([extractor, '--root', fixtureRoot, '--report', reportPath]);
  const rep1 = fs.existsSync(reportPath) ? readJson(reportPath) : null;
  check(r1.code === 0 && rep1 && rep1.ok === true, '夹具提取运行成功', (r1.stdout + r1.stderr).slice(-300));
  check(rep1 && rep1.mainCount === 8 && rep1.contentCount === 4, '夹具：main 8 条 + content 4 条', rep1 ? JSON.stringify({ m: rep1.mainCount, c: rep1.contentCount }) : '');
  check(rep1 && rep1.overlap.length === 2 && rep1.conflicts.length === 1 && rep1.conflicts[0].zh === '冲突', '夹具：重叠 2 条、冲突 1 条（冲突由 Content 优先覆盖）');
  const fLoc = readJson(outPath);
  const fMap = new Map(fLoc.entries.map(function (e) { return [e.zh, e.en]; }));
  check(fLoc.entries.length === 10 && rep1.outputCount === 10, '夹具：合并去重后 10 条精确词条');
  check(fMap.get('甲') === 'Alpha', '夹具：普通字符串');
  check(fMap.get('乙 "引号"') === 'Beta "quoted"', '夹具：\\" 转义');
  check(fMap.get('丙\\反斜杠') === 'Gamma\\slash', '夹具：\\\\ 转义');
  check(fMap.get('换行\n键') === 'Line\nBreak', '夹具：\\n 转义（键与值）');
  check(fMap.get('制表\t键') === 'Tab\tValue', '夹具：\\t 转义');
  check(fMap.get('Unicode 中') === 'Unicode 中', '夹具：\\uXXXX 转义');
  check(fMap.get('逐字"引号') === 'Verbatim "Quote"', '夹具：逐字字符串 @"..." 与 "" 转义');
  check(fMap.get('冲突') === 'Content Value', '夹具：同 zh 冲突 → Content.cs 优先');
  check(fMap.get('Emoji 😀') === 'Smile 😀', '夹具：UTF-16 代理对转义');
  check(fs.existsSync(manifestPath) && readJson(manifestPath).keys.length === 10, '夹具：同步输出内置键清单 10 条');

  // 手工编辑 + 自定义词条 → --missing-only 不覆盖
  let edited = readJson(outPath);
  edited.entries.push({ zh: '手工词条', en: 'Manual' });
  edited.entries.find(function (e) { return e.zh === '甲'; }).en = 'Manual Alpha';
  fs.writeFileSync(outPath, JSON.stringify(edited, null, 2) + '\n', 'utf8');
  const r2 = await runPython([extractor, '--root', fixtureRoot, '--missing-only', '--report', reportPath]);
  const rep2 = readJson(reportPath);
  const f2 = readJson(outPath);
  const f2Map = new Map(f2.entries.map(function (e) { return [e.zh, e.en]; }));
  check(r2.code === 0 && f2Map.get('甲') === 'Manual Alpha' && f2Map.get('手工词条') === 'Manual', '--missing-only 保留手工编辑与自定义词条', r2.stderr.slice(0, 200));
  check(rep2.added.length === 0 && rep2.keptExistingDiff.length === 1 && rep2.outputCount === 11, '--missing-only 报告：新增 0、保留差异 1、共 11 条', JSON.stringify({ added: rep2.added, diff: rep2.keptExistingDiff, out: rep2.outputCount }));

  // 删掉一条代码词条 → --missing-only 补回
  edited = readJson(outPath);
  edited.entries = edited.entries.filter(function (e) { return e.zh !== '物品一'; });
  fs.writeFileSync(outPath, JSON.stringify(edited, null, 2) + '\n', 'utf8');
  const r3 = await runPython([extractor, '--root', fixtureRoot, '--missing-only', '--report', reportPath]);
  const rep3 = readJson(reportPath);
  const f3Map = new Map(readJson(outPath).entries.map(function (e) { return [e.zh, e.en]; }));
  check(r3.code === 0 && rep3.added.indexOf('物品一') >= 0 && f3Map.get('物品一') === 'Item One', '--missing-only 补回缺失的代码词条「物品一」');
  check(f3Map.get('甲') === 'Manual Alpha' && f3Map.get('手工词条') === 'Manual', '--missing-only 补回时不覆盖原有手工编辑');

  // --resync：用代码英文重写内置词条，保留自定义
  const r4 = await runPython([extractor, '--root', fixtureRoot, '--resync', '--report', reportPath]);
  const rep4 = readJson(reportPath);
  const f4 = readJson(outPath);
  const f4Map = new Map(f4.entries.map(function (e) { return [e.zh, e.en]; }));
  check(r4.code === 0 && f4Map.get('甲') === 'Alpha' && f4Map.get('冲突') === 'Content Value', '--resync 用代码英文重写内置词条（含 Content 优先）');
  check(f4Map.get('手工词条') === 'Manual' && f4.entries.length === 11, '--resync 保留自定义词条（共 11 条）');
  check(rep4.updated.length === 1 && rep4.updated[0].zh === '甲' && rep4.keptCustom.length === 1, '--resync 报告：更新 1 条、保留自定义 1 条');

  // --check
  const r5 = await runPython([extractor, '--root', fixtureRoot, '--check']);
  check(r5.code === 0 && r5.stdout.includes('通过'), '--check 在一致时通过');
  const badLoc = readJson(outPath);
  badLoc.entries.find(function (e) { return e.zh === '甲'; }).en = 'Wrong';
  fs.writeFileSync(outPath, JSON.stringify(badLoc, null, 2) + '\n', 'utf8');
  const r6 = await runPython([extractor, '--root', fixtureRoot, '--check', '--report', reportPath]);
  const rep6 = readJson(reportPath);
  check(r6.code === 1 && rep6.ok === false && rep6.mismatch.length === 1 && rep6.mismatch[0].zh === '甲', '--check 在英文不一致时失败并报告差异');
  const r7 = await runPython([extractor, '--root', fixtureRoot, '--resync']);
  check(r7.code === 0, '夹具：--resync 恢复一致');
  const r8 = await runPython([extractor, '--root', fixtureRoot, '--check']);
  check(r8.code === 0, '夹具：恢复后 --check 再次通过');

  // --check 缺失文件
  const missingRoot = path.join(tmpBase, 'fixture-missing');
  fs.mkdirSync(path.join(missingRoot, 'Assets/Scripts/UI'), { recursive: true });
  fs.copyFileSync(path.join(fixtureRoot, 'Assets/Scripts/UI/GameLocalization.cs'), path.join(missingRoot, 'Assets/Scripts/UI/GameLocalization.cs'));
  fs.copyFileSync(path.join(fixtureRoot, 'Assets/Scripts/UI/GameLocalization.Content.cs'), path.join(missingRoot, 'Assets/Scripts/UI/GameLocalization.Content.cs'));
  const r9 = await runPython([extractor, '--root', missingRoot, '--check']);
  check(r9.code === 1, '--check 在 localization.json 缺失时返回非 0');

  // 语法错误源码 → 明确失败而非静默
  const brokenRoot = path.join(tmpBase, 'fixture-broken');
  fs.mkdirSync(path.join(brokenRoot, 'Assets/Scripts/UI'), { recursive: true });
  fs.writeFileSync(path.join(brokenRoot, 'Assets/Scripts/UI/GameLocalization.cs'), 'Exact = new Dictionary<string, string>() { { "甲", "未闭合 } };', 'utf8');
  fs.writeFileSync(path.join(brokenRoot, 'Assets/Scripts/UI/GameLocalization.Content.cs'), '// empty\n', 'utf8');
  const r10 = await runPython([extractor, '--root', brokenRoot]);
  check(r10.code === 1 && (r10.stderr + r10.stdout).length > 0, '提取器遇到损坏源码时明确失败（非 0 退出）');
}

// ======================= 4. HTTP 服务验证 =======================

async function httpTests(tmpBase, ctx) {
  section('4. 本地服务器（--root 临时副本）：GET / POST / 原子性 / 四类修改落盘');
  const builtinKeys = ctx.builtinKeys;
  const N = ctx.realLoc.entries.length;
  const projectRoot = makeTempProject(tmpBase, 'api-project');
  const p = projectPaths(projectRoot);
  let server = null;
  try {
    server = await startServer(projectRoot);
    check(server.port > 0 && server.url.indexOf('127.0.0.1') >= 0, 'serve.py 启动并仅监听 127.0.0.1（端口 ' + server.port + '）');
    check(server.getOut().includes('配表工坊'), 'serve.py 启动日志含工坊标题');
    check(p.catalog.indexOf(projectRoot) === 0 && p.localization.indexOf(projectRoot) === 0, '临时副本路径位于系统临时目录');

    // ---- GET /api/data ----
    let g = await getData(server.url);
    let data = g.body;
    check(g.status === 200 && data && data.ok === true, 'GET /api/data 返回 200 与 ok:true', 'status=' + g.status);
    check(data.catalog.items.length === 48 && data.config.upgrades.length === 6 && data.config.consumables.length === 2 && data.localization.entries.length === N, 'GET 数据条目数：48 / 6 / 2 / ' + N);
    check(data.catalog.items[0].id === 'i301' && data.catalog.items[0].name === '复古游戏卡带' && data.catalog.items[0].nameEn === 'Retro Game Cartridge', 'GET 已为物品补齐 English 列（i301）');
    check(data.catalog.items[0].categoryEn === 'Retro Toys' && data.catalog.items[0].descEn === 'A mint-condition gold cartridge from the 8-bit era, still rumored to hold the last unopened copy from a midnight arcade.', 'GET 物品类别/描述英文正确（i301）');
    check(data.config.upgrades[0].nameEn === 'Giant Titanium Claw' && data.config.upgrades[0].descEn.length > 20, 'GET 强化英文正确（clawSize）');
    check(data.config.consumables[0].nameEn === 'Fever Ticket (15 pulls)' && data.config.consumables[0].descEn.includes('\n'), 'GET 道具英文含换行正确（fever_charm）');
    check(Array.isArray(data.meta.builtinKeys) && data.meta.builtinKeys.length === builtinKeys.length, 'GET meta.builtinKeys 条数正确（' + builtinKeys.length + '）');
    check(data.meta.requiredBuiltinKeys.length === N, 'GET meta.requiredBuiltinKeys 初始包含全部内置键（' + N + '）');
    // Windows 临时目录可能是 8.3 短路径（XUCHAI~1），Python resolve() 会展开为长路径；用 realpath 归一化再比。
    const pathKey = function (x) {
      const s = String(x);
      try { return fs.realpathSync.native ? fs.realpathSync.native(s).toLowerCase() : fs.realpathSync(s).toLowerCase(); }
      catch (e) { return path.resolve(s).toLowerCase(); }
    };
    check(pathKey(data.meta.paths.catalog) === pathKey(p.catalog) && pathKey(data.meta.paths.config) === pathKey(p.config) && pathKey(data.meta.paths.localization) === pathKey(p.localization),
      'GET meta.paths 指向临时副本', JSON.stringify(data.meta.paths));
    check((g.headers.get('cache-control') || '').includes('no-store'), 'API 响应带 Cache-Control: no-store');
    check(g.headers.get('content-type').includes('application/json'), 'API 响应为 application/json; charset=utf-8');
    g = await getData(server.url);
    check(JSON.stringify(g.body.catalog) === JSON.stringify(data.catalog) && JSON.stringify(g.body.localization) === JSON.stringify(data.localization), 'GET 幂等（两次内容一致）');

    // ---- 静态页面 ----
    const pageRes = await fetch(server.url);
    const pageHtml = await pageRes.text();
    check(pageRes.status === 200 && pageHtml.includes('配表工坊') && pageHtml.includes('config-core.js') && pageHtml.includes('editor.js'), 'GET / 返回配表工坊页面');
    const jsRes = await fetch(server.url + 'editor.js');
    check(jsRes.status === 200 && (await jsRes.text()).includes('ConfigCore'), 'GET /editor.js 静态资源可访问');
    const health = await httpJson(server.url + 'api/health');
    check(health.status === 200 && health.body.ok === true && health.body.builtinCount === builtinKeys.length, 'GET /api/health 正常');
    const nope = await httpJson(server.url + 'api/not-exist');
    check(nope.status === 404 && nope.body && nope.body.ok === false, '未知 /api/* 返回 404 JSON');

    // ---- 正常保存：GET 数据原样 POST（幂等） ----
    let before = projectHashes(projectRoot);
    let payload = { catalog: { items: data.catalog.items }, config: data.config, localization: data.localization };
    let r = await postPayload(server.url, payload);
    let after = projectHashes(projectRoot);
    check(r.status === 200 && r.body && r.body.ok === true, '首次 POST /api/save（GET 数据回存）返回 200', 'status=' + r.status + ' body=' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(sameHashes(before, after), '无修改回存：三份文件字节不变（幂等）');
    check(JSON.stringify(after) === JSON.stringify({ catalog: ctx.realHashes.catalog, config: ctx.realHashes.config, localization: ctx.realHashes.localization }), '临时副本保存后的三文件与真实源文件逐字节一致');
    let sum = r.body.summary || {};
    check(sum.items === 48 && sum.upgrades === 6 && sum.consumables === 2 && sum.localizationEntries === N, '保存摘要：条目数 48 / 6 / 2 / ' + N);
    check(sum.bytes && sum.bytes.catalog > 0 && sum.bytes.config > 0 && sum.bytes.localization > 0 && sum.totalBytes === sum.bytes.catalog + sum.bytes.config + sum.bytes.localization, '保存摘要：三文件字节数与 totalBytes');
    check(typeof sum.savedAt === 'string' && !isNaN(new Date(sum.savedAt).getTime()), '保存摘要：savedAt 为合法时间（' + sum.savedAt + '）');
    check(typeof sum.elapsedMs === 'number' && sum.elapsedMs >= 0, '保存摘要：elapsedMs 计时');
    check(r.body.catalog.items[0].nameEn === 'Retro Game Cartridge' && r.body.localization.entries.length === N, '保存响应回读数据完整（含 English 列）');
    check(Array.isArray(sum.renamedOldKeys) && sum.renamedOldKeys.length === 0, '首次保存无旧键被替换');

    // ============ A. 修改物品（中文名改名 + 英文改名 + 数值/颜色） ============
    let st = stateFromProject(projectRoot, builtinKeys);
    const oldItemName = st.items[0].name;
    Core.setTableEn(st, 'items', 0, 'nameEn', 'Retro Game Cartridge Deluxe');
    Core.setTableCellZh(st, 'items', 0, 'name', '复古游戏卡带·改');
    st.items[0].basePrice = 4661;
    st.items[0].sub = '#3f6f68';
    check(Core.validateWorkspace(st).ok, 'A. 修改物品后前端校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, Core.buildPayload(st));
    check(r.status === 200 && r.body && r.body.ok === true, 'A. 修改物品 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    after = projectHashes(projectRoot);
    let catDisk = readJson(p.catalog);
    let locDisk = readJson(p.localization);
    let locDiskMap = new Map(locDisk.entries.map(function (e) { return [e.zh, e.en]; }));
    let cfgDiskRaw = fs.readFileSync(p.config, 'utf8');
    check(after.config === before.config, 'A. 改物品不改动 game-config.json（字节不变）');
    check(catDisk.items[0].name === '复古游戏卡带·改' && catDisk.items[0].basePrice === 4661 && catDisk.items[0].sub === '#3F6F68', 'A. catalog.json 落盘：中文名/价格/大写颜色正确');
    check(Object.keys(catDisk.items[0]).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', 'A. catalog.json 未混入 nameEn 等额外字段');
    check(!locDiskMap.has(oldItemName) && locDiskMap.get('复古游戏卡带·改') === 'Retro Game Cartridge Deluxe', 'A. localization.json：旧中文键移除、新键英文正确');
    check(locDisk.entries.length === N, 'A. 改名后本地化条数不变（' + N + '）');
    check(r.body.summary.renamedOldKeys.indexOf(oldItemName) >= 0, 'A. 摘要 renamedOldKeys 含被替换的旧键');
    let shot = await getData(server.url);
    check(shot.body.catalog.items[0].name === '复古游戏卡带·改' && shot.body.catalog.items[0].nameEn === 'Retro Game Cartridge Deluxe', 'A. 重新 GET 可见新物品名与英文');
    check(!shot.body.meta.requiredBuiltinKeys.includes(oldItemName), 'A. 重新 GET：旧内置键不再要求保留');

    // ============ B. 修改强化（数值 + 中英文名） ============
    st = stateFromProject(projectRoot, builtinKeys);
    const oldUpName = st.upgrades[0].name;
    st.upgrades[0].step = 0.06;
    st.upgrades[0].baseCost = 4100;
    st.upgrades[0].maxLevel = 13;
    st.upgrades[0].costScale = 1.85;
    Core.setTableCellZh(st, 'upgrades', 0, 'name', '巨型钛金爪·改');
    Core.setTableEn(st, 'upgrades', 0, 'nameEn', 'Giant Titanium Claw Mk II');
    check(Core.validateWorkspace(st).ok, 'B. 修改强化后前端校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, Core.buildPayload(st));
    check(r.status === 200 && r.body && r.body.ok === true, 'B. 修改强化 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    after = projectHashes(projectRoot);
    let cfgDisk = readJson(p.config);
    locDisk = readJson(p.localization);
    locDiskMap = new Map(locDisk.entries.map(function (e) { return [e.zh, e.en]; }));
    check(after.catalog === before.catalog, 'B. 改强化不改动 catalog.json（字节不变）');
    check(cfgDisk.upgrades[0].step === 0.06 && cfgDisk.upgrades[0].baseCost === 4100 && cfgDisk.upgrades[0].maxLevel === 13 && cfgDisk.upgrades[0].costScale === 1.85, 'B. game-config.json 落盘：step/baseCost/maxLevel/costScale 正确');
    check(cfgDisk.upgrades[0].name === '巨型钛金爪·改' && !locDiskMap.has(oldUpName) && locDiskMap.get('巨型钛金爪·改') === 'Giant Titanium Claw Mk II', 'B. 强化改名联动 localization.json（旧键替换）');
    check(Object.keys(cfgDisk.upgrades[0]).join(',') === 'id,name,tag,desc,maxLevel,baseCost,costScale,step', 'B. game-config.json 强化仅 8 个基础字段，无 *En 字段');
    shot = await getData(server.url);
    check(shot.body.config.upgrades[0].step === 0.06 && shot.body.config.upgrades[0].nameEn === 'Giant Titanium Claw Mk II', 'B. 重新 GET 可见新强化数值与英文');

    // ============ C. 修改道具（数值 + 中英文描述） ============
    st = stateFromProject(projectRoot, builtinKeys);
    const oldDesc = st.consumables[1].desc;
    st.consumables[1].baseCost = 28800;
    Core.setTableCellZh(st, 'consumables', 1, 'desc', '从上往下升级普通娃\n1-24只，不足24只全升！');
    Core.setTableEn(st, 'consumables', 1, 'descEn', 'Upgrade top normal dolls\n1-24; all if under 24!');
    check(Core.validateWorkspace(st).ok, 'C. 修改道具后前端校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, Core.buildPayload(st));
    check(r.status === 200 && r.body && r.body.ok === true, 'C. 修改道具 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    after = projectHashes(projectRoot);
    cfgDisk = readJson(p.config);
    locDisk = readJson(p.localization);
    locDiskMap = new Map(locDisk.entries.map(function (e) { return [e.zh, e.en]; }));
    check(after.catalog === before.catalog, 'C. 改道具不改动 catalog.json（字节不变）');
    check(cfgDisk.consumables[1].baseCost === 28800, 'C. game-config.json 落盘：道具 baseCost 28800');
    check(!locDiskMap.has(oldDesc) && locDiskMap.get('从上往下升级普通娃\n1-24只，不足24只全升！') === 'Upgrade top normal dolls\n1-24; all if under 24!', 'C. 道具中文描述改名：旧键替换、保留换行的英文正确');
    check(Object.keys(cfgDisk.consumables[1]).join(',') === 'id,name,tag,desc,baseCost', 'C. game-config.json 道具仅 5 个基础字段');
    shot = await getData(server.url);
    check(shot.body.config.consumables[1].baseCost === 28800 && shot.body.config.consumables[1].descEn === 'Upgrade top normal dolls\n1-24; all if under 24!', 'C. 重新 GET 可见新道具数值与英文');

    // ============ D. 本地化表：纯 UI 英文、表键英文、新增/删除自定义 ============
    st = stateFromProject(projectRoot, builtinKeys);
    Core.setLocEn(st, Core.findLocIndex(st, '开始游戏'), 'Start Game Now');
    check(Core.validateWorkspace(st).ok, 'D1. 改纯 UI 词条英文后校验通过');
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(projectRoot);
    check(r.status === 200 && sameHashes({ catalog: before.catalog, config: before.config, localization: 'x' }, { catalog: after.catalog, config: after.config, localization: 'x' }), 'D1. 改纯 UI 词条英文：catalog/config 字节不变');
    locDisk = readJson(p.localization);
    check(locDisk.entries.find(function (e) { return e.zh === '开始游戏'; }).en === 'Start Game Now', 'D1. localization.json 落盘「开始游戏 → Start Game Now」');
    shot = await getData(server.url);
    check(shot.body.localization.entries.find(function (e) { return e.zh === '开始游戏'; }).en === 'Start Game Now', 'D1. 重新 GET 可见新英文');

    // 表键英文（物品名）通过本地化表改
    st = stateFromProject(projectRoot, builtinKeys);
    Core.setLocEn(st, Core.findLocIndex(st, '蓝釉招财猫'), 'Blue-Glaze Lucky Cat Deluxe');
    check(Core.validateWorkspace(st).ok, 'D2. 本地化表改物品英文后校验通过');
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(projectRoot);
    check(r.status === 200, 'D2. 本地化表改表键英文保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(after.catalog === before.catalog && after.config === before.config, 'D2. 只改本地化英文：catalog/config 字节不变');
    shot = await getData(server.url);
    check(shot.body.catalog.items[1].nameEn === 'Blue-Glaze Lucky Cat Deluxe', 'D2. 重新 GET：物品 English 列随本地化表更新');

    // 新增自定义词条 → 保存 → GET 可见
    st = stateFromProject(projectRoot, builtinKeys);
    let newIdx = Core.addLocEntry(st);
    Core.setLocZh(st, newIdx, '测试自定义词条');
    Core.setLocEn(st, newIdx, 'Custom Test Entry');
    check(Core.validateWorkspace(st).ok, 'D3. 新增自定义词条后校验通过');
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(projectRoot);
    check(r.status === 200 && sameHashes({ catalog: before.catalog, config: before.config, localization: 'x' }, { catalog: after.catalog, config: after.config, localization: 'x' }), 'D3. 新增自定义词条：catalog/config 字节不变，保存成功');
    shot = await getData(server.url);
    check(shot.body.localization.entries.length === N + 1 && shot.body.localization.entries.some(function (e) { return e.zh === '测试自定义词条' && e.en === 'Custom Test Entry'; }), 'D3. 新增自定义词条已落盘并可 GET 回读（' + (N + 1) + ' 条）');
    const goneBuiltin = [oldItemName, oldUpName, oldDesc];
    check(shot.body.meta.requiredBuiltinKeys.length === N - goneBuiltin.length && goneBuiltin.every(function (k) { return !shot.body.meta.requiredBuiltinKeys.includes(k); }),
      'D3. 内置键保护集合随改名缩减（' + (N - goneBuiltin.length) + ' 条）', '实际 ' + shot.body.meta.requiredBuiltinKeys.length);

    // 删除新增行 → 保存 → GET 不可见
    st = stateFromProject(projectRoot, builtinKeys);
    newIdx = Core.findLocIndex(st, '测试自定义词条');
    check(Core.canDeleteLocEntry(st, newIdx), 'D4. 未被引用的新增行可删除');
    Core.deleteLocEntry(st, newIdx);
    check(Core.validateWorkspace(st).ok, 'D4. 删除新增行后校验通过');
    r = await postPayload(server.url, Core.buildPayload(st));
    shot = await getData(server.url);
    check(r.status === 200 && shot.body.localization.entries.length === N && !shot.body.localization.entries.some(function (e) { return e.zh === '测试自定义词条'; }), 'D4. 删除新增行落盘并可 GET 回读（回到 ' + N + ' 条）');

    // ============ E. 直接 API 改中文键（不改 localization）→ 服务端自动迁移旧键 ============
    shot = await getData(server.url);
    payload = { catalog: { items: shot.body.catalog.items }, config: shot.body.config, localization: shot.body.localization };
    const oldZh = payload.catalog.items[1].name; // 蓝釉招财猫
    const oldEn2 = payload.catalog.items[1].nameEn; // Blue-Glaze Lucky Cat Deluxe
    payload.catalog.items[1].name = '蓝釉招财猫·API改名';
    payload.catalog.items[1].nameEn = oldEn2;
    r = await postPayload(server.url, payload);
    check(r.status === 200 && r.body && r.body.ok === true, 'E. 直接 API 改中文键：服务端自动迁移旧键并保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    locDisk = readJson(p.localization);
    locDiskMap = new Map(locDisk.entries.map(function (e) { return [e.zh, e.en]; }));
    check(!locDiskMap.has(oldZh) && locDiskMap.get('蓝釉招财猫·API改名') === oldEn2, 'E. 旧键被替换为新键（英文保留），无重复键');
    check(r.body.summary.renamedOldKeys.indexOf(oldZh) >= 0, 'E. 摘要 renamedOldKeys 记录自动替换的旧键');
    shot = await getData(server.url);
    check(shot.body.catalog.items[1].name === '蓝釉招财猫·API改名' && shot.body.catalog.items[1].nameEn === oldEn2, 'E. 重新 GET 可见 API 改名结果');

    // ============ F. 原始文件形状（省略 *En 字段）→ 从 localization 回退英文 ============
    before = projectHashes(projectRoot);
    const rawPayload = {
      catalog: readJson(p.catalog),
      config: readJson(p.config),
      localization: readJson(p.localization)
    };
    check(!('nameEn' in rawPayload.catalog.items[0]), 'F. 原始文件形状 payload 不含 *En 字段');
    r = await postPayload(server.url, rawPayload);
    after = projectHashes(projectRoot);
    check(r.status === 200 && r.body && r.body.ok === true, 'F. 省略 *En 字段的 payload 可从 localization 回退英文并通过校验', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(sameHashes(before, after), 'F. 原始形状 payload 回存为规范格式且内容不变（字节一致）');

    // ============ G. GET → POST 幂等 ============
    before = projectHashes(projectRoot);
    shot = await getData(server.url);
    r = await postPayload(server.url, { catalog: { items: shot.body.catalog.items }, config: shot.body.config, localization: shot.body.localization });
    after = projectHashes(projectRoot);
    check(r.status === 200 && sameHashes(before, after), 'G. GET → POST 幂等（字节不变）');

    // ============ H. 错误输入：400 且绝不写盘 ============
    const badState = function () { return stateFromProject(projectRoot, builtinKeys); };
    async function expect400(name, mutate, wantSubstr) {
      const hBefore = projectHashes(projectRoot);
      const baseState = badState();
      const basePayload = Core.buildPayload(baseState);
      mutate(basePayload, baseState);
      const rr = await postPayload(server.url, basePayload);
      const hAfter = projectHashes(projectRoot);
      const errs = (rr.body && Array.isArray(rr.body.errors)) ? rr.body.errors : [];
      const msgs = errs.map(function (e) { return e && e.message ? e.message : String(e); }).join('\n') + '\n' + ((rr.body && rr.body.error) || '');
      const unchanged = sameHashes(hBefore, hAfter);
      check(rr.status === 400 && rr.body && rr.body.ok === false && errs.length > 0 && unchanged && msgs.includes(wantSubstr), name,
        'status=' + rr.status + ' unchanged=' + unchanged + ' msgs=' + JSON.stringify(msgs.slice(0, 260)));
    }

    await expect400('H1. 物品少一条 → 400 不写盘', function (pl) { pl.catalog.items.pop(); }, '物品表必须恰好 48 条');
    await expect400('H2. 物品星级 9 → 400 不写盘', function (pl) { pl.catalog.items[0].rarity = 9; }, '星级必须为 3–6 的整数');
    await expect400('H3. 物品价格带重叠 → 400 不写盘', function (pl) { pl.catalog.items[0].basePrice = 25250; }, '价格带重叠');
    await expect400('H4. 物品 accent 非法 → 400 不写盘', function (pl) { pl.catalog.items[0].accent = 'red'; }, 'accent 必须为 #RRGGBB');
    await expect400('H5. 物品中文名改为空 → 400 不写盘', function (pl) { pl.catalog.items[0].name = ''; }, '中文名不能为空');
    await expect400('H6. 强化 step=0 → 400 不写盘', function (pl) { pl.config.upgrades[0].step = 0; }, 'step 必须大于 0 且不超过 1');
    await expect400('H7. 强化新增 id → 400 不写盘', function (pl) { pl.config.upgrades[0].id = 'other'; }, '不可新增 id');
    await expect400('H8. 强化 id 缺失 → 400 不写盘', function (pl) { pl.config.upgrades[0].id = 'other'; }, '强化表缺少 id：clawSize');
    await expect400('H9. 道具 baseCost=0 → 400 不写盘', function (pl) { pl.config.consumables[0].baseCost = 0; }, 'baseCost 必须为正整数');
    await expect400('H10. 道具少一条 → 400 不写盘', function (pl) { pl.config.consumables.pop(); }, '道具表必须恰好 2 条');
    await expect400('H11. 本地化 en 为空 → 400 不写盘', function (pl) {
      pl.localization.entries.find(function (e) { return e.zh === '设置'; }).en = '   ';
    }, 'English 不能为空');
    await expect400('H12. 本地化新增重复 zh → 400 不写盘', function (pl) {
      pl.localization.entries.push({ zh: '设置', en: 'Duplicate' });
    }, '中文原文重复');
    await expect400('H13. 删除纯 UI 内置词条 → 400 不写盘', function (pl) {
      const i = pl.localization.entries.findIndex(function (e) { return e.zh === '开始游戏'; });
      pl.localization.entries.splice(i, 1);
    }, '内置词条不可删除');
    await expect400('H14. 删除被表引用的内置词条 → 400 不写盘', function (pl) {
      // i303 的海盐汽水盲盒仍是内置词条，且物品表仍引用它 → 直接删本地化条目必须被阻止。
      const zh = pl.catalog.items[2].name;
      const i = pl.localization.entries.findIndex(function (e) { return e.zh === zh; });
      pl.localization.entries.splice(i, 1);
    }, '内置词条不可删除');
    await expect400('H15. 物品表 English 与本地化表冲突 → 400 不写盘', function (pl) {
      pl.catalog.items[0].nameEn = pl.catalog.items[0].nameEn + ' WRONG';
    }, '英文冲突');
    await expect400('H16. 同一 zh 在不同表英文冲突 → 400 不写盘', function (pl) {
      const upName = pl.config.upgrades[0].name;
      const upEn = pl.config.upgrades[0].nameEn;
      pl.catalog.items[2].name = upName;
      pl.catalog.items[2].nameEn = upEn + ' CONFLICT';
    }, '英文冲突');
    await expect400('H17. 物品英文名显式置空 → 400 不写盘', function (pl) { pl.catalog.items[0].nameEn = ''; }, 'English name 不能为空');
    await expect400('H18. 强化中文名不在本地化表且无英文 → 400 不写盘', function (pl) {
      pl.config.upgrades[0].name = '全新中文名';
      pl.config.upgrades[0].nameEn = '';
    }, 'English name 不能为空');

    // 畸形请求 / 错误 Content-Type / 空 body
    before = projectHashes(projectRoot);
    let res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"catalog":' });
    check(res.status === 400, '畸形 JSON 请求返回 400', 'status=' + res.status);
    res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'text/plain' }, body: '{}' });
    check(res.status === 415, '错误 Content-Type 返回 415', 'status=' + res.status);
    res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '' });
    check(res.status === 400, '空 body 返回 400', 'status=' + res.status);
    res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '[]' });
    check(res.status === 400, '非对象 JSON 返回 400', 'status=' + res.status);
    after = projectHashes(projectRoot);
    check(sameHashes(before, after), '畸形/非法请求均未写盘（三文件哈希不变）');

    // 错误后数据仍可正常 GET / 保存
    shot = await getData(server.url);
    check(shot.status === 200 && shot.body.ok === true, '错误请求后 GET 仍正常（文件未被破坏）');
    before = projectHashes(projectRoot);
    r = await postPayload(server.url, { catalog: { items: shot.body.catalog.items }, config: shot.body.config, localization: shot.body.localization });
    after = projectHashes(projectRoot);
    check(r.status === 200 && sameHashes(before, after), '错误请求后正常保存仍可用');

    // 验证当前临时数据：真实源码新增六词条仍在
    locDisk = readJson(p.localization);
    const curKeys = new Set(locDisk.entries.map(function (e) { return e.zh; }));
    check(NEW_ENTRIES.every(function (k) { return curKeys.has(k); }), '经过全部保存后，六条新词条仍保留在临时 localization.json');

    return { projectRoot: projectRoot };
  } finally {
    await stopServer(server);
  }
}

// ======================= 5. 无头浏览器冒烟 =======================

function loadPuppeteer() {
  const candidates = [];
  if (process.env.PUPPETEER_MODULE) candidates.push(process.env.PUPPETEER_MODULE);
  candidates.push('puppeteer');
  try {
    const g = execSync('npm root -g', { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim();
    if (g) {
      candidates.push(path.join(g, 'puppeteer'));
      candidates.push(path.join(g, '@mermaid-js', 'mermaid-cli', 'node_modules', 'puppeteer'));
    }
  } catch (e) { /* ignore */ }
  for (const c of candidates) {
    try { return require(c); } catch (e) { /* next */ }
  }
  return null;
}
function findChrome() {
  const candidates = [
    process.env.CHROME_PATH,
    'C:/Program Files/Google/Chrome/Application/chrome.exe',
    'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
    'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
    '/usr/bin/google-chrome', '/usr/bin/chromium', '/usr/bin/chromium-browser'
  ].filter(Boolean);
  for (const c of candidates) { if (fs.existsSync(c)) return c; }
  return null;
}

async function browserSmoke(tmpBase, ctx) {
  section('5. 无头浏览器冒烟（Chrome/Edge + puppeteer）');
  if (NO_BROWSER) {
    skip('无头浏览器冒烟', '命令行指定 --no-browser');
    return;
  }
  const puppeteer = loadPuppeteer();
  if (!puppeteer) {
    skip('无头浏览器冒烟', '找不到 puppeteer（可设置 PUPPETEER_MODULE；或只跑静态+HTTP 验证）');
    return;
  }
  const chromePath = findChrome();
  if (!chromePath) {
    skip('无头浏览器冒烟', '找不到 Chrome/Edge（可设置 CHROME_PATH）');
    return;
  }

  const N = ctx.realLoc.entries.length;
  const projectRoot = makeTempProject(tmpBase, 'browser-project');
  const p = projectPaths(projectRoot);
  let server = null;
  let browser = null;
  try {
    server = await startServer(projectRoot);
    browser = await puppeteer.launch({
      executablePath: chromePath,
      headless: true,
      args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage', '--window-size=1600,1000']
    });
    const page = await browser.newPage();
    await page.setViewport({ width: 1600, height: 1000 });
    const pageErrors = [];
    page.on('pageerror', function (e) { pageErrors.push('pageerror: ' + String(e && e.message ? e.message : e)); });
    page.on('console', function (msg) { if (msg.type() === 'error') pageErrors.push('console: ' + msg.text()); });
    page.on('requestfailed', function (req) { pageErrors.push('requestfailed: ' + req.url() + ' ' + (req.failure() ? req.failure().errorText : '')); });

    // 小工具
    const evalText = async function (selector) { return page.$eval(selector, function (el) { return el.textContent.trim(); }); };
    const count = async function (selector) { return page.$$eval(selector, function (els) { return els.length; }); };
    const setVal = async function (selector, value, events) {
      await page.$eval(selector, function (el, v, evs) {
        el.focus();
        el.value = v;
        for (const type of evs) el.dispatchEvent(new Event(type, { bubbles: true }));
      }, value, events || ['input']);
      await sleep(120);
    };
    const waitReady = async function () {
      await page.waitForSelector('body[data-ready="true"]', { timeout: 20000 });
      await sleep(150);
    };
    const waitTabRows = async function (tab, rows) {
      await page.click('#tab-' + tab);
      await page.waitForFunction(function (expected) {
        const els = document.querySelectorAll('#table-host tbody tr');
        return els.length === expected;
      }, { timeout: 8000 }, rows);
      await sleep(120);
    };

    const t0 = Date.now();
    await page.goto(server.url, { waitUntil: 'domcontentloaded', timeout: 20000 });
    await waitReady();
    console.log('  （页面加载完成，用时 ' + (Date.now() - t0) + ' ms）');

    // ---- 初始状态 / 物品表 ----
    check((await evalText('#mode-badge')).includes('本地服务器'), '浏览器：模式徽标显示「本地服务器 · 可写回工程」');
    check((await evalText('#load-state')).includes('已加载') && (await evalText('#dirty-state')).includes('与磁盘一致'), '浏览器：加载状态与「与磁盘一致」提示');
    check((await evalText('#validation-count')) === '通过', '浏览器：初始校验通过');
    check((await count('#table-host tbody tr')) === 48, '浏览器：物品表渲染 48 行');
    check((await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); })).join('|').includes('English description'), '浏览器：物品表列含 English name / English category / English description');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="name"]', function (el) { return el.value; })) === '复古游戏卡带', '浏览器：物品表首行中文名来自真实数据');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="nameEn"]', function (el) { return el.value; })) === 'Retro Game Cartridge', '浏览器：物品表首行 English name 来自本地化表');
    check((await evalText('#count-items')) === '48' && (await evalText('#count-upgrades')) === '6' && (await evalText('#count-consumables')) === '2' && (await evalText('#count-localization')) === String(N), '浏览器：四个页签计数 48 / 6 / 2 / ' + N);
    check(!(await page.$eval('#btn-save', function (el) { return el.disabled; })), '浏览器：初始「保存回工程」可用');

    // 编辑物品 English name（input 事件）
    await setVal('[data-table="items"][data-index="0"][data-field="nameEn"]', 'Retro Game Cartridge UI', ['input']);
    check((await evalText('#dirty-state')).includes('有未保存修改'), '浏览器：编辑后出现「有未保存修改」提示');
    check((await page.evaluate(function () {
      const s = window.__configEditor.getState();
      const e = s.loc.find(function (x) { return x.zh === '复古游戏卡带'; });
      return e && e.en;
    })) === 'Retro Game Cartridge UI', '浏览器：物品表改 English 同步写回内存中的本地化条目');

    // ---- 强化表 ----
    await waitTabRows('upgrades', 6);
    check((await page.$eval('[data-table="upgrades"][data-index="0"][data-field="id"]', function (el) { return el.readOnly; })) === true, '浏览器：强化表 id 只读');
    check((await page.$eval('[data-table="upgrades"][data-index="0"][data-field="step"]', function (el) { return el.value; })) === '0.05', '浏览器：强化表 clawSize step = 0.05');
    check((await evalText('[data-effect-index="0"]')).includes('爪径 +0.05/级'), '浏览器：强化表「每级效果」显示爪径 +0.05/级');
    check((await count('#table-host thead th')) >= 11, '浏览器：强化表列含最大等级/初始成本/成本倍率/每级数值/每级效果');
    await setVal('[data-table="upgrades"][data-index="0"][data-field="step"]', '0.06', ['input']);
    check((await evalText('[data-effect-index="0"]')).includes('爪径 +0.06/级'), '浏览器：修改 step 后每级效果实时更新为 +0.06/级');
    check((await evalText('#dirty-state')).includes('有未保存修改'), '浏览器：切表不丢未保存修改');

    // ---- 道具表 ----
    await waitTabRows('consumables', 2);
    check((await page.$eval('[data-table="consumables"][data-index="0"][data-field="id"]', function (el) { return el.readOnly; })) === true, '浏览器：道具表 id 只读');
    check((await page.$eval('[data-table="consumables"][data-index="0"][data-field="baseCost"]', function (el) { return el.value; })) === '8000', '浏览器：道具表 fever_charm baseCost = 8000');
    check((await page.$eval('[data-table="consumables"][data-index="0"][data-field="desc"]', function (el) { return el.value; })).includes('\n'), '浏览器：道具描述保留换行');
    await setVal('[data-table="consumables"][data-index="0"][data-field="baseCost"]', '8800', ['input']);
    check((await page.evaluate(function () { return String(window.__configEditor.getState().consumables[0].baseCost); })) === '8800', '浏览器：修改道具 baseCost 写入状态');

    // ---- 本地化文本表 ----
    await waitTabRows('localization', N);
    check((await page.$eval('#table-host tbody tr:nth-child(1) [data-field="zh"]', function (el) { return el.readOnly; })) === true, '浏览器：本地化表内置词条中文原文只读');
    check((await page.$eval('#table-host tbody tr:nth-child(1) [data-action="delete-loc"]', function (el) { return el.disabled; })) === true, '浏览器：本地化表内置词条删除按钮禁用');
    const startIdx = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.zh === '开始游戏'; }); });
    check(startIdx >= 0, '浏览器：本地化表包含「开始游戏」');
    await page.type('#loc-filter', '开始游戏');
    await sleep(250);
    let filteredRows = await count('#table-host tbody tr');
    check(filteredRows >= 1 && filteredRows < N, '浏览器：本地化表筛选生效（显示 ' + filteredRows + ' / ' + N + ' 行）');
    await setVal('#loc-filter', '', ['input']);
    await sleep(200);
    check((await count('#table-host tbody tr')) === N, '浏览器：清空筛选恢复全部 ' + N + ' 行');

    // 本地化表改内置词条英文
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', 'Start Game Now', ['input']);
    check((await page.evaluate(function (idx) { return window.__configEditor.getState().loc[idx].en; }, startIdx)) === 'Start Game Now', '浏览器：本地化表直接改英文生效');

    // 新增自定义词条
    await page.click('#btn-add-loc');
    await page.waitForSelector('[data-table="localization"][data-index="' + N + '"][data-field="zh"]', { timeout: 5000 });
    await sleep(150);
    check((await count('#table-host tbody tr')) === N + 1, '浏览器：点击「新增词条」追加一行');
    await page.$eval('[data-table="localization"][data-index="' + N + '"][data-field="zh"]', function (el) { el.focus(); el.value = '界面测试词条'; });
    await page.$eval('[data-table="localization"][data-index="' + N + '"][data-field="zh"]', function (el) { el.dispatchEvent(new Event('change', { bubbles: true })); });
    await sleep(250);
    await page.waitForSelector('[data-table="localization"][data-index="' + N + '"][data-field="en"]', { timeout: 5000 });
    await setVal('[data-table="localization"][data-index="' + N + '"][data-field="en"]', 'UI Test Entry', ['input']);
    check((await page.evaluate(function (idx) {
      const e = window.__configEditor.getState().loc[idx];
      return e.zh + '=>' + e.en;
    }, N)) === '界面测试词条=>UI Test Entry', '浏览器：新增自定义词条可填写中文与英文');
    check((await evalText('#validation-count')) === '通过', '浏览器：新增自定义词条后校验仍通过');

    // 新增一行再删除（验证删除新增行）
    await page.click('#btn-add-loc');
    await sleep(250);
    await page.$eval('[data-table="localization"][data-index="' + (N + 1) + '"][data-field="zh"]', function (el) { el.focus(); el.value = '临时删除词条'; });
    await page.$eval('[data-table="localization"][data-index="' + (N + 1) + '"][data-field="zh"]', function (el) { el.dispatchEvent(new Event('change', { bubbles: true })); });
    await sleep(300);
    const delBtnDisabled = await page.$eval('[data-action="delete-loc"][data-index="' + (N + 1) + '"]', function (el) { return el.disabled; });
    check(delBtnDisabled === false, '浏览器：未被表引用的新增行删除按钮可用');
    await page.click('[data-action="delete-loc"][data-index="' + (N + 1) + '"]');
    await page.waitForFunction(function (expected) { return document.querySelectorAll('#table-host tbody tr').length === expected; }, { timeout: 5000 }, N + 1);
    await sleep(200);
    check((await count('#table-host tbody tr')) === N + 1 && !(await page.evaluate(function () { return window.__configEditor.getState().loc.some(function (e) { return e.zh === '临时删除词条'; }); })), '浏览器：删除新增行生效');
    check((await evalText('#validation-count')) === '通过', '浏览器：删除新增行后校验通过');

    // ---- 保存 ----
    const catalogBeforeBrowser = hashFile(p.catalog);
    await page.click('#btn-save');
    await page.waitForFunction(function () {
      const el = document.getElementById('save-summary');
      return el && el.textContent.includes('已保存') && !window.__configEditor.isDirty();
    }, { timeout: 20000 });
    await sleep(250);
    const summaryText = await evalText('#save-summary');
    check(summaryText.includes('已保存') && summaryText.includes('物品 48') && summaryText.includes('强化 6') && summaryText.includes('道具 2') && summaryText.includes('本地化 ' + (N + 1) + ' 条') && summaryText.includes('字节'), '浏览器：保存成功后展示摘要（条目数 + 字节数 + 时间）', summaryText);
    check((await evalText('#dirty-state')).includes('与磁盘一致'), '浏览器：保存后未保存提示清除');
    check(hashFile(p.catalog) === catalogBeforeBrowser, '浏览器：仅改英文/数值，catalog.json 字节不变');
    const bCfg = readJson(p.config);
    const bLoc = readJson(p.localization);
    const bLocMap = new Map(bLoc.entries.map(function (e) { return [e.zh, e.en]; }));
    check(bCfg.upgrades[0].step === 0.06 && bCfg.consumables[0].baseCost === 8800, '浏览器：升级 step 与道具 baseCost 已落盘 game-config.json');
    check(bLocMap.get('开始游戏') === 'Start Game Now', '浏览器：本地化表英文修改已落盘');
    check(bLocMap.get('复古游戏卡带') === 'Retro Game Cartridge UI', '浏览器：物品表 English 修改已落盘 localization.json');
    check(bLocMap.get('界面测试词条') === 'UI Test Entry' && bLoc.entries.length === N + 1, '浏览器：新增自定义词条已落盘（' + (N + 1) + ' 条）');
    check(!bLocMap.has('临时删除词条'), '浏览器：临时删除词条未落盘');

    // ---- 重新载入（点击按钮，无未保存修改） ----
    await page.click('#btn-reload');
    await page.waitForFunction(function (expected) {
      const s = window.__configEditor.getState();
      return s && s.loc.length === expected && !window.__configEditor.isDirty();
    }, { timeout: 15000 }, N + 1);
    await sleep(250);
    check((await count('#table-host tbody tr')) === N + 1, '浏览器：重新载入后本地化表显示 ' + (N + 1) + ' 行');
    await waitTabRows('upgrades', 6);
    check((await page.$eval('[data-table="upgrades"][data-index="0"][data-field="step"]', function (el) { return el.value; })) === '0.06', '浏览器：重新载入后升级 step 持久化 = 0.06');
    await waitTabRows('items', 48);
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="nameEn"]', function (el) { return el.value; })) === 'Retro Game Cartridge UI', '浏览器：重新载入后物品 English 持久化');

    // ---- 校验错误列表与保存禁用、重载确认 ----
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '99999999', ['input']);
    await sleep(250);
    check((await evalText('#validation-count')).includes('项错误'), '浏览器：非法价格出现校验错误计数');
    const errListText = await evalText('#validation-list');
    check(errListText.includes('价格带重叠') && errListText.includes('99999999'), '浏览器：校验错误列表显示价格带重叠详情');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="basePrice"]', function (el) { return el.classList.contains('is-invalid') && el.getAttribute('aria-invalid') === 'true'; })) === true, '浏览器：非法字段标红（is-invalid / aria-invalid）');
    check((await page.$eval('#btn-save', function (el) { return el.disabled; })) === true, '浏览器：校验未通过时保存按钮禁用');
    check((await evalText('#dirty-state')).includes('有未保存修改'), '浏览器：非法编辑仍提示未保存修改');

    let dialogSeen = false;
    page.once('dialog', async function (dialog) { dialogSeen = true; await dialog.accept(); });
    await page.click('#btn-reload');
    await page.waitForFunction(function () {
      const s = window.__configEditor.getState();
      return s && String(s.items[0].basePrice) === '4660' && !window.__configEditor.isDirty();
    }, { timeout: 15000 });
    await sleep(300);
    check(dialogSeen, '浏览器：有未保存修改时重新载入弹出确认框');
    check((await evalText('#validation-count')) === '通过' && (await evalText('#dirty-state')).includes('与磁盘一致'), '浏览器：放弃修改重新载入后恢复校验通过');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="basePrice"]', function (el) { return el.value; })) === '4660', '浏览器：重新载入恢复磁盘值 basePrice=4660');

    // ---- 截图证据 ----
    fs.mkdirSync(EVIDENCE_DIR, { recursive: true });
    const shot1 = path.join(EVIDENCE_DIR, 'browser-items.png');
    await page.screenshot({ path: shot1 });
    browserEvidence.push(path.relative(ROOT, shot1).replace(/\\/g, '/'));
    await waitTabRows('localization', N + 1);
    const shot2 = path.join(EVIDENCE_DIR, 'browser-localization.png');
    await page.screenshot({ path: shot2 });
    browserEvidence.push(path.relative(ROOT, shot2).replace(/\\/g, '/'));
    await waitTabRows('upgrades', 6);
    const shot3 = path.join(EVIDENCE_DIR, 'browser-upgrades.png');
    await page.screenshot({ path: shot3 });
    browserEvidence.push(path.relative(ROOT, shot3).replace(/\\/g, '/'));
    check(true, '浏览器：已保存截图证据（' + browserEvidence.length + ' 张）');

    // ---- 页面运行期错误 ----
    check(pageErrors.length === 0, '浏览器：无 pageerror / console error / 失败请求', pageErrors.slice(0, 5).join(' | '));
  } catch (e) {
    check(false, '浏览器冒烟流程异常', e && e.stack ? e.stack.split('\n').slice(0, 4).join(' | ') : String(e));
    try {
      if (browser) {
        const pages = await browser.pages();
        if (pages && pages[0]) {
          fs.mkdirSync(EVIDENCE_DIR, { recursive: true });
          await pages[0].screenshot({ path: path.join(EVIDENCE_DIR, 'browser-failure.png') });
        }
      }
    } catch (e2) { /* ignore */ }
  } finally {
    try { if (browser) await browser.close(); } catch (e) { /* ignore */ }
    await stopServer(server);
  }
}

// ======================= 主流程 =======================

async function main() {
  console.log('亿万娃娃屋 · 配表工坊验证（' + new Date().toISOString() + '）');
  console.log('工程根目录：' + ROOT);
  console.log('Python：' + PYTHON + '   Node：' + process.version);
  const realBefore = realHashes();
  let tmpBase = null;
  let fatal = null;
  try {
    tmpBase = fs.mkdtempSync(path.join(os.tmpdir(), 'catch-doll-config-editor-verify-'));
    console.log('临时目录：' + tmpBase);
    const ctx = await baselineTests(realBefore);
    ctx.realHashes = realBefore;
    await pureLogicTests(ctx);
    await extractionTests(tmpBase);
    await httpTests(tmpBase, ctx);
    await browserSmoke(tmpBase, ctx);
  } catch (e) {
    fatal = e;
    failed++;
    records.push({ ok: false, name: '主流程未捕获异常', detail: String(e && e.stack ? e.stack : e) });
    console.error('\n主流程异常：' + (e && e.stack ? e.stack : e));
  } finally {
    const realAfter = realHashes();
    section('6. 真实文件未被测试改动 & 清理');
    check(sameHashes(realBefore, realAfter), '真实 catalog.json / game-config.json / localization.json 哈希与验证前一致');
    check(realBefore.manifest === realAfter.manifest, '真实 tools/config-editor/builtin-keys.json 哈希与验证前一致');
    if (tmpBase) {
      if (KEEP_TEMP) {
        notes.push('临时副本保留：' + tmpBase);
        console.log('临时副本保留（--keep-temp）：' + tmpBase);
      } else {
        try { fs.rmSync(tmpBase, { recursive: true, force: true }); console.log('已清理临时副本目录'); } catch (e) { console.log('清理临时目录失败（可忽略）：' + e); }
      }
    }
  }

  console.log('\n===== 汇总 =====');
  console.log('通过 ' + passed + ' · 失败 ' + failed + ' · 跳过 ' + skipped + ' · 总计 ' + records.length);
  notes.forEach(function (n) { console.log('备注：' + n); });
  if (browserEvidence.length) console.log('截图：' + browserEvidence.join(', '));
  const report = {
    generatedAt: new Date().toISOString(),
    root: ROOT,
    node: process.version,
    python: PYTHON,
    args: ARGS,
    passed: passed,
    failed: failed,
    skipped: skipped,
    total: records.length,
    fatal: fatal ? String(fatal && fatal.stack ? fatal.stack : fatal) : null,
    notes: notes,
    browserEvidence: browserEvidence,
    realFileHashes: realBefore,
    checks: records
  };
  try { fs.writeFileSync(REPORT_PATH, JSON.stringify(report, null, 2) + '\n', 'utf8'); console.log('验证报告：' + REPORT_PATH); } catch (e) { console.log('写验证报告失败：' + e); }

  if (failed > 0) {
    console.log('\n未通过的检查：');
    records.filter(function (r) { return r.ok === false; }).forEach(function (r) { console.log('  - ' + r.name + (r.detail ? '：' + r.detail : '')); });
    process.exitCode = 1;
  } else {
    process.exitCode = 0;
  }
}

main();
