#!/usr/bin/env node
// 亿万娃娃屋 · 配表工坊 · 验证脚本（v0.2.6）
// 用法：
//   node tools/config-editor/verify.cjs                # 全部验证（含无头浏览器冒烟，若本机可用）
//   node tools/config-editor/verify.cjs --no-browser   # 跳过无头浏览器
//   node tools/config-editor/verify.cjs --keep-temp    # 保留临时目录便于排查
//
// 覆盖：真实数据基线（稳定 key / rarities / 内置物品 id / 翻译记忆 / 提取器）；纯逻辑校验/编辑/同步/diff/glyph/概率/增删物品；
//       迁移与提取脚本夹具；临时 Git 仓库上的 HTTP 保存与提交（隔离、保留无关暂存、失败不写盘/不提交）；
//       无 Git 降级；无头浏览器（五表含星级表、概率实时刷新、物品增删、glyph 预览、同步按钮/右键菜单、左侧修改栏、未提交高亮、保存、提交、校验/重载、截图）。
// 所有写入仅发生在系统临时目录副本；绝不向真实工程 POST、绝不提交真实仓库（验证前后比较真实文件哈希与真实 HEAD）。
'use strict';

const fs = require('fs');
const path = require('path');
const os = require('os');
const crypto = require('crypto');
const { spawn, execFileSync, execSync, spawnSync } = require('child_process');
const Core = require('./config-core.js');

const HERE = __dirname;
const ROOT = path.resolve(HERE, '..', '..');
const PYTHON = process.env.PYTHON || 'python';
const DATA_RELS = [
  'Assets/Resources/Catalog/catalog.json',
  'Assets/Resources/Config/game-config.json',
  'Assets/Resources/Config/localization.json'
];
const REAL = {
  catalog: path.join(ROOT, DATA_RELS[0]),
  config: path.join(ROOT, DATA_RELS[1]),
  localization: path.join(ROOT, DATA_RELS[2]),
  manifest: path.join(HERE, 'builtin-keys.json'),
  memory: path.join(HERE, 'translation-memory.json'),
  itemManifest: path.join(HERE, 'builtin-item-ids.json'),
  atlas: path.join(ROOT, 'Assets', 'Resources', 'FairgroundIcons', 'Treasures.png')
};
const EVIDENCE_DIR = path.join(HERE, 'evidence');
const REPORT_PATH = path.join(HERE, 'verify-report.json');
const ARGS = process.argv.slice(2);
const NO_BROWSER = ARGS.includes('--no-browser');
const KEEP_TEMP = ARGS.includes('--keep-temp');
const FEVER_KEY = '狂热幸运券 ';
const FEVER_OLD_ZH = '狂热幸运券 (下15抽)';
const FEVER_EN = 'Fever Ticket';
const FEVER_OLD_EN = 'Fever Ticket (15 pulls)';

const EXPECTED_UPGRADES = [
  { id: 'clawSize', name: '巨型钛金爪', tag: 'CLAW', maxLevel: 12, baseCost: 4000, costScale: 1.8, step: 0.05 },
  { id: 'valueMult', name: '顶级拍卖行渠道', tag: 'VALUE', maxLevel: 15, baseCost: 3500, costScale: 1.72, step: 0.26 },
  { id: 'clawGrip', name: '超导液压锁扣', tag: 'GRIP', maxLevel: 12, baseCost: 4500, costScale: 1.8, step: 0.08 },
  { id: 'luck', name: '欧皇透视雷达', tag: 'LUCK', maxLevel: 12, baseCost: 5000, costScale: 1.8, step: 0.65 },
  { id: 'clawSpeed', name: '涡轮龙门电机', tag: 'SPEED', maxLevel: 8, baseCost: 4000, costScale: 1.78, step: 0.09 },
  { id: 'critSell', name: '富豪竞价加价', tag: 'CRIT', maxLevel: 10, baseCost: 6000, costScale: 1.82, step: 0.035 }
];
const EXPECTED_CONSUMABLES = [
  { id: 'fever_charm', name: FEVER_KEY, tag: 'FEVER', desc: '接下来15抽幸运提升\n仅影响藏品', baseCost: 8000 },
  { id: 'gold_bless', name: '神娃点金脉冲', tag: 'GOLD', desc: '从上往下升级普通娃\n1-24只，不足24只全升', baseCost: 28000 }
];
const EXPECTED_RARITIES = [
  { rarity: 3, accent: '#6FA8A0', sub: '#3F6F68', baseWeight: 64, priceWeightExponent: 0.5 },
  { rarity: 4, accent: '#9A82B8', sub: '#5E4A78', baseWeight: 25, priceWeightExponent: 0.5 },
  { rarity: 5, accent: '#D8B25C', sub: '#8A6A2E', baseWeight: 9, priceWeightExponent: 0.5 },
  { rarity: 6, accent: '#C24C58', sub: '#7E2A34', baseWeight: 2, priceWeightExponent: 0.5 }
];
const RARITY_FIELDS = 'rarity,accent,sub,baseWeight,priceWeightExponent';
const GLYPH_LIST = [
  'cassette', 'cat', 'bottle', 'robot', 'orb', 'vinyl', 'camera', 'musicbox',
  'vase', 'gem', 'badge', 'headset', 'watch', 'mecha', 'perfume', 'synth',
  'cube', 'butterfly', 'ring', 'globe', 'mask', 'gem2', 'sneaker', 'scale',
  'bear', 'tourbillon', 'scarab', 'egg', 'console', 'sunmask', 'meteor', 'pegasus',
  'scepter', 'diamond', 'seal', 'car', 'ruby', 'dragon', 'crown', 'phoenix',
  'key', 'orrery', 'god_doll', 'starcore', 'sword', 'blackcard', 'chalice', 'escape_key'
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

function runGitText(cwd, args) {
  const r = spawnSync('git', ['-C', cwd].concat(args), { encoding: 'utf8', windowsHide: true, maxBuffer: 32 * 1024 * 1024 });
  return { code: r.status, stdout: (r.stdout || '').trim(), stderr: (r.stderr || '').trim() };
}
function gitShowBytesFromReal(rel) {
  return execFileSync('git', ['-C', ROOT, 'show', 'HEAD:' + rel], { maxBuffer: 64 * 1024 * 1024 });
}
function realGitHead() {
  try { return runGitText(ROOT, ['rev-parse', 'HEAD']).stdout; } catch (e) { return ''; }
}
function realHashes() {
  return {
    catalog: hashFile(REAL.catalog), config: hashFile(REAL.config),
    localization: hashFile(REAL.localization), manifest: hashFile(REAL.manifest), memory: hashFile(REAL.memory),
    itemManifest: hashFile(REAL.itemManifest)
  };
}
function projectPaths(rootDir) {
  return { catalog: path.join(rootDir, DATA_RELS[0]), config: path.join(rootDir, DATA_RELS[1]), localization: path.join(rootDir, DATA_RELS[2]) };
}
function projectHashes(rootDir) {
  const p = projectPaths(rootDir);
  return { catalog: hashFile(p.catalog), config: hashFile(p.config), localization: hashFile(p.localization) };
}
function sameHashes(a, b) {
  return a && b && ['catalog', 'config', 'localization'].every(function (k) { return a[k] === b[k]; });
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

// 合成“v0.2.4 等价”的旧 zh-key 基线：localization 无 key（zh/en），fever 为旧名 / 旧英文。
// 真实 HEAD 已被主流程提交到 v0.2.5 新 schema；仍用合成旧基线验证旧 schema 兼容、初始 6 项 diff 与提交隔离。
function makeOldSchemaBaseline(cat, cfg, loc) {
  const oldLoc = { entries: loc.entries.map(function (e) {
    if (e.key === FEVER_KEY) return { zh: FEVER_OLD_ZH, en: FEVER_OLD_EN };
    return { zh: e.zh, en: e.en };
  }) };
  const oldCfg = clone(cfg);
  oldCfg.consumables = oldCfg.consumables.map(function (r, i) { return i === 0 ? Object.assign({}, r, { name: FEVER_OLD_ZH }) : r; });
  delete oldCfg.rarities; // 旧 schema（v0.2.4/v0.2.5 HEAD）没有星级表
  return { catalog: clone(cat), config: oldCfg, localization: oldLoc };
}
function makeOldBaselineFiles() {
  const oldBase = makeOldSchemaBaseline(readJson(REAL.catalog), readJson(REAL.config), readJson(REAL.localization));
  return { catalog: JSON.stringify(oldBase.catalog, null, 2) + '\n', config: JSON.stringify(oldBase.config, null, 2) + '\n', localization: JSON.stringify(oldBase.localization, null, 2) + '\n' };
}

// 临时 Git 仓库：HEAD = 合成的旧 schema 三份数据（等价 v0.2.4 HEAD，+ notes.txt）；工作区 = 真实当前数据（新 schema + 用户改动）；
// 额外制造一个已暂存的无关文件 unrelated-staged.txt 与未跟踪文件 untracked.txt，用于验证提交隔离。
function makeTempGitRepo(parentDir, name) {
  const repo = path.join(parentDir, name);
  fs.mkdirSync(repo, { recursive: true });
  const oldFiles = makeOldBaselineFiles();
  for (const rel of DATA_RELS) {
    const dst = path.join(repo, rel);
    fs.mkdirSync(path.dirname(dst), { recursive: true });
    fs.writeFileSync(dst, oldFiles[['catalog', 'config', 'localization'][DATA_RELS.indexOf(rel)]], 'utf8');
  }
  fs.writeFileSync(path.join(repo, 'notes.txt'), 'baseline notes\n', 'utf8');
  runGitText(repo, ['init', '-q']);
  runGitText(repo, ['config', 'user.name', 'Config Editor Verify']);
  runGitText(repo, ['config', 'user.email', 'verify@example.invalid']);
  runGitText(repo, ['config', 'core.autocrlf', 'false']);
  runGitText(repo, ['add', '-A']);
  const c = runGitText(repo, ['commit', '-qm', 'baseline']);
  if (c.code !== 0) throw new Error('临时 Git 仓库初始提交失败：' + c.stderr);
  for (const key of ['catalog', 'config', 'localization']) fs.copyFileSync(REAL[key], path.join(repo, DATA_RELS[['catalog', 'config', 'localization'].indexOf(key)]));
  fs.writeFileSync(path.join(repo, 'unrelated-staged.txt'), 'should stay staged and never be committed\n', 'utf8');
  runGitText(repo, ['add', 'unrelated-staged.txt']);
  fs.writeFileSync(path.join(repo, 'untracked.txt'), 'untracked file, leave me alone\n', 'utf8');
  return repo;
}
function currentDiskState(repoDir, builtinKeys, memory, builtinItemIds) {
  const p = projectPaths(repoDir);
  return Core.hydrateRaw(readJson(p.catalog), readJson(p.config), readJson(p.localization), builtinKeys, null, memory, builtinItemIds);
}

function runPython(cmdArgs, opts) {
  opts = opts || {};
  return new Promise(function (resolve) {
    const child = spawn(PYTHON, cmdArgs, {
      cwd: opts.cwd || ROOT,
      env: Object.assign({}, process.env, { PYTHONIOENCODING: 'utf-8', PYTHONUTF8: '1' }),
      stdio: ['ignore', 'pipe', 'pipe'], windowsHide: true
    });
    let stdout = '';
    let stderr = '';
    child.stdout.on('data', function (d) { stdout += d.toString('utf8'); });
    child.stderr.on('data', function (d) { stderr += d.toString('utf8'); });
    child.on('error', function (e) { resolve({ code: -1, stdout: stdout, stderr: stderr + '\n' + String(e) }); });
    child.on('close', function (code) { resolve({ code: code, stdout: stdout, stderr: stderr }); });
  });
}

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
  try {
    const res = await fetch(baseUrl + 'api/data', { cache: 'no-store' });
    let body = null;
    try { body = await res.json(); } catch (e) { /* ignore */ }
    return { status: res.status, body: body, headers: res.headers };
  } catch (e) { return { status: 0, body: null, error: String(e) }; }
}
async function postPayload(baseUrl, payload) {
  return httpJson(baseUrl + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) });
}
async function postCommit(baseUrl, body) {
  return httpJson(baseUrl + 'api/commit', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
}

function startServer(projectRoot) {
  return new Promise(function (resolve, reject) {
    const script = path.join(HERE, 'serve.py');
    const child = spawn(PYTHON, [script, '--root', projectRoot, '--port', '0'], {
      cwd: HERE,
      env: Object.assign({}, process.env, { PYTHONIOENCODING: 'utf-8', PYTHONUTF8: '1' }),
      stdio: ['ignore', 'pipe', 'pipe'], windowsHide: true
    });
    let stdout = '';
    let stderr = '';
    let settled = false;
    const timer = setTimeout(function () {
      if (!settled) { settled = true; try { child.kill(); } catch (e) { /* ignore */ } reject(new Error('serve.py 启动超时：' + stdout + '\n' + stderr)); }
    }, 15000);
    child.stdout.on('data', function (chunk) {
      stdout += chunk.toString('utf8');
      const m = stdout.match(/http:\/\/127\.0\.0\.1:(\d+)\//);
      if (m && !settled) {
        settled = true; clearTimeout(timer);
        const port = Number(m[1]);
        resolve({ child: child, port: port, url: 'http://127.0.0.1:' + port + '/', getOut: function () { return stdout; }, getErr: function () { return stderr; } });
      }
    });
    child.stderr.on('data', function (chunk) { stderr += chunk.toString('utf8'); });
    child.on('error', function (e) { if (!settled) { settled = true; clearTimeout(timer); reject(e); } });
    child.on('exit', function (code) {
      if (!settled) { settled = true; clearTimeout(timer); reject(new Error('serve.py 提前退出 code=' + code + '：\n' + stdout + '\n' + stderr)); }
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
      if (!done) { try { execSync('taskkill /PID ' + child.pid + '/T /F', { stdio: 'ignore' }); } catch (e) { /* ignore */ } finish(); }
    }, 2500);
    setTimeout(finish, 4500);
  });
}

// ======================= 1. 真实数据基线 =======================

async function baselineTests(realBefore, realHeadBefore) {
  section('1. 真实数据基线：v0.2.5 稳定 key / 用户改动保留 / 翻译记忆 / 来源一致性');
  const catText = fs.readFileSync(REAL.catalog, 'utf8');
  const cfgText = fs.readFileSync(REAL.config, 'utf8');
  const locText = fs.readFileSync(REAL.localization, 'utf8');
  const memText = fs.readFileSync(REAL.memory, 'utf8');
  const cat = JSON.parse(catText);
  const cfg = JSON.parse(cfgText);
  const loc = JSON.parse(locText);
  const man = readJson(REAL.manifest);
  const itemMan = readJson(REAL.itemManifest);
  const mem = JSON.parse(memText);
  const N = loc.entries.length;

  check(cat.items.length === 48 && cfg.upgrades.length === 6 && cfg.consumables.length === 2, '真实数据条目数：物品 48 / 强化 6 / 道具 2');
  check(Array.isArray(loc.entries) && loc.entries.length === 304, 'localization.json 为 304 条（v0.2.5 迁移后基线）', '实际 ' + loc.entries.length);
  check(loc.entries.every(function (e) { return Object.keys(e).join(',') === 'key,zh,en' && typeof e.key === 'string' && typeof e.zh === 'string' && typeof e.en === 'string'; }), 'localization 每条恰好 key/zh/en 三个字符串字段');
  check(loc.entries.every(function (e) { return e.key === e.zh && e.key.trim() !== '' && e.en.trim() !== ''; }), '迁移基线：zh 初值等于 key（含用户改名的「狂热幸运券 」）');
  check(new Set(loc.entries.map(function (e) { return e.key; })).size === 304, '304 个稳定 key 唯一');
  check(new Set(loc.entries.map(function (e) { return e.zh; })).size === 304, '304 个 zh 唯一');
  check(Array.isArray(man.keys) && man.keys.length === 304, 'builtin-keys.json 为 304 个稳定 key 的列表', '实际 ' + (man.keys || []).length);
  check(JSON.stringify(man.keys) === JSON.stringify(loc.entries.map(function (e) { return e.key; })), 'builtin-keys 顺序/内容与迁移后的 key 列表一致');
  check(man.keys.includes(FEVER_KEY) && !man.keys.includes(FEVER_OLD_ZH), 'builtin-keys 含「狂热幸运券 」、不含旧「狂热幸运券 (下15抽)」');

  // 第四轮：星级表（rarities）与内置物品 id 清单
  check(Array.isArray(itemMan.ids) && itemMan.ids.length === 48 && new Set(itemMan.ids).size === 48, 'builtin-item-ids.json 为 48 个唯一内置物品 id 的列表', '实际 ' + (itemMan.ids || []).length);
  check(itemMan.ids.every(function (id) { return cat.items.some(function (it) { return it.id === id; }); }), '48 个内置物品 id 全部存在于真实 catalog');
  check(Object.keys(cfg).join(',') === 'rarities,upgrades,consumables', 'game-config.json 顶层顺序为 rarities, upgrades, consumables', Object.keys(cfg).join(','));
  check(Array.isArray(cfg.rarities) && cfg.rarities.length === 4, '真实 game-config.json 含 4 行 rarities', '实际 ' + (cfg.rarities || []).length);
  EXPECTED_RARITIES.forEach(function (exp, i) {
    const got = (cfg.rarities || [])[i] || {};
    check(got.rarity === exp.rarity && got.accent === exp.accent && got.sub === exp.sub &&
      got.baseWeight === exp.baseWeight && got.priceWeightExponent === exp.priceWeightExponent &&
      Object.keys(got).join(',') === RARITY_FIELDS,
      'rarities[' + i + '] = ' + exp.rarity + '★ ' + exp.accent + ' / ' + exp.sub + ' / baseWeight ' + exp.baseWeight + ' / 指数 ' + exp.priceWeightExponent + '（字段顺序固定）', JSON.stringify(got) + ' keys=' + Object.keys(got).join(','));
  });
  check(cat.items.every(function (it) {
    const rr = (cfg.rarities || []).filter(function (x) { return x.rarity === it.rarity; })[0];
    return rr && it.accent === rr.accent && it.sub === rr.sub;
  }), '真实 catalog 的 accent/sub 与星级表派生值一致（48 件）');

  // 用户当前数据必须保留
  const feverLoc = loc.entries.filter(function (e) { return e.key === FEVER_KEY; })[0];
  check(!!feverLoc && feverLoc.zh === FEVER_KEY && feverLoc.en === FEVER_EN, '用户改动保留：localization key=「狂热幸运券 」 zh=「狂热幸运券 」 en=「Fever Ticket」', JSON.stringify(feverLoc));
  check(cfg.consumables[0].id === 'fever_charm' && cfg.consumables[0].name === FEVER_KEY, '用户改动保留：game-config fever_charm.name = 「狂热幸运券 」', JSON.stringify(cfg.consumables[0].name));
  check(cfg.consumables[0].desc === '接下来15抽幸运提升\n仅影响藏品' && cfg.consumables[0].baseCost === 8000 && cfg.consumables[0].tag === 'FEVER', 'fever_charm 的 desc/tag/baseCost 未受改名影响');
  const catHead = gitShowBytesFromReal(DATA_RELS[0]);
  check(hashFile(REAL.catalog) === sha256(catHead), '真实 catalog.json 未改动（与 Git HEAD 逐字节一致）', 'catalog 应保持原值');

  // 翻译记忆
  check(Array.isArray(mem) && mem.length === 305, 'translation-memory.json 共 305 条（代码旧词条 ∪ 迁移时 localization）', '实际 ' + mem.length + ' 条');
  const memMap = {};
  mem.forEach(function (e) { memMap[e.zh] = e.en; });
  check(memMap[FEVER_OLD_ZH] === FEVER_OLD_EN, '翻译记忆保留旧代码词条「狂热幸运券 (下15抽)」→「Fever Ticket (15 pulls)」');
  check(memMap[FEVER_KEY] === FEVER_EN, '翻译记忆含迁移时 localization 词条「狂热幸运券 」→「Fever Ticket」');
  check(mem.every(function (e) { return Object.keys(e).join(',') === 'zh,en'; }), '翻译记忆每条恰好 zh/en 字段');
  check(new Set(mem.map(function (e) { return e.zh; })).size === mem.length, '翻译记忆 zh 无重复（localization 优先已解决冲突）');
  check(JSON.stringify(mem).indexOf('"zh":"甲"') < 0, '（占位检查）翻译记忆非空且来自真实数据');

  // GameStore.cs 同步（fever name 已被用户修改，不再要求与源码旧名一致）
  const storeSrc = fs.readFileSync(path.join(ROOT, 'Assets', 'Scripts', 'Data', 'GameStore.cs'), 'utf8');
  let upSyncOk = true; const upBad = [];
  EXPECTED_UPGRADES.forEach(function (exp, i) {
    const got = cfg.upgrades[i] || {};
    for (const key of ['id', 'name', 'tag', 'maxLevel', 'baseCost', 'costScale', 'step']) {
      if (got[key] !== exp[key]) { upSyncOk = false; upBad.push(exp.id + '.' + key + '=' + JSON.stringify(got[key])); }
    }
    for (const tk of ['name', 'tag', 'desc']) if (!storeSrc.includes(JSON.stringify(got[tk]))) { upSyncOk = false; upBad.push(exp.id + '.' + tk + ' 未在源码'); }
    if (Object.keys(got).join(',') !== 'id,name,tag,desc,maxLevel,baseCost,costScale,step') { upSyncOk = false; upBad.push(exp.id + ' 字段顺序'); }
  });
  check(upSyncOk, 'game-config 六项强化仍与 GameStore.UpgradeDefs 一致（含 step）', upBad.join('; '));
  let conSyncOk = true; const conBad = [];
  EXPECTED_CONSUMABLES.forEach(function (exp, i) {
    const got = cfg.consumables[i] || {};
    for (const key of ['id', 'name', 'tag', 'desc', 'baseCost']) if (got[key] !== exp[key]) { conSyncOk = false; conBad.push(exp.id + '.' + key + '=' + JSON.stringify(got[key])); }
    if (Object.keys(got).join(',') !== 'id,name,tag,desc,baseCost') { conSyncOk = false; conBad.push(exp.id + ' 字段顺序'); }
    if (exp.id !== 'fever_charm' && !storeSrc.includes(JSON.stringify(got.name))) { conSyncOk = false; conBad.push(exp.id + ' name 未在源码'); }
    for (const tk of ['tag', 'desc']) if (!storeSrc.includes(JSON.stringify(got[tk]))) { conSyncOk = false; conBad.push(exp.id + '.' + tk + ' 未在源码'); }
  });
  check(conSyncOk, 'game-config 两项道具与 GameStore.ConsumableDefs 一致（fever name 保留用户修改）', conBad.join('; '));

  // 表文本全部绑定到 localization key
  const locKeys = new Set(loc.entries.map(function (e) { return e.key; }));
  const locZh = new Set(loc.entries.map(function (e) { return e.zh; }));
  const missingZh = [];
  cat.items.forEach(function (it) { ['name', 'category', 'desc'].forEach(function (f) { if (!locZh.has(it[f])) missingZh.push(it.id + '.' + f); }); });
  cfg.upgrades.concat(cfg.consumables).forEach(function (r) { ['name', 'desc'].forEach(function (f) { if (!locZh.has(r[f])) missingZh.push(r.id + '.' + f); }); });
  check(missingZh.length === 0, '全部表中文 == 某条 localization.zh（可建立绑定）', missingZh.slice(0, 6).join(', '));
  check(man.keys.every(function (k) { return locKeys.has(k); }), '全部内置 key 均存在于 localization');

  // 规范格式
  const stReal = Core.hydrateRaw(cat, cfg, loc, man.keys, null, mem, itemMan.ids);
  const v = Core.validateWorkspace(stReal);
  check(v.ok && v.errors.length === 0, '真实数据 validateWorkspace 通过（48/4/6/2/304）', JSON.stringify(v.errors.slice(0, 3)));

  // v0.2.5 修正：本地化页只显示「未被三表引用」的通用词条；绑定词条隐藏（单一编辑入口）
  const locStatsReal = Core.locStats(stReal);
  const locRefsReal = Core.locRefs(stReal);
  const boundKeysReal = Object.keys(locStatsReal.usage);
  const genericKeysReal = loc.entries.map(function (e) { return e.key; }).filter(function (k) { return !(locStatsReal.usage[k] > 0); });
  const hiddenSampleKeys = ['复古游戏卡带', '巨型钛金爪', FEVER_KEY, '潮流手办', cat.items[0].desc];
  check(locStatsReal.total === 304 && locStatsReal.bound === 159 && locStatsReal.generic === 145 && locStatsReal.visibleIndexes.length === 145,
    '本地化可见性统计：总 304 / 表内已绑定隐藏 159 / 本页可见通用 145（Core.locStats 动态）',
    JSON.stringify({ total: locStatsReal.total, bound: locStatsReal.bound, generic: locStatsReal.generic, visible: locStatsReal.visibleIndexes.length }));
  check(boundKeysReal.length === 159 && genericKeysReal.length === 145 && genericKeysReal.length + boundKeysReal.length === 304,
    '绑定 key 159 个 + 通用 key 145 个 = 304，互斥覆盖');
  check(locStatsReal.visibleIndexes.every(function (i) { return genericKeysReal.indexOf(loc.entries[i].key) >= 0; }) && locStatsReal.visibleIndexes.every(function (i, k) { return k === 0 || i > locStatsReal.visibleIndexes[k - 1]; }),
    'visibleIndexes = state.loc 原始索引（升序、不压缩）；隐藏行只是不渲染');
  check(hiddenSampleKeys.every(function (k) { return locStatsReal.usage[k] > 0; }), '绑定示例 usage>0 → 将隐藏：复古游戏卡带 / 巨型钛金爪 / 狂热幸运券  / 潮流手办 / 物品0 desc key');
  check(locStatsReal.usage['潮流手办'] === 2 && locRefsReal['潮流手办'] && locRefsReal['潮流手办'].length === 2 &&
    locRefsReal['潮流手办'][0].table === 'items' && locRefsReal['潮流手办'][0].index === 2 && locRefsReal['潮流手办'][0].field === 'category' &&
    locRefsReal['潮流手办'][1].table === 'items' && locRefsReal['潮流手办'][1].index === 13 && locRefsReal['潮流手办'][1].field === 'category',
    '共享 key 仅 1 个：潮流手办 → items[2].category / items[13].category（usage=2）');
  check(locStatsReal.usage['复古游戏卡带'] === 1 && locStatsReal.usage['巨型钛金爪'] === 1 && locStatsReal.usage[FEVER_KEY] === 1 && locStatsReal.usage[cat.items[0].desc] === 1,
    '普通绑定 key usage=1（物品名 / 强化名 / fever 名 / 物品描述）');
  check(genericKeysReal.indexOf('开始游戏') >= 0 && genericKeysReal.indexOf('设置') >= 0 && genericKeysReal.indexOf('复古游戏卡带') < 0, '通用文案（开始游戏 / 设置）可见；绑定词（复古游戏卡带）隐藏');
  check(catText === Core.serializeCatalog(stReal), 'catalog.json 与 Core 规范序列化逐字一致（字段顺序/缩进）');
  check(cfgText.replace(/\r\n/g, '\n') === Core.serializeConfig(stReal), 'game-config.json（统一换行后）与 Core 规范序列化逐字一致');
  check(locText === Core.serializeLocalization(stReal), 'localization.json 与 Core 规范序列化逐字一致（key/zh/en 顺序）');
  check(!catText.startsWith('\uFEFF') && !cfgText.startsWith('\uFEFF') && !locText.startsWith('\uFEFF') && locText.endsWith('\n'), 'JSON UTF-8 无 BOM / 末尾换行');

  // 真实 HEAD（43a4a4d）是 v0.2.5 的旧数据 schema（无 rarities、catalog 颜色一致）；工作区已落盘 rarities。
  // 若主流程之后把 rarities 提交，则本节自适应为「与 HEAD 一致 diff=0」。
  const headBaseline = {
    catalog: JSON.parse(gitShowBytesFromReal(DATA_RELS[0]).toString('utf8')),
    config: JSON.parse(gitShowBytesFromReal(DATA_RELS[1]).toString('utf8')),
    localization: JSON.parse(gitShowBytesFromReal(DATA_RELS[2]).toString('utf8'))
  };
  check(Object.prototype.hasOwnProperty.call(headBaseline.localization.entries[0], 'key') && headBaseline.localization.entries.length === 304, '真实 HEAD 的 localization 已为新 key schema（304 条含 key）');
  check(headBaseline.config.consumables[0].name === FEVER_KEY && headBaseline.localization.entries.some(function (e) { return e.key === FEVER_KEY && e.zh === FEVER_KEY && e.en === FEVER_EN; }), '真实 HEAD 已包含用户 fever 改名（狂热幸运券  / Fever Ticket）');
  const dRealHead = Core.computeDiff(stReal, { available: true, baseline: headBaseline });
  if (!Array.isArray(headBaseline.config.rarities)) {
    check(dRealHead.count === 20 && dRealHead.items.every(function (x) { return x.table === 'rarities' && x.kind === 'added'; }),
      '真实 HEAD 为旧 schema（无 rarities）：星级表 4 行按新增列出 20 格（4 行 × 5 字段），其余一致', '实际 ' + dRealHead.count + ' 项：' + dRealHead.items.map(function (x) { return x.table + '.' + x.field; }).join(','));
    check(dRealHead.marks.rarities && dRealHead.marks.rarities[0] && dRealHead.marks.rarities[0].accent && dRealHead.marks.rarities[3].baseWeight, 'diff marks：旧 schema 下 4 行星级表 (含 accent/baseWeight) 标未提交');
  } else {
    check(dRealHead.count === 0, '真实数据与当前 HEAD 一致：当前无未提交配表改动（diff=0）', '实际 ' + dRealHead.count + ' 项');
  }
  // 旧 zh-key schema 兼容：用合成旧基线（等价 v0.2.4 HEAD：localization 无 key、fever 旧名 / 旧英文）验证 diff=6。
  const oldBaseline = makeOldSchemaBaseline(cat, cfg, loc);
  check(!Object.prototype.hasOwnProperty.call(oldBaseline.localization.entries[0], 'key') && oldBaseline.config.consumables[0].name === FEVER_OLD_ZH, '旧 zh-key schema 合成基线：localization 无 key + fever 旧名（v0.2.4 等价）');
  const d0 = Core.computeDiff(stReal, { available: true, baseline: oldBaseline });
  check(d0.count === 26, '相对旧 schema 基线（无 rarities）：6（fever 改名 / 本地化 4 格）+ 20（星级表 4 行 × 5 字段新增）= 26', '实际 ' + d0.count + '：' + d0.items.map(function (x) { return x.table + '.' + x.field; }).join(','));
  check(d0.items.filter(function (x) { return x.table === 'rarities'; }).length === 20 && d0.items.filter(function (x) { return x.table === 'rarities'; }).every(function (x) { return x.kind === 'added' && x.oldValue === null; }), '基线无 rarities 兼容：星级表按新增列出（不报错，default 4 行照常加载）');
  check(d0.items.every(function (x) { return x.table !== 'items' || (x.field !== 'accent' && x.field !== 'sub'); }), '旧基线兼容：物品表 diff 不再包含 accent/sub（已由星级表派生）');
  check(d0.marks.rarities && d0.marks.rarities[0] && d0.marks.rarities[0].rarity && d0.marks.rarities[0].accent && d0.marks.rarities[0].baseWeight && d0.marks.rarities[3].priceWeightExponent, 'diff marks：星级表 4 行逐字段标记未提交（rarity/accent/baseWeight/priceWeightExponent 等）');
  check(d0.items.some(function (x) { return x.table === 'consumables' && x.field === 'name' && x.oldValue === FEVER_OLD_ZH && x.newValue === FEVER_KEY; }), 'diff：道具表 name 旧值「狂热幸运券 (下15抽)」→ 新值「狂热幸运券 」');
  check(d0.items.some(function (x) { return x.table === 'consumables' && x.field === 'nameEn' && x.oldValue === FEVER_OLD_EN && x.newValue === FEVER_EN; }), 'diff：道具表 nameEn 旧值 Fever Ticket (15 pulls) → Fever Ticket');
  check(d0.addedRowKeys.indexOf(FEVER_KEY) >= 0 && d0.deletedKeys.indexOf(FEVER_OLD_ZH) >= 0, 'diff：新增本地化行「狂热幸运券 」、删除基线行「狂热幸运券 (下15抽)」');
  const feverIdx = stReal.loc.findIndex(function (e) { return e.key === FEVER_KEY; });
  check(d0.marks.consumables[0] && d0.marks.consumables[0].name && d0.marks.consumables[0].nameEn, 'diff marks：道具表 fever_charm 的 name/nameEn 标记未提交');
  check(d0.marks.localization[feverIdx] && d0.marks.localization[feverIdx].zh && d0.marks.localization[feverIdx].en, 'diff marks：新增本地化行整行标记（zh/en）');
  check(Core.computeDiff(stReal, { available: false }).available === false && Core.computeDiff(stReal, { available: false }).count === 0, 'diff：无 Git 时可用降级（available=false / count=0）');

  // 提取器 / 服务 --check / 静态
  const exCheck = await runPython([path.join(HERE, 'extract-localization.py'), '--check']);
  check(exCheck.code === 0 && exCheck.stdout.includes('通过'), 'extract-localization.py --check 通过（303 匹配 + 1 翻译记忆旧词条）', (exCheck.stdout + exCheck.stderr).slice(-400));
  check(exCheck.stdout.includes('翻译记忆旧词条 1 条'), 'extract --check 识别翻译记忆覆盖旧代码词条（用户改名不丢）', exCheck.stdout.slice(-260));
  const svcCheck = await runPython([path.join(HERE, 'serve.py'), '--check']);
  check(svcCheck.code === 0 && svcCheck.stdout.includes('校验通过'), 'serve.py --check 通过（新 schema 绑定/校验）', (svcCheck.stdout + svcCheck.stderr).slice(-300));

  const requiredFiles = ['index.html', 'editor.css', 'editor.js', 'config-core.js', 'serve.py', 'extract-localization.py', 'migrate-v2.py', 'builtin-keys.json', 'builtin-item-ids.json', 'translation-memory.json', '打开配表工坊.cmd', 'README.md', 'verify.cjs'];
  const missingFiles = requiredFiles.filter(function (f) { return !fs.existsSync(path.join(HERE, f)); });
  check(missingFiles.length === 0, '工具文件齐全（含 migrate-v2.py / translation-memory.json）', missingFiles.join(', '));
  const html = fs.readFileSync(path.join(HERE, 'index.html'), 'utf8');
  const css = fs.readFileSync(path.join(HERE, 'editor.css'), 'utf8');
  const edjs = fs.readFileSync(path.join(HERE, 'editor.js'), 'utf8');
  const reqIds = ['git-sidebar', 'git-diff-list', 'git-change-count', 'git-branch', 'git-head', 'commit-message', 'btn-commit', 'btn-sidebar-toggle', 'en-context-menu', 'ctx-sync-en', 'unity-note', 'tab-items', 'tab-upgrades', 'tab-consumables', 'tab-rarities', 'tab-localization', 'count-rarities', 'btn-save', 'btn-reload', 'validation-list', 'table-host'];
  check(reqIds.every(function (id) { return html.includes('id="' + id + '"'); }), 'index.html 含左侧栏/提交/右键菜单/Unity 提示等必需控件');
  check(html.includes('写入的是工程 JSON；回到 Unity 请先停止 Play') && html.includes('不会热更新配置'), '页面含 Unity 刷新提示文案（停止 Play / Ctrl+R / 旧 Play 不热更新）');
  check(edjs.includes('按中文同步英文') && edjs.includes('未找到该中文对应的英文，请手动填写'), 'editor.js 含同步按钮与未找到提示文案');
  check(css.includes('.is-uncommitted') && css.includes('.git-sidebar') && css.includes('.glyph-preview') && css.includes('.context-menu'), 'editor.css 含未提交高亮 / 侧栏 / glyph 预览 / 右键菜单样式');
  check(css.includes('.prob-value') && css.includes('.tools-note'), 'editor.css 含基础概率只读数值 / 工具区说明样式');
  check(edjs.includes('buildRaritiesTable') && edjs.includes('handleAddItem') && edjs.includes('handleDeleteItem') && edjs.includes('updateProbabilityCells'), 'editor.js 含星级表 / 新增物品 / 删除自定义物品 / 概率实时刷新');
  check(edjs.includes('＋ 新增物品') && edjs.includes('内置物品不可删除') && edjs.includes('不可新增 / 删除') && edjs.includes('运行时按固定 id'), 'editor.js 含新增物品按钮与内置保护 / 强化道具固定说明');
  check(html.indexOf('id="tab-items"') < html.indexOf('id="tab-rarities"') && html.indexOf('id="tab-rarities"') < html.indexOf('id="tab-localization"'), '页签顺序：物品表 / 强化表 / 道具表 / 星级表 / 本地化文本（星级表在本地化前）');
  check(!/(?:src|href)\s*=\s*["']https?:/i.test(html) && !/url\(\s*["']?https?:/i.test(css), '页面与样式零外部资源（无 CDN）');
  check(!html.includes('catalog-atlas.js') && !edjs.includes('catalog-atlas.js') && !html.includes('data:image/png;base64'), '未复制 catalog-atlas.js / 未内嵌图集 base64（图集由 /api/atlas.png 提供）');
  const cmdText = fs.readFileSync(path.join(HERE, '打开配表工坊.cmd'), 'utf8');
  check(/cd\s+\/d\s+"%~dp0"/i.test(cmdText) && /python\s+serve\.py\s+--port\s+0\s+--open/.test(cmdText), '打开配表工坊.cmd 仍为 cd 脚本目录 + --port 0 --open');
  for (const f of ['editor.js', 'config-core.js', 'verify.cjs']) {
    const syn = spawnSync(process.execPath, ['--check', path.join(HERE, f)], { encoding: 'utf8' });
    check(syn.status === 0, f + ' 通过 node --check 语法检查', (syn.stderr || '').slice(0, 200));
  }
  check(realGitHead() === realHeadBefore, '基线阶段真实仓库 HEAD 未变化');

  return { cat: cat, cfg: cfg, loc: loc, man: man, itemMan: itemMan, mem: mem, N: N, oldBaseline: oldBaseline, locKeys: locKeys, locZh: locZh };
}

// ======================= 2. 纯逻辑 =======================

async function pureLogicTests(ctx) {
  section('2. 纯逻辑：稳定 key 校验 / 星级表与概率 / 物品增删 / 编辑联动 / 翻译记忆 / glyph / diff');
  const N = ctx.N;
  const realCat = ctx.cat, realCfg = ctx.cfg, realLoc = ctx.loc;
  const itemIds = ctx.itemMan.ids;
  function approx(a, b, eps) { return isFinite(a) && isFinite(b) && Math.abs(a - b) <= (eps || 1e-12); }
  function fresh() {
    return Core.hydrateRaw(clone(realCat), clone(realCfg), clone(realLoc), ctx.man.keys, null, ctx.mem, clone(itemIds));
  }
  function keyIdx(st, key) { return Core.findLocIndexByKey(st, key); }
  function zhOfKey(st, key) { return Core.getZhForKey(st, key); }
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

  const base = fresh();
  check(Core.validateWorkspace(base).ok, '基线状态 validateWorkspace 通过（新 key schema）');
  check(base.items[0].nameKey === '复古游戏卡带' && base.items[0].categoryKey === '怀旧潮玩' && base.items[0].descKey === '复古游戏卡带'.replace('复古游戏卡带', '八位机时代的绝版金卡，外壳磨得发亮，仍能读出像素小人的呼吸。据说这是某间午夜游戏厅最后一盘未开封的存货。'), '加载：物品 i301 的 name/category/desc 按 zh 匹配到稳定 key');
  check(base.upgrades[0].nameKey === '巨型钛金爪' && base.consumables[0].nameKey === FEVER_KEY && Core.getZhForKey(base, base.consumables[0].nameKey) === FEVER_KEY, '加载：强化/道具按 zh 绑定 key（fever = 狂热幸运券 ）');
  check(base.loc.length === 304 && base.meta.builtinKeys.length === 304, '状态条目数正确（304 / 内置 key 304）');
  // 本地化页可见性（单一入口）：Core.locStats / locRefs
  const lsBase = Core.locStats(base);
  check(lsBase.total === 304 && lsBase.bound === 159 && lsBase.generic === 145 && lsBase.visibleIndexes.length === 145, 'locStats：总 304 / 绑定隐藏 159 / 通用可见 145');
  check(lsBase.visibleIndexes.indexOf(keyIdx(base, '开始游戏')) >= 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, '复古游戏卡带')) < 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, '巨型钛金爪')) < 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, FEVER_KEY)) < 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, '潮流手办')) < 0,
    '可见索引：通用词在可见列表；绑定词（物品名/强化名/fever/共享类别）不在可见列表');
  const refsBase = Core.locRefs(base);
  check(refsBase['潮流手办'].length === 2 && refsBase['潮流手办'][0].table === 'items' && refsBase['潮流手办'][0].index === 2 && refsBase['潮流手办'][0].field === 'category' && refsBase['潮流手办'][1].index === 13, 'locRefs：共享 key 潮流手办 的 owning 位置（items[2].category / items[13].category）');
  const stAddStat = fresh();
  const addStatIdx = Core.addLocEntry(stAddStat);
  stAddStat.loc[addStatIdx].zh = '新增通用'; stAddStat.loc[addStatIdx].en = 'New Generic';
  const lsAdd = Core.locStats(stAddStat);
  check(lsAdd.total === 305 && lsAdd.bound === 159 && lsAdd.generic === 146 && lsAdd.visibleIndexes.indexOf(addStatIdx) >= 0, '新增自定义行：total 305 / bound 159 / generic 146，新行可见（原始索引 304）');
  const stBindStat = fresh();
  const bindIdx = Core.addLocEntry(stBindStat);
  stBindStat.loc[bindIdx].zh = '潮流手办·改'; stBindStat.loc[bindIdx].en = 'Designer Toys Custom';
  // 把 items[2].category（原共享 key 潮流手办）改绑到自定义 key：潮流手办 仍被 items[13] 引用 → 绑定条目 +1
  stBindStat.items[2].categoryKey = stBindStat.loc[bindIdx].key;
  const lsBind = Core.locStats(stBindStat);
  check(lsBind.total === 305 && lsBind.bound === 160 && lsBind.generic === 145 && lsBind.visibleIndexes.indexOf(bindIdx) < 0 && lsBind.usage['潮流手办'] === 1 && lsBind.usage[stBindStat.loc[bindIdx].key] === 1, '自定义 key 被表引用后：绑定数 159→160、可见通用 145、该行从本地化页隐藏（原 key 仍被另一行引用）');
  check(!Core.canDeleteLocEntry(stBindStat, bindIdx), '被表引用的自定义 key 不可删除（即使本地化页隐藏）');
  check(base.glyphMap.glyphs.length === 48 && base.glyphMap.columns === 8 && base.glyphMap.rows === 6 && base.glyphMap.atlasUrl === '/api/atlas.png', '状态含 glyphMap（48 glyph / 8×6 / /api/atlas.png）');
  check(base.translationMemory.length === 305, '状态含 translationMemory（305 条）');

  // ---- 星级表加载 / 默认值 / 单源派生 ----
  check(base.rarities.length === 4 && base.rarities.map(function (r) { return r.rarity; }).join(',') === '3,4,5,6', '加载：state.rarities 为 4 行（3,4,5,6★）');
  check(base.rarities.every(function (r, i) { var e = EXPECTED_RARITIES[i]; return r.rarity === e.rarity && r.accent === e.accent && r.sub === e.sub && r.baseWeight === e.baseWeight && r.priceWeightExponent === e.priceWeightExponent; }), '加载：rarities 字段值为真实默认值（accent/sub/baseWeight/priceWeightExponent）');
  check(Array.isArray(base.meta.builtinItemIds) && base.meta.builtinItemIds.length === 48 && base.meta.builtinItemIds.includes('i301') && base.meta.builtinItemIds.includes('i612'), '加载：meta.builtinItemIds = builtin-item-ids.json 的 48 个内置 id');
  check(!Object.prototype.hasOwnProperty.call(base.items[0], 'accent') && !Object.prototype.hasOwnProperty.call(base.items[0], 'sub'), '物品编辑状态不再保存 accent/sub（只由星级表派生）');
  check(Core.itemColors(base, 3).accent === '#6FA8A0' && Core.itemColors(base, 3).sub === '#3F6F68' && Core.itemColors(base, '4').accent === '#9A82B8', 'itemColors：按 rarity 从星级表派生 accent/sub（rarity 字符串也识别）');
  const oldNoRarCfg = clone(realCfg); delete oldNoRarCfg.rarities;
  const stNoRar = Core.hydrateRaw(clone(realCat), oldNoRarCfg, clone(realLoc), ctx.man.keys, null, ctx.mem, clone(itemIds));
  check(stNoRar.rarities.length === 4 && stNoRar.rarities.map(function (r) { return r.accent; }).join(',') === EXPECTED_RARITIES.map(function (r) { return r.accent; }).join(','), '旧 schema（config 无 rarities）兼容加载：使用默认 4 行星级表');
  check(Core.validateWorkspace(stNoRar).ok, '旧 schema 兼容加载后 validateWorkspace 通过');
  const stAccent = fresh();
  stAccent.rarities[0].accent = '#112233'; stAccent.rarities[0].sub = '#445566';
  let plA = Core.buildPayload(stAccent);
  check(plA.catalog.items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#112233' && it.sub === '#445566'; }), '改 3★ accent/sub → payload 中全部 12 件 3★ 物品 accent/sub 同步（12/12）');
  check(plA.catalog.items.filter(function (it) { return it.rarity !== 3; }).every(function (it, i) { var e = EXPECTED_RARITIES[it.rarity - 3]; return it.accent === e.accent && it.sub === e.sub; }), '改 3★ accent/sub → 异星物品 accent/sub 不变');
  check(plA.config.rarities[0].accent === '#112233' && plA.config.rarities[0].sub === '#445566', 'payload config.rarities[0] 带新 accent/sub');
  check(JSON.parse(Core.serializeCatalog(stAccent)).items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#112233'; }), 'serializeCatalog：catalog 落盘内容按星级表派生 accent/sub');
  check(Core.validateWorkspace(stAccent).ok, '改星级表 accent/sub 后校验通过');
  const lowerRarity = fresh();
  lowerRarity.rarities[0].accent = '#aabbcc'; lowerRarity.rarities[0].sub = '#ddeeff';
  const plLower = Core.buildPayload(lowerRarity);
  check(plLower.config.rarities[0].accent === '#AABBCC' && plLower.config.rarities[0].sub === '#DDEEFF' && plLower.catalog.items[0].accent === '#AABBCC', 'payload 规范化：星级表 accent/sub 小写 → 大写，并派生到物品');
  const ignoreItemColor = fresh();
  ignoreItemColor.items[0].accent = 'red'; ignoreItemColor.items[0].sub = '#12345';
  check(Core.validateWorkspace(ignoreItemColor).ok && Core.buildPayload(ignoreItemColor).catalog.items[0].accent === '#6FA8A0' && Core.buildPayload(ignoreItemColor).catalog.items[0].sub === '#3F6F68', '物品表输入 accent/sub 不再校验也不采用（忽略物品值，按星级表派生）');
  const stIgnoreDisk = Core.hydrateRaw(clone(realCat), clone(realCfg), clone(realLoc), ctx.man.keys, null, ctx.mem, clone(itemIds));
  stIgnoreDisk.items[0].rarity = 3;
  check(Core.buildPayload(stIgnoreDisk).catalog.items[0].accent === '#6FA8A0', '加载忽略磁盘物品 accent/sub（真实 catalog 与星级表一致，派生值正确）');

  // ---- 基础概率模型（逐项按公式核对） ----
  const modelBase = Core.probabilityModel(base);
  check(modelBase.totalWeight === 100 && [3, 4, 5, 6].every(function (r) { return approx(modelBase.rarities[r].baseWeight, [64, 25, 9, 2][r - 3]); }), '概率模型：totalWeight=100（64+25+9+2）');
  check([3, 4, 5, 6].every(function (r) { return approx(modelBase.rarities[r].probability, [0.64, 0.25, 0.09, 0.02][r - 3]); }), '基础星级概率 P(r)=baseWeight/ΣbaseWeight = 64% / 25% / 9% / 2%');
  check([3, 4, 5, 6].map(function (r) { return Core.formatProbability(modelBase.rarities[r].probability); }).join(' ') === '64.000% 25.000% 9.000% 2.000%', '基础星级概率显示为 3 位小数百分比（64.000% 25.000% 9.000% 2.000%）');
  check([3, 4, 5, 6].every(function (r) { return modelBase.rarities[r].count === 12; }), '件数：每星 12 件（合计 48）');
  let formulaBad = [];
  [3, 4, 5, 6].forEach(function (r) {
    const idxs = [];
    base.items.forEach(function (it, i) { if (it.rarity === r) idxs.push(i); });
    const maxP = Math.max.apply(null, idxs.map(function (i) { return base.items[i].basePrice; }));
    const exp = base.rarities[r - 3].priceWeightExponent;
    const ws = idxs.map(function (i) { return Math.pow(maxP / base.items[i].basePrice, exp); });
    const sum = ws.reduce(function (a, b) { return a + b; }, 0);
    const pStar = base.rarities[r - 3].baseWeight / 100;
    idxs.forEach(function (i, k) {
      const cond = ws[k] / sum;
      const prob = pStar * cond;
      if (!approx(modelBase.items[i].weight, ws[k], 1e-12) || !approx(modelBase.items[i].conditional, cond, 1e-12) || !approx(modelBase.items[i].probability, prob, 1e-12)) {
        formulaBad.push(base.items[i].id);
      }
    });
  });
  check(formulaBad.length === 0, '48 件物品逐项核对：w_i=(同星最高 basePrice/basePrice)^指数，P(item|r)=w_i/Σw_j，P(item)=P(r)×P(item|r)', formulaBad.slice(0, 6).join(','));
  check(modelBase.items.every(function (it) { return it.valid && it.probability > 0 && isFinite(it.probability); }) && approx(modelBase.items.reduce(function (a, x) { return a + x.probability; }, 0), 1, 1e-12), '48 件基础概率均 >0 且总和 = 1');
  [3, 4, 5, 6].forEach(function (r) {
    const idxs = []; base.items.forEach(function (it, i) { if (it.rarity === r) idxs.push(i); });
    idxs.sort(function (a, b) { return base.items[a].basePrice - base.items[b].basePrice; });
    const lo = idxs[0], hi = idxs[idxs.length - 1];
    const ratio = modelBase.items[lo].conditional / modelBase.items[hi].conditional;
    const expectRatio = Math.pow(base.items[hi].basePrice / base.items[lo].basePrice, 0.5);
    check(approx(ratio, expectRatio, 1e-9), r + '★ 指数 0.5：最便宜/最贵条件概率比 = sqrt(最高价/最低价)（越贵概率越低但温和）', ratio + ' vs ' + expectRatio);
  });
  check(Core.formatProbability(modelBase.items[0].probability) === '6.502%' && Core.formatProbability(modelBase.items[1].probability) === '6.249%' && Core.formatProbability(modelBase.items[47].probability) === '0.136%', '默认基础概率显示：i301 6.502% / i302 6.249% / i612 0.136%（3 位小数）', [0, 1, 47].map(function (i) { return Core.formatProbability(modelBase.items[i].probability); }).join(' '));
  check(Core.formatProbability(null) === '—' && Core.formatProbability(NaN) === '—', 'formatProbability：缺失/非法概率显示 —');
  // 指数 0 → 同星等概率
  const stExp0 = fresh(); stExp0.rarities.forEach(function (r) { r.priceWeightExponent = 0; });
  const mExp0 = Core.probabilityModel(stExp0);
  check(Core.validateWorkspace(stExp0).ok && [3, 4, 5, 6].every(function (r) {
    const idxs = []; stExp0.items.forEach(function (it, i) { if (it.rarity === r) idxs.push(i); });
    return idxs.every(function (i) { return approx(mExp0.items[i].conditional, 1 / idxs.length) && approx(mExp0.items[i].probability, mExp0.rarities[r].probability / idxs.length); });
  }), '指数 0：同星所有物品条件概率相等（每星 1/12），P(item)=P(r)/12');
  // 指数 1 → 严格 1/价格
  const stExp1 = fresh(); stExp1.rarities.forEach(function (r) { r.priceWeightExponent = 1; });
  const mExp1 = Core.probabilityModel(stExp1);
  let exp1Ok = true;
  [3, 4, 5, 6].forEach(function (r) {
    const idxs = []; stExp1.items.forEach(function (it, i) { if (it.rarity === r) idxs.push(i); });
    const inv = idxs.map(function (i) { return 1 / stExp1.items[i].basePrice; });
    const sum = inv.reduce(function (a, b) { return a + b; }, 0);
    idxs.forEach(function (i, k) { if (!approx(mExp1.items[i].conditional, inv[k] / sum, 1e-12)) exp1Ok = false; });
  });
  check(Core.validateWorkspace(stExp1).ok && exp1Ok, '指数 1：同星条件概率严格 = (1/price)/Σ(1/price)（严格反比）');
  const stExp2 = fresh(); stExp2.rarities[0].priceWeightExponent = 2;
  check(Core.validateWorkspace(stExp2).ok, '指数 2（上边界）合法');
  // 只改一个星的指数 → 该星变、异星不变
  const stExpMix = fresh(); stExpMix.rarities[0].priceWeightExponent = 1;
  const mExpMix = Core.probabilityModel(stExpMix);
  check([3, 4, 5, 6].every(function (r) { return approx(mExpMix.rarities[r].probability, modelBase.rarities[r].probability); }) &&
    stExpMix.items.filter(function (it) { return it.rarity !== 3; }).every(function (it, i) { return approx(mExpMix.items[stExpMix.items.indexOf(it)].conditional, modelBase.items[stExpMix.items.indexOf(it)].conditional); }) &&
    approx(mExpMix.items[0].conditional, Math.pow(10204 / 4660, 1) / stExpMix.items.filter(function (it) { return it.rarity === 3; }).reduce(function (a, it) { return a + Math.pow(10204 / it.basePrice, 1); }, 0)), '改 3★ 指数 → 3★ 条件概率变化，基础星级概率与异星条件概率不变');
  // 改 baseWeight → 基础星级概率与物品总概率变化
  const stWeight = fresh(); stWeight.rarities[0].baseWeight = 32;
  const mWeight = Core.probabilityModel(stWeight);
  check(Core.validateWorkspace(stWeight).ok && approx(mWeight.rarities[3].probability, 32 / 68) && approx(mWeight.rarities[4].probability, 25 / 68) && approx(mWeight.items[0].probability, (32 / 68) * modelBase.items[0].conditional), '改 3★ baseWeight 64→32：P(3)=32/68、P(4)=25/68、物品概率按新 P(r) 重算', Core.formatProbability(mWeight.rarities[3].probability));
  // 改 basePrice → 同星全体条件概率变化，异星不变
  const stPrice = fresh(); stPrice.items[0].basePrice = 5000;
  const mPrice = Core.probabilityModel(stPrice);
  const idxs3 = []; stPrice.items.forEach(function (it, i) { if (it.rarity === 3) idxs3.push(i); });
  const w3 = idxs3.map(function (i) { return Math.pow(10204 / stPrice.items[i].basePrice, 0.5); });
  const sum3 = w3.reduce(function (a, b) { return a + b; }, 0);
  check(Core.validateWorkspace(stPrice).ok && approx(mPrice.items[0].probability, mPrice.rarities[3].probability * w3[0] / sum3) && mPrice.items[0].probability < modelBase.items[0].probability && idxs3.slice(1).every(function (i) { return mPrice.items[i].conditional > modelBase.items[i].conditional; }) && mPrice.items[12].conditional === modelBase.items[12].conditional,
    '改 basePrice 4660→5000：3★ 全体概率按新价格重算（i301 变便宜→概率变低、其它 3★ 变高），4★ 不受影响');
  // 改 rarity → 件数 + 概率变化
  const stMove = fresh(); stMove.items[0].rarity = 4;
  const mMove = Core.probabilityModel(stMove);
  check(mMove.rarities[3].count === 11 && mMove.rarities[4].count === 13 && mMove.rarities[5].count === 12 && approx(mMove.items[0].probability, mMove.rarities[4].probability * Math.pow(51738 / 4660, 0.5) / stMove.items.filter(function (it) { return it.rarity === 4; }).reduce(function (a, it) { return a + Math.pow(51738 / it.basePrice, 0.5); }, 0)), '改物品 rarity 3→4：件数 12/12→11/13，物品概率按 4★ 星概率与 4★ 权重重算');
  // 星级表非法 → 概率显示 —
  const stBadWeight = fresh(); stBadWeight.rarities[0].baseWeight = 0;
  const mBadWeight = Core.probabilityModel(stBadWeight);
  check(mBadWeight.rarities[3].probability === null && mBadWeight.items[0].probability === null && Core.formatProbability(mBadWeight.rarities[3].probability) === '—' && !Core.validateWorkspace(stBadWeight).ok, 'baseWeight=0：基础星级概率 / 物品概率为 null → 显示 —，校验报错');
  const stBadExp = fresh(); stBadExp.rarities[0].priceWeightExponent = 3;
  const mBadExp = Core.probabilityModel(stBadExp);
  check([3, 4, 5, 6].every(function (r) { return mBadExp.rarities[r].probability === null; }) && mBadExp.items.every(function (it) { return it.probability === null; }), '指数非法（3）：基础概率全部不可用（显示 —），不抛异常');

  // ---- 星级表校验 ----
  expectErr('星级表：恰好 4 条', function (st) { st.rarities.pop(); }, '星级表必须恰好 4 条');
  expectErr('星级表：rarity 非 3–6（2）', function (st) { st.rarities[0].rarity = 2; }, 'rarity 必须为 3–6 的整数');
  expectErr('星级表：rarity 非整数（3.5）', function (st) { st.rarities[0].rarity = 3.5; }, 'rarity 必须为 3–6 的整数');
  expectErr('星级表：rarity 重复', function (st) { st.rarities[1].rarity = 3; }, '星级表 rarity 重复：3');
  expectErr('星级表：缺少 rarity 4', function (st) { st.rarities[1].rarity = 5; }, '星级表缺少 rarity：4');
  expectErr('星级表：accent 非 #RRGGBB', function (st) { st.rarities[0].accent = 'red'; }, 'accent 必须为 #RRGGBB 颜色');
  expectErr('星级表：sub 非 #RRGGBB', function (st) { st.rarities[0].sub = '#12345'; }, 'sub 必须为 #RRGGBB 颜色');
  expectErr('星级表：baseWeight 为 0', function (st) { st.rarities[0].baseWeight = 0; }, 'baseWeight 必须为大于 0 的有限数');
  expectErr('星级表：baseWeight 为负', function (st) { st.rarities[0].baseWeight = -1; }, 'baseWeight 必须为大于 0 的有限数');
  expectErr('星级表：baseWeight 非数字', function (st) { st.rarities[0].baseWeight = 'abc'; }, 'baseWeight 必须为大于 0 的有限数');
  expectErr('星级表：priceWeightExponent 小于 0', function (st) { st.rarities[0].priceWeightExponent = -0.01; }, 'priceWeightExponent 必须为 0–2 之间的有限数');
  expectErr('星级表：priceWeightExponent 大于 2', function (st) { st.rarities[0].priceWeightExponent = 2.01; }, 'priceWeightExponent 必须为 0–2 之间的有限数');
  expectErr('星级表：priceWeightExponent 非数字', function (st) { st.rarities[0].priceWeightExponent = 'abc'; }, 'priceWeightExponent 必须为 0–2 之间的有限数');
  expectOk('星级表：指数边界 0 合法', function (st) { st.rarities[0].priceWeightExponent = 0; });
  expectOk('星级表：指数边界 2 合法', function (st) { st.rarities[0].priceWeightExponent = 2; });
  expectOk('星级表：数字字符串 baseWeight "64.0" / 指数 "0.5" 合法', function (st) { st.rarities[0].baseWeight = '64.0'; st.rarities[0].priceWeightExponent = '0.5'; });
  expectOk('星级表：accent/sub 小写合法', function (st) { st.rarities[0].accent = '#6fa8a0'; st.rarities[0].sub = '#3f6f68'; });

  // ---- 物品校验 ----
  expectErr('物品：0 条 → 1–200 条', function (st) { st.items = []; }, '物品表必须为 1–200 条，当前 0 条');
  expectErr('物品：超过 200 条', function (st) { while (st.items.length <= 200) st.items.push(clone(st.items[0])); }, '物品表必须为 1–200 条，当前 201 条');
  expectErr('物品：内置 48 个 id 不可删除（缺 i301）', function (st) { st.items.splice(0, 1); }, '内置物品不可删除：缺少 id=i301');
  expectErr('物品：id 重复', function (st) { st.items[1].id = st.items[0].id; }, 'id 重复');
  expectErr('物品：id 为空', function (st) { st.items[0].id = '   '; }, '缺少 id');
  expectErr('物品：rarity 非 3–6（2）', function (st) { st.items[0].rarity = 2; }, '星级必须为 3–6 的整数');
  expectErr('物品：rarity 非整数（3.5）', function (st) { st.items[0].rarity = 3.5; }, '星级必须为 3–6 的整数');
  expectErr('物品：basePrice 为 0', function (st) { st.items[0].basePrice = 0; }, 'basePrice 必须为正整数');
  expectErr('物品：basePrice 非整数', function (st) { st.items[0].basePrice = 1.5; }, 'basePrice 必须为正整数');
  expectErr('物品：basePrice 非数字', function (st) { st.items[0].basePrice = 'abc'; }, 'basePrice 必须为正整数');
  expectErr('物品：glyph 为空', function (st) { st.items[0].glyph = ''; }, 'glyph 不能为空');
  expectErr('物品：中文名为空（改绑定 key 的 zh）', function (st) { Core.setTableZh(st, 'items', 0, 'name', '   '); }, '中文名不能为空');
  expectErr('物品：类别中文为空', function (st) { Core.setTableZh(st, 'items', 0, 'category', ''); }, '类别中文不能为空');
  expectErr('物品：中文描述为空', function (st) { Core.setTableZh(st, 'items', 0, 'desc', ''); }, '中文描述不能为空');
  expectErr('物品：English name 为空', function (st) { Core.setTableEn(st, 'items', 0, 'nameEn', '   '); }, 'English name 不能为空');
  expectErr('物品：English category 为空', function (st) { Core.setTableEn(st, 'items', 0, 'categoryEn', ''); }, 'English category 不能为空');
  expectErr('物品：某星级没有物品（3★ 全清空）', function (st) { st.items.forEach(function (it) { if (it.rarity === 3) it.rarity = 4; }); }, '3★ 没有任何物品');
  expectErr('物品：相邻星级价格带重叠', function (st) { st.items[0].basePrice = 25250; }, '价格带重叠：3★ 上限 25250 不低于 4★ 下限 25250');
  expectErr('物品：未绑定本地化词条（key 不存在）', function (st) { st.items[0].nameKey = '不存在的key'; }, '未绑定本地化词条');
  expectErr('物品：改 zh 与其它条目冲突 → 中文文本重复', function (st) { Core.setTableZh(st, 'items', 0, 'name', '蓝釉招财猫'); }, '中文文本重复');
  expectOk('物品：数字字符串（rarity "3" / basePrice "4660"）合法', function (st) { st.items[0].rarity = '3'; st.items[0].basePrice = '4660'; });
  expectOk('物品：accent/sub 乱填不再报错（由星级表派生，payload 忽略物品值）', function (st) { st.items[0].accent = 'red'; st.items[0].sub = '#12345'; });

  // ---- 新增 / 删除自定义物品（内置 48 id 保护；独占本地化清理） ----
  const stItem = fresh();
  check(!Core.canDeleteItem(stItem, 0) && !Core.canDeleteItem(stItem, 47) && Core.isBuiltinItemId(stItem, 'i301') && Core.isBuiltinItemId(stItem, 'i612'), '内置 48 个物品 id 不可删除（i301 / i612 受保护）');
  check(Core.deleteItem(stItem, 0) === false && stItem.items.length === 48 && stItem.loc.length === 304, 'deleteItem 拒绝内置物品，状态不变');
  const newIdx1 = Core.addItem(stItem);
  const newRow1 = stItem.items[newIdx1] || {};
  check(newIdx1 === 48 && newRow1.id === 'i313' && newRow1.rarity === 3 && newRow1.basePrice === 10205 && newRow1.glyph === 'cassette', '新增物品：追加到第 49 行，id=i313、rarity=3、basePrice=同星最高+1=10205、glyph=cassette', JSON.stringify(newRow1));
  check(newRow1.nameKey === 'custom_1' && newRow1.categoryKey === 'custom_2' && newRow1.descKey === 'custom_3' && stItem.loc.length === 307, '新增物品：自动追加 3 条绑定的自定义本地化词条（custom_1/2/3），localization 304→307');
  const newNameLoc = stItem.loc[Core.findLocIndexByKey(stItem, 'custom_1')] || {};
  const newCatLoc = stItem.loc[Core.findLocIndexByKey(stItem, 'custom_2')] || {};
  const newDescLoc = stItem.loc[Core.findLocIndexByKey(stItem, 'custom_3')] || {};
  check(newNameLoc.zh === '新物品 1' && newNameLoc.en === 'New Item 1' && newCatLoc.zh === '新类别 1' && newCatLoc.en === 'New Category 1' && newDescLoc.zh === '新物品 1 的占位描述。' && newDescLoc.en === 'Placeholder description for New Item 1.', '新增物品：名称/类别/描述的中英文默认值正确', JSON.stringify([newNameLoc, newCatLoc, newDescLoc]));
  check(new Set(stItem.loc.map(function (e) { return e.zh; })).size === stItem.loc.length && new Set(stItem.loc.map(function (e) { return e.key; })).size === stItem.loc.length, '新增物品：localization zh 全局唯一、key 唯一（307 条）');
  check(Core.validateWorkspace(stItem).ok, '新增物品后校验立即通过', JSON.stringify(Core.validateWorkspace(stItem).errors.slice(0, 3)));
  check(Core.locStats(stItem).total === 307 && Core.locStats(stItem).bound === 162 && Core.locStats(stItem).generic === 145, '新增物品后：localization 307 / 表内绑定 162 / 通用仍 145');
  check(Core.canDeleteItem(stItem, 48) === true && Core.canDeleteItem(stItem, 0) === false, '新增物（第 49 行）可删除；内置仍不可删');
  const mAdd = Core.probabilityModel(stItem);
  const add3 = stItem.items.filter(function (it) { return it.rarity === 3; });
  const sumAdd3 = add3.reduce(function (a, it) { return a + Math.pow(10205 / it.basePrice, 0.5); }, 0);
  check(mAdd.rarities[3].count === 13 && mAdd.rarities[4].count === 12 && approx(mAdd.items[48].probability, mAdd.rarities[3].probability * (1 / sumAdd3), 1e-12) && approx(mAdd.items.reduce(function (a, x) { return a + x.probability; }, 0), 1, 1e-12), '新增物品后：3★ 件数 12→13，新物品概率按 (10205/新价格=1)/Σw × 64% 计算，总概率仍 = 1');
  const newIdx2 = Core.addItem(stItem);
  check(newIdx2 === 49 && stItem.items[49].id === 'i314' && stItem.items[49].basePrice === 10206 && stItem.items[49].nameKey === 'custom_4' && stItem.items[49].categoryKey === 'custom_5' && stItem.items[49].descKey === 'custom_6' && stItem.loc.length === 310, '再次新增：id=i314、basePrice=10206、custom_4/5/6、localization 310');
  check(stItem.loc[Core.findLocIndexByKey(stItem, 'custom_4')].zh === '新物品 2' && stItem.loc[Core.findLocIndexByKey(stItem, 'custom_5')].zh === '新类别 2', '再次新增：中文「新物品 2 / 新类别 2」');
  check(Core.validateWorkspace(stItem).ok && Core.probabilityModel(stItem).rarities[3].count === 14, '再次新增后校验通过、3★ 件数 14、概率总和 = 1');
  check(Core.deleteItem(stItem, 49) === true && stItem.items.length === 49 && stItem.loc.length === 307 && !stItem.loc.some(function (e) { return ['custom_4', 'custom_5', 'custom_6'].indexOf(e.key) >= 0; }), '删除第 2 件自定义物品：只清理它独占的 custom_4/5/6 → localization 310→307');
  check(Core.deleteItem(stItem, 48) === true && stItem.items.length === 48 && stItem.loc.length === 304 && !stItem.loc.some(function (e) { return ['custom_1', 'custom_2', 'custom_3'].indexOf(e.key) >= 0; }), '删除第 1 件自定义物品：localization 307→304，恢复 48 件');
  check(Core.validateWorkspace(stItem).ok, '删除两件自定义物品后校验通过（回 48 / 304）');
  // 删除只清理独占 key：共享自定义 key 不删
  const stSharedDel = fresh();
  const sharedDelIdx = Core.addItem(stSharedDel);
  stSharedDel.items[0].categoryKey = stSharedDel.items[sharedDelIdx].categoryKey;
  check(Core.deleteItem(stSharedDel, sharedDelIdx) === true && stSharedDel.items.length === 48 && stSharedDel.loc.length === 305 &&
    stSharedDel.loc.some(function (e) { return e.key === 'custom_2' && e.zh === '新类别 1'; }) && !stSharedDel.loc.some(function (e) { return e.key === 'custom_1' || e.key === 'custom_3'; }),
    '删除自定义物品：被其它物品共享的自定义类别 key 不删，只删独占的 custom_1 / custom_3（loc 307→305）');
  check(Core.validateWorkspace(stSharedDel).ok, '共享自定义 key 的场景删除后校验通过');
  // 删除只清理独占 key：内置 key / 共享内置 key 不删
  const stBuiltinShared = fresh();
  const builtinShareIdx = Core.addItem(stBuiltinShared);
  stBuiltinShared.items[builtinShareIdx].nameKey = '复古游戏卡带';
  check(Core.deleteItem(stBuiltinShared, builtinShareIdx) === true && stBuiltinShared.loc.length === 305 &&
    stBuiltinShared.loc.some(function (e) { return e.key === '复古游戏卡带' && e.zh === '复古游戏卡带'; }) && stBuiltinShared.loc.some(function (e) { return e.key === '潮流手办'; }),
    '删除自定义物品：引用的内置 key（复古游戏卡带）与其它内置 key 不被误删');
  check(Core.validateWorkspace(stBuiltinShared).ok, '内置 key 共享场景删除后校验通过');
  // 200 上限：addItem 返回 -1 不改状态
  const stFull = fresh();
  let pad = 0;
  while (stFull.items.length < 200) {
    pad++;
    const k = 'padKey' + pad, z = '填充词' + pad;
    stFull.loc.push({ key: k, zh: z, en: 'Pad ' + pad });
    stFull.items.push({ id: 'pad' + pad, rarity: 3, basePrice: 1, glyph: 'cassette', nameKey: k, categoryKey: k, descKey: k });
  }
  const fullAddRet = Core.addItem(stFull);
  check(stFull.items.length === 200 && fullAddRet === -1 && stFull.items.length === 200 && stFull.loc.length === 304 + (200 - 48), '物品达到 200 条上限：addItem 返回 -1，不追加物品 / 本地化（1–200 条）', JSON.stringify({ items: stFull.items.length, loc: stFull.loc.length, ret: fullAddRet, pad: pad }));
  // 新增物上的校验错误（重复 id / 价格带 / 空字段）
  function expectNewItemErr(name, mutate, substr) {
    const st = fresh();
    Core.addItem(st);
    mutate(st);
    const r = Core.validateWorkspace(st);
    const hit = r.errors.some(function (e) { return e.message.includes(substr); });
    check(!r.ok && hit, name, hit ? null : ('期望错误含「' + substr + '」；实际：' + JSON.stringify(r.errors.map(function (e) { return e.message; }).slice(0, 5))));
  }
  expectNewItemErr('新增物品：重复 id → id 重复', function (st) { st.items[48].id = 'i301'; }, 'id 重复：i301');
  expectNewItemErr('新增物品：价格越过 4★ 下限 → 价格带重叠', function (st) { st.items[48].basePrice = 30000; }, '价格带重叠');
  expectNewItemErr('新增物品：glyph 为空 → glyph 不能为空', function (st) { st.items[48].glyph = ''; }, 'glyph 不能为空');
  expectNewItemErr('新增物品：id 为空 → 缺少 id', function (st) { st.items[48].id = ' '; }, '缺少 id');
  expectNewItemErr('新增物品：新物品中文名为空 → 中文名不能为空', function (st) { Core.setLocZh(st, Core.findLocIndexByKey(st, 'custom_1'), '   '); }, '中文名不能为空');
  expectNewItemErr('新增物品：新物品 English name 为空 → English name 不能为空', function (st) { Core.setLocEn(st, Core.findLocIndexByKey(st, 'custom_1'), '   '); }, 'English name 不能为空');
  expectNewItemErr('新增物品：新物品中文类别为空 → 类别中文不能为空', function (st) { Core.setLocZh(st, Core.findLocIndexByKey(st, 'custom_2'), ''); }, '类别中文不能为空');
  expectNewItemErr('新增物品：新物品中文描述为空 → 中文描述不能为空', function (st) { Core.setLocZh(st, Core.findLocIndexByKey(st, 'custom_3'), ''); }, '中文描述不能为空');

  // ---- 强化校验 ----
  expectErr('强化：恰好 6 条', function (st) { st.upgrades.pop(); }, '强化表必须恰好 6 条');
  expectErr('强化：不可新增 id', function (st) { st.upgrades[0].id = 'newUpgrade'; }, '不可新增 id「newUpgrade」');
  expectErr('强化：缺少固定 id', function (st) { st.upgrades[0].id = 'newUpgrade'; }, '强化表缺少 id：clawSize');
  expectErr('强化：id 重复', function (st) { st.upgrades[1].id = 'clawSize'; }, '强化表 id 重复');
  expectErr('强化：中文名为空', function (st) { Core.setTableZh(st, 'upgrades', 0, 'name', ''); }, '中文名不能为空');
  expectErr('强化：tag 为空', function (st) { st.upgrades[0].tag = ''; }, 'tag 不能为空');
  expectErr('强化：中文描述为空', function (st) { Core.setTableZh(st, 'upgrades', 0, 'desc', ' '); }, '中文描述不能为空');
  expectErr('强化：English name 为空', function (st) { Core.setTableEn(st, 'upgrades', 0, 'nameEn', ''); }, 'English name 不能为空');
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
  expectOk('强化：边界值 costScale=1 / maxLevel=99 / step=1 合法', function (st) { st.upgrades[0].costScale = 1; st.upgrades[0].maxLevel = 99; st.upgrades[0].step = 1; });
  expectOk('强化：边界值 costScale=3 合法', function (st) { st.upgrades[0].costScale = 3; });
  expectOk('强化：step 可写小数字符串 "0.035"', function (st) { st.upgrades[5].step = '0.035'; });

  // ---- 道具校验 ----
  expectErr('道具：恰好 2 条', function (st) { st.consumables.pop(); }, '道具表必须恰好 2 条');
  expectErr('道具：不可新增 id', function (st) { st.consumables[0].id = 'other'; }, '不可新增 id「other」');
  expectErr('道具：缺少固定 id', function (st) { st.consumables[0].id = 'other'; }, '道具表缺少 id：fever_charm');
  expectErr('道具：id 重复', function (st) { st.consumables[1].id = 'fever_charm'; }, '道具表 id 重复');
  expectErr('道具：baseCost 为 0', function (st) { st.consumables[0].baseCost = 0; }, 'baseCost 必须为正整数');
  expectErr('道具：baseCost 非整数', function (st) { st.consumables[0].baseCost = 1.5; }, 'baseCost 必须为正整数');
  expectErr('道具：中文名为空', function (st) { Core.setTableZh(st, 'consumables', 0, 'name', ''); }, '中文名不能为空');
  expectErr('道具：tag 为空', function (st) { st.consumables[0].tag = ''; }, 'tag 不能为空');
  expectErr('道具：English description 为空', function (st) { Core.setTableEn(st, 'consumables', 0, 'descEn', ''); }, 'English description 不能为空');

  // ---- 本地化校验（key / zh / en / 内置保护） ----
  expectErr('本地化：key 为空', function (st) { st.loc.push({ key: '', zh: '唯一新中文A', en: 'X' }); }, 'key 不能为空');
  expectErr('本地化：key 重复', function (st) { st.loc.push({ key: '开始游戏', zh: '唯一新中文B', en: 'X' }); }, 'key 重复');
  expectErr('本地化：中文文本为空', function (st) { st.loc.push({ key: 'custom_99', zh: '   ', en: 'X' }); }, '中文文本不能为空');
  expectErr('本地化：English 为空', function (st) { st.loc.push({ key: 'custom_99', zh: '唯一新中文C', en: '   ' }); }, 'English 不能为空');
  expectErr('本地化：中文文本重复', function (st) { st.loc.push({ key: 'custom_99', zh: '开始游戏', en: 'X' }); }, '中文文本重复');
  expectErr('本地化：内置 key 不可删除（纯 UI 键）', function (st) { st.loc.splice(keyIdx(st, '开始游戏'), 1); }, '内置词条不可删除');
  expectErr('本地化：内置 key 不可删除（被表引用）', function (st) { st.loc.splice(keyIdx(st, '复古游戏卡带'), 1); }, '内置词条不可删除');
  expectErr('本地化：删除被表引用的 key 会报未绑定', function (st) {
    // 自定义 key 被表引用：模拟绑定到 custom key 后删除
    const idx = Core.addLocEntry(st);
    st.loc[idx].zh = '自定义绑定词'; st.loc[idx].en = 'Custom Bound';
    st.items[0].nameKey = st.loc[idx].key;
    st.loc.splice(idx, 1);
  }, '未绑定本地化词条');

  // 新增 / 删除自定义行
  const stCustom = fresh();
  const ci1 = Core.addLocEntry(stCustom);
  check(stCustom.loc[ci1].key === 'custom_1' && stCustom.loc[ci1].zh === '' && stCustom.loc[ci1].en === '', '新增自定义行：自动生成专用 key custom_1，zh/en 初始为空');
  const ci2 = Core.addLocEntry(stCustom);
  check(stCustom.loc[ci2].key === 'custom_2', '再次新增：key 递增 custom_2');
  stCustom.loc[ci1].zh = '测试自定义词条'; stCustom.loc[ci1].en = 'Test Custom Entry';
  check(Core.canDeleteLocEntry(stCustom, ci1), '未被引用的自定义行可删除');
  check(!Core.deleteLocEntry(stCustom, keyIdx(stCustom, '开始游戏')), '内置 key 删除被拒绝');
  stCustom.loc[ci2].zh = '测试自定义词条2'; stCustom.loc[ci2].en = 'Test Custom Entry 2';
  check(Core.deleteLocEntry(stCustom, ci2) && stCustom.loc.length === N + 1, '删除未引用的自定义行成功');
  check(Core.validateWorkspace(stCustom).ok, '新增有效自定义行后校验通过');
  check(Core.deleteLocEntry(stCustom, ci1) && stCustom.loc.length === N, '删除剩余自定义行恢复到 304');
  // 自定义 key 被表引用时不可删
  const stUsed = fresh();
  const ui = Core.addLocEntry(stUsed);
  stUsed.loc[ui].zh = '被表引用的新词'; stUsed.loc[ui].en = 'Referenced New Term';
  stUsed.items[0].nameKey = stUsed.loc[ui].key;
  check(!Core.canDeleteLocEntry(stUsed, ui), '被表引用的自定义 key 不可删除');
  check(Core.validateWorkspace(stUsed).ok, '表绑定到自定义 key 后校验通过（通用绑定）');

  // ---- 编辑辅助：key 固定、中文联动 ----
  const stEdit = fresh();
  Core.setTableZh(stEdit, 'items', 0, 'name', '复古游戏卡带·改');
  check(stEdit.items[0].nameKey === '复古游戏卡带', '改表格中文：绑定 key 保持不变（仍为 复古游戏卡带）');
  check(Core.getZhForKey(stEdit, '复古游戏卡带') === '复古游戏卡带·改', '改表格中文：更新 localization 该 key 的 zh');
  check(Core.getEnForKey(stEdit, '复古游戏卡带') === 'Retro Game Cartridge', '改表格中文：该 key 的英文保留');
  check(Core.validateWorkspace(stEdit).ok, '改表格中文后校验通过');
  let pp = Core.buildPayload(stEdit);
  check(pp.catalog.items[0].name === '复古游戏卡带·改' && pp.catalog.items[0].nameKey === '复古游戏卡带' && pp.catalog.items[0].nameEn === 'Retro Game Cartridge', 'payload：name 取绑定 zh，nameKey 稳定，nameEn 取绑定 en');
  Core.setTableEn(stEdit, 'items', 0, 'nameEn', 'Retro Game Cartridge Deluxe');
  check(Core.getEnForKey(stEdit, '复古游戏卡带') === 'Retro Game Cartridge Deluxe', '改表格英文：更新同 key 的 localization.en');
  check(Core.stateSnapshot(stEdit) !== Core.stateSnapshot(fresh()), 'stateSnapshot 反映修改（未保存检测）');
  // 本地化表改 zh/en → 表格单元格同步（单一数据源）
  const stLoc = fresh();
  const iCat = keyIdx(stLoc, '蓝釉招财猫');
  Core.setLocZh(stLoc, iCat, '蓝釉招财猫·改');
  Core.setLocEn(stLoc, iCat, 'Blue-Glaze Lucky Cat Deluxe');
  pp = Core.buildPayload(stLoc);
  check(pp.catalog.items[1].name === '蓝釉招财猫·改' && pp.catalog.items[1].nameEn === 'Blue-Glaze Lucky Cat Deluxe' && pp.catalog.items[1].nameKey === '蓝釉招财猫', '本地化表改 zh/en：物品表对应单元格同步（key 仍为 蓝釉招财猫）');
  check(Core.validateWorkspace(stLoc).ok, '本地化表改 zh/en 后校验通过');
  // 共享类别：同一 key 被两行引用 → 改一次两行同步
  const stShared = fresh();
  Core.setTableZh(stShared, 'items', 2, 'category', '潮流手办·改'); // i303
  pp = Core.buildPayload(stShared);
  check(pp.catalog.items[2].category === '潮流手办·改' && pp.catalog.items[13].category === '潮流手办·改', '共享类别 key：改一处（i303）两行（i303/i402）同步新中文');
  check(pp.catalog.items[2].categoryKey === '潮流手办' && pp.catalog.items[13].categoryKey === '潮流手办', '共享类别 key 保持稳定（潮流手办）');
  check(Core.validateWorkspace(stShared).ok, '共享类别改中文后校验通过（zh 仍唯一）');

  // 内置 key 不能直接改 key / 删 key；zh 可改
  const stBuiltinEdit = fresh();
  Core.setLocZh(stBuiltinEdit, keyIdx(stBuiltinEdit, '开始游戏'), '开始游戏！');
  check(Core.validateWorkspace(stBuiltinEdit).ok, '内置 key 的中文可编辑（开始游戏 → 开始游戏！）');
  check(stBuiltinEdit.loc[keyIdx(stBuiltinEdit, '开始游戏')].key === '开始游戏', '内置 key 不随中文改变');

  // payload 形状
  const pl = Core.buildPayload(fresh());
  check(Object.keys(pl.config).join(',') === 'rarities,upgrades,consumables', 'payload config 顶层顺序 = rarities, upgrades, consumables');
  check(pl.config.rarities.length === 4 && Object.keys(pl.config.rarities[0]).join(',') === RARITY_FIELDS, 'payload config.rarities = 4 行、字段顺序 rarity,accent,sub,baseWeight,priceWeightExponent');
  check(pl.config.rarities[0].accent === '#6FA8A0' && pl.config.rarities[0].sub === '#3F6F68' && pl.config.rarities[0].baseWeight === 64 && pl.config.rarities[0].priceWeightExponent === 0.5, 'payload rarities[0] 值正确（64 / 0.5 / #6FA8A0 / #3F6F68）');
  check(Object.keys(pl.catalog.items[0]).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub,nameKey,categoryKey,descKey,nameEn,categoryEn,descEn', 'payload 物品行 = 9 基础 + 3 key + 3 English');
  check(Object.keys(pl.config.upgrades[0]).join(',') === 'id,name,tag,desc,maxLevel,baseCost,costScale,step,nameKey,descKey,nameEn,descEn', 'payload 强化行 = 8 基础 + 2 key + 2 English');
  check(Object.keys(pl.config.consumables[0]).join(',') === 'id,name,tag,desc,baseCost,nameKey,descKey,nameEn,descEn', 'payload 道具行 = 5 基础 + 2 key + 2 English');
  check(pl.localization.entries.length === N && Object.keys(pl.localization.entries[0]).join(',') === 'key,zh,en', 'payload localization 为 key/zh/en 并保留全部条目');
  check(pl.catalog.items[0].nameEn === 'Retro Game Cartridge' && pl.catalog.items[0].categoryEn === 'Retro Toys', 'payload English 由绑定 key 派生');
  const stSnap = fresh();
  const snapBefore = Core.stateSnapshot(stSnap);
  stSnap.rarities[0].baseWeight = 50;
  check(Core.stateSnapshot(stSnap) !== snapBefore, 'stateSnapshot 反映 rarities 修改（未保存检测 / 重载恢复基线）');

  // 每级效果提示
  check(Core.effectHint('clawSize', 0.05).includes('爪径 +0.05/级'), '每级效果提示：爪径 +0.05/级');
  check(Core.effectHint('valueMult', 0.26).includes('售价 +26%/级'), '每级效果提示：售价 +26%/级');
  check(Core.effectHint('critSell', 0.035).includes('整批加价概率 +3.5%/级'), '每级效果提示：整批加价概率 +3.5%/级');

  // ---- 翻译记忆同步 ----
  const stSync = fresh();
  let sr = Core.syncEnFromMemory(stSync, 'localization', keyIdx(stSync, '开始游戏'), 'en');
  check(sr.ok && sr.en === 'Start Game' && stSync.loc[keyIdx(stSync, '开始游戏')].en === 'Start Game', '同步：本地化表「开始游戏」按中文 → Start Game');
  stSync.loc[keyIdx(stSync, '开始游戏')].en = 'WRONG';
  sr = Core.syncEnFromMemory(stSync, 'localization', keyIdx(stSync, '开始游戏'), 'en');
  check(sr.ok && stSync.loc[keyIdx(stSync, '开始游戏')].en === 'Start Game', '同步：错误英文被翻译记忆覆盖回正确值');
  sr = Core.syncEnFromMemory(stSync, 'upgrades', 0, 'nameEn');
  check(sr.ok && Core.getEnForKey(stSync, '巨型钛金爪') === 'Giant Titanium Claw', '同步：强化表 English 列按绑定 key 中文 → Giant Titanium Claw');
  sr = Core.syncEnFromMemory(stSync, 'items', 0, 'descEn');
  check(sr.ok && sr.en === 'A mint-condition gold cartridge from the 8-bit era, still rumored to hold the last unopened copy from a midnight arcade.', '同步：物品表 English description 按中文 → 正确英文');
  // 未找到：不清空、不改中文
  const stMiss = fresh();
  Core.setTableZh(stMiss, 'items', 0, 'name', '完全不存在的自定义中文');
  const beforeEn = Core.getEnForKey(stMiss, '复古游戏卡带');
  sr = Core.syncEnFromMemory(stMiss, 'items', 0, 'nameEn');
  check(!sr.ok && sr.reason === 'not-found' && Core.getEnForKey(stMiss, '复古游戏卡带') === beforeEn, '同步：未找到记忆时不清空/不改英文（返回 not-found）');
  // 空中文
  const stEmptyZh = fresh();
  Core.setTableZh(stEmptyZh, 'items', 0, 'name', '   ');
  sr = Core.syncEnFromMemory(stEmptyZh, 'items', 0, 'nameEn');
  check(!sr.ok && sr.reason === 'empty-zh', '同步：中文为空时提示无法同步（empty-zh）');
  // 旧代码 key（用户改名前的翻译记忆）
  const stOld = fresh();
  Core.setTableZh(stOld, 'consumables', 0, 'name', FEVER_OLD_ZH);
  sr = Core.syncEnFromMemory(stOld, 'consumables', 0, 'nameEn');
  check(sr.ok && sr.en === FEVER_OLD_EN && Core.getEnForKey(stOld, FEVER_KEY) === FEVER_OLD_EN, '同步：把中文改回旧词「狂热幸运券 (下15抽)」→ 翻译记忆仍给出旧英文 Fever Ticket (15 pulls)');
  check(Core.validateWorkspace(stOld).ok, '同步旧词条后校验通过（zh 唯一）');
  // 同 key 共享英文：改一个共享 key 的 en，两行读到同一值
  const stShareEn = fresh();
  Core.setTableEn(stShareEn, 'items', 2, 'categoryEn', 'Designer Toys v2');
  pp = Core.buildPayload(stShareEn);
  check(pp.catalog.items[2].categoryEn === 'Designer Toys v2' && pp.catalog.items[13].categoryEn === 'Designer Toys v2' && pp.catalog.items[2].categoryKey === pp.catalog.items[13].categoryKey, '同 key 共享 English：改 i303 类别英文同时反映到 i402');

  // ---- Glyph ----
  const g0 = Core.glyphInfo(base, 'cassette');
  check(g0.known && g0.index === 0 && g0.x === 0 && g0.y === 0 && g0.tile === 384, 'glyphInfo：cassette → index 0 / (0,0) / tile 384');
  const g47 = Core.glyphInfo(base, 'escape_key');
  check(g47.known && g47.index === 47 && g47.x === 7 * 384 && g47.y === 5 * 384, 'glyphInfo：escape_key → index 47 / (2688,1920)');
  check(Core.glyphInfo(base, 'no_such_glyph').known === false, 'glyphInfo：未知 glyph → known=false（显示占位）');
  check(GLYPH_LIST.every(function (g) { return Core.glyphIndex(base, g) >= 0; }) && base.items.every(function (it) { return Core.glyphInfo(base, it.glyph).known; }), '48 个真实物品 glyph 全部能在 8×6 图集映射中找到');
  check(Core.glyphInfo(base, 'cat').x === 40 * 0 + 384 && Core.glyphInfo(base, 'cat').index === 1, 'glyphInfo：cat → index 1（列 1）');

  // ---- diff：编辑后变化 / 新增 / 删除 / 标记 ----
  const baseObj = { catalog: realCat, config: realCfg, localization: realLoc };
  const stDiff = fresh();
  Core.setTableEn(stDiff, 'items', 0, 'nameEn', 'Changed EN');
  Core.setTableZh(stDiff, 'items', 0, 'name', '复古游戏卡带·改');
  stDiff.items[0].basePrice = 4670;
  stDiff.items[0].glyph = 'cat';
  Core.setTableZh(stDiff, 'upgrades', 0, 'name', '巨型钛金爪·改');
  const dd = Core.computeDiff(stDiff, { available: true, baseline: baseObj });
  // 改表格中文/英文会同时更新绑定 key 的 localization.zh/en，因此除表内 5 格外，还应有 3 格本地化表变更
  check(dd.available && dd.count === 8, 'diff：编辑后逐格变更 = 物品 name/nameEn/basePrice/glyph + 强化 name + 本地化 3 格（8 项）', '实际 ' + dd.count + ': ' + dd.items.map(function (x) { return x.table + '.' + x.field; }).join(','));
  check(dd.items.some(function (x) { return x.table === 'localization' && x.field === 'en' && x.oldValue === 'Retro Game Cartridge' && x.newValue === 'Changed EN'; }), 'diff：物品改 English 同时列出本地化条目 en 变更（单一数据源）');
  check(dd.items.some(function (x) { return x.table === 'localization' && x.field === 'zh' && x.newValue === '复古游戏卡带·改'; }), 'diff：物品改中文同时列出本地化条目 zh 变更');
  check(dd.items.some(function (x) { return x.table === 'items' && x.field === 'nameEn' && x.oldValue === 'Retro Game Cartridge' && x.newValue === 'Changed EN'; }), 'diff：物品 nameEn old→new 正确');
  check(dd.items.some(function (x) { return x.table === 'items' && x.field === 'name' && x.oldValue === '复古游戏卡带' && x.newValue === '复古游戏卡带·改'; }), 'diff：物品 name 中文 old→new 正确');
  check(dd.items.some(function (x) { return x.table === 'items' && x.field === 'basePrice' && x.oldValue === '4660' && x.newValue === '4670'; }), 'diff：物品 basePrice 数值 old→new 正确');
  check(dd.marks.items[0].nameEn && dd.marks.items[0].name && dd.marks.items[0].basePrice && dd.marks.items[0].glyph && !dd.marks.items[1], 'diff marks：仅变更字段标记未提交，未改行不标记');
  check(dd.marks.upgrades[0].name && !dd.marks.upgrades[1], 'diff marks：强化 name 标记未提交');
  check(Core.DIFF_FIELDS.items.every(function (f) { return f.field !== 'accent' && f.field !== 'sub'; }) && Core.DIFF_FIELDS.rarities.map(function (f) { return f.field; }).join(',') === RARITY_FIELDS, 'DIFF_FIELDS：物品表不再含 accent/sub；星级表含 5 个字段');
  // 新增 / 删除本地化行
  const stDiff2 = fresh();
  const addI = Core.addLocEntry(stDiff2);
  stDiff2.loc[addI].zh = '新增词条A'; stDiff2.loc[addI].en = 'New Entry A';
  const dd2 = Core.computeDiff(stDiff2, { available: true, baseline: baseObj });
  check(dd2.addedRowKeys.indexOf('custom_1') >= 0 && dd2.items.some(function (x) { return x.table === 'localization' && x.field === 'zh' && x.kind === 'added' && x.newValue === '新增词条A' && x.oldValue === null; }), 'diff：新增自定义行 → added 条目（old=null）与整行 marks');
  const baseWithCustom = { catalog: realCat, config: realCfg, localization: { entries: realLoc.entries.concat([{ key: 'custom_9', zh: '待删词条', en: 'Delete Me' }]) } };
  const dd3 = Core.computeDiff(fresh(), { available: true, baseline: baseWithCustom });
  check(dd3.deletedKeys.indexOf('custom_9') >= 0 && dd3.items.some(function (x) { return x.table === 'localization' && x.kind === 'deleted' && x.oldValue === '待删词条' && x.newValue === null && x.index === null; }), 'diff：基线有而当前没有的词条 → deleted 条目（new=null）');
  check(Core.computeDiff(fresh(), { available: true, baseline: baseObj }).count === 0, 'diff：与基线一致时为 0（无修改显示与 HEAD 一致）');

  // ---- 星级表 diff / 未提交标记（改 accent 不改 item diff） ----
  const stRarDiff = fresh();
  stRarDiff.rarities[0].accent = '#112233';
  stRarDiff.rarities[0].baseWeight = 80;
  stRarDiff.rarities[2].priceWeightExponent = 1;
  const rd = Core.computeDiff(stRarDiff, { available: true, baseline: baseObj });
  check(rd.count === 3 && rd.items.every(function (x) { return x.table === 'rarities'; }), 'diff：改星级表 accent/baseWeight/指数 → 仅 3 格 rarities 变更（物品表 accent 派生变更不重复计）', '实际 ' + rd.count + ': ' + rd.items.map(function (x) { return x.table + '.' + x.field; }).join(','));
  check(rd.items.some(function (x) { return x.field === 'accent' && x.oldValue === '#6FA8A0' && x.newValue === '#112233' && x.kind === 'changed'; }) &&
    rd.items.some(function (x) { return x.field === 'baseWeight' && x.oldValue === '64' && x.newValue === '80'; }) &&
    rd.items.some(function (x) { return x.table === 'rarities' && x.index === 2 && x.field === 'priceWeightExponent' && x.oldValue === '0.5' && x.newValue === '1'; }),
    'diff：rarities 逐格 old→new 正确（accent / baseWeight / priceWeightExponent）');
  check(rd.marks.rarities[0] && rd.marks.rarities[0].accent && rd.marks.rarities[0].baseWeight && rd.marks.rarities[2].priceWeightExponent && !rd.marks.items[0] && !rd.marks.rarities[1],
    'diff marks：星级表仅改动的字段/行标记未提交（物品表无 accent 标记）');
  const stRarDiffLower = fresh(); stRarDiffLower.rarities[0].accent = '#6fa8a0';
  check(Core.computeDiff(stRarDiffLower, { available: true, baseline: baseObj }).count === 0, 'diff：星级表 accent 仅大小写不同 → 视为无变更（大写归一化比较）');
  const oldBaseNoRarity = makeOldSchemaBaseline(realCat, realCfg, realLoc);
  const rdOld = Core.computeDiff(fresh(), { available: true, baseline: oldBaseNoRarity });
  check(rdOld.items.some(function (x) { return x.table === 'rarities' && x.kind === 'added' && x.field === 'baseWeight'; }) && rdOld.items.filter(function (x) { return x.table === 'rarities'; }).length === 20, 'diff：基线无 rarities → 星级表 4 行按新增（20 格）列出');
}

// ======================= 3. 迁移 / 提取器夹具 =======================

async function fixtureTests(tmpBase) {
  section('3. 迁移 / 提取脚本夹具：旧 schema→key、翻译记忆优先级、--missing-only / --resync / --check');
  const fx = path.join(tmpBase, 'fixture-v2');
  for (const d of ['Assets/Scripts/UI', 'Assets/Resources/Config', 'Assets/Resources/Catalog', 'tools/config-editor']) fs.mkdirSync(path.join(fx, d), { recursive: true });
  const mainPath = path.join(fx, 'Assets/Scripts/UI/GameLocalization.cs');
  const contentPath = path.join(fx, 'Assets/Scripts/UI/GameLocalization.Content.cs');
  const locPath = path.join(fx, 'Assets/Resources/Config/localization.json');
  const manPath = path.join(fx, 'tools/config-editor/builtin-keys.json');
  const memPath = path.join(fx, 'tools/config-editor/translation-memory.json');
  const reportPath = path.join(fx, 'report.json');

  function mainText(includeNew) {
    return [
      'using System.Collections.Generic;',
      'namespace CatchDoll.UI',
      '{',
      '    public static partial class GameLocalization',
      '    {',
      '        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.Ordinal)',
      '        {',
      '            { "甲", "Alpha Code" },',
      '            { "乙 \\"引号\\"", "Beta \\"quoted\\"" },',
      '            { "丙\\\\反斜杠", "Gamma\\\\slash" },',
      '            { "换行\\n键", "Line\\nBreak" },',
      '            { "冲突", "Code Conflict" },',
      '            { "制表\\t键", "Tab\\tValue" },',
      '            { "Unicode \\u4E2D", "Unicode \\u4E2D" },',
      '            { @"逐字""引号", @"Verbatim ""Quote""" },',
      '            { "用户旧名", "Old User Name" },',
      includeNew ? '            { "新增代码词条", "New Code Entry" },' : '            // (future code entry slot)',
      '        };',
      '    }',
      '}',
      ''
    ].filter(function (l) { return l !== ''; }).join('\n') + '\n';
  }
  const contentText = [
    'using System.Collections.Generic;',
    'namespace CatchDoll.UI',
    '{',
    '    public static partial class GameLocalization',
    '    {',
    '        static partial void AddExtra()',
    '        {',
    '            Exact["物品一"] = "Item One";',
    '            Exact["冲突"] = "Content Conflict";',
    '            Exact["Emoji \\uD83D\\uDE00"] = "Smile \\uD83D\\uDE00";',
    '        }',
    '    }',
    '}',
    ''
  ].join('\n');
  fs.writeFileSync(mainPath, mainText(false), 'utf8');
  fs.writeFileSync(contentPath, contentText, 'utf8');
  // 迁移前旧 zh-key 结构（含手工改过的英文、用户改名、旧代码词条被改名的场景）
  const oldLoc = { entries: [
    { zh: '甲', en: 'Alpha Existing' },
    { zh: '乙 "引号"', en: 'Beta "quoted"' },
    { zh: '丙\\反斜杠', en: 'Gamma\\slash' },
    { zh: '换行\n键', en: 'Line\nBreak' },
    { zh: '冲突', en: 'Existing Conflict' },
    { zh: '制表\t键', en: 'Tab\tValue' },
    { zh: 'Unicode 中', en: 'Unicode 中' },
    { zh: '逐字"引号', en: 'Verbatim "Quote"' },
    { zh: '用户改名 ', en: 'User Renamed' },
    { zh: '物品一', en: 'Item One' },
    { zh: 'Emoji 😀', en: 'Smile 😀' }
  ] };
  fs.writeFileSync(locPath, JSON.stringify(oldLoc, null, 2) + '\n', 'utf8');
  fs.writeFileSync(manPath, JSON.stringify({ keys: oldLoc.entries.map(function (e) { return e.zh; }) }, null, 2) + '\n', 'utf8');
  fs.writeFileSync(path.join(fx, 'Assets/Resources/Catalog/catalog.json'), '{"items": []}\n', 'utf8');
  fs.writeFileSync(path.join(fx, 'Assets/Resources/Config/game-config.json'), '{"upgrades": [], "consumables": []}\n', 'utf8');

  const migrator = path.join(HERE, 'migrate-v2.py');
  const extractor = path.join(HERE, 'extract-localization.py');
  const r1 = await runPython([migrator, '--root', fx, '--report', reportPath]);
  const rep1 = fs.existsSync(reportPath) ? readJson(reportPath) : null;
  check(r1.code === 0 && rep1 && rep1.ok && rep1.migrated && rep1.wasOldSchema, 'migrate-v2：旧 zh-key 结构迁移成功', (r1.stdout + r1.stderr).slice(-300));
  const newLoc = readJson(locPath);
  check(newLoc.entries.length === 11 && newLoc.entries.every(function (e) { return Object.keys(e).join(',') === 'key,zh,en' && e.key === e.zh; }), '迁移后：11 条 {key,zh,en}，key = 旧 zh、zh 初值 = key');
  check(newLoc.entries.find(function (e) { return e.key === '用户改名 '; }).en === 'User Renamed', '迁移后：用户改名条目保留（key=用户改名 ，不是旧代码词条名）');
  const newMan = readJson(manPath).keys;
  check(newMan.length === 11 && newMan.includes('用户改名 ') && !newMan.includes('用户旧名'), '迁移后：builtin-keys = 迁移时 11 个稳定 key（含 用户改名 ，不含旧代码词条 用户旧名）');
  const mem = readJson(memPath);
  const memMap = {};
  mem.forEach(function (e) { memMap[e.zh] = e.en; });
  check(Array.isArray(mem) && mem.length === 12, '翻译记忆 = 代码 11 条 ∪ localization 11 条 → 12 条（多出旧代码词条 用户旧名）', '实际 ' + mem.length);
  check(memMap['甲'] === 'Alpha Existing' && memMap['冲突'] === 'Existing Conflict', '翻译记忆冲突：localization 优先于代码 exact（甲 / 冲突 用现有英文）');
  check(memMap['用户旧名'] === 'Old User Name' && memMap['用户改名 '] === 'User Renamed', '翻译记忆同时保留旧代码词条「用户旧名」与用户改名后的「用户改名 」');
  check(memMap['乙 "引号"'] === 'Beta "quoted"' && memMap['丙\\反斜杠'] === 'Gamma\\slash' && memMap['换行\n键'] === 'Line\nBreak' && memMap['制表\t键'] === 'Tab\tValue' && memMap['Unicode 中'] === 'Unicode 中' && memMap['逐字"引号'] === 'Verbatim "Quote"' && memMap['Emoji 😀'] === 'Smile 😀', '迁移/记忆：C# 转义（\\" \\\\ \\n \\t \\uXXXX 逐字字符串 代理对）全部正确解码');
  check(rep1.memoryConflicts.length >= 2, 'migrate 报告冲突：甲 / 冲突（已用 localization 解决）', JSON.stringify(rep1.memoryConflicts));

  // 幂等：再次 migrate 不改变 key/zh/en
  const beforeLocBytes = fs.readFileSync(locPath);
  const r1b = await runPython([migrator, '--root', fx]);
  check(r1b.code === 0 && fs.readFileSync(locPath).equals(beforeLocBytes), 'migrate-v2 幂等：已是 key 结构时不改 localization（字节不变）');

  // --check：代码有 2 处与现有英文不同（用户手工改过）；无缺失
  const ck1 = await runPython([extractor, '--root', fx, '--check', '--report', reportPath]);
  const repCk1 = readJson(reportPath);
  check(ck1.code === 1 && repCk1.mismatches.length === 2 && repCk1.missing.length === 0 && repCk1.memoryCovered.length === 1, 'extract --check：报告 2 处英文不一致（甲/冲突）、0 缺失、1 条由翻译记忆覆盖（用户旧名）', JSON.stringify({ m: repCk1.mismatches.length, x: repCk1.missing.length, mem: repCk1.memoryCovered.length }));

  // --missing-only：不覆盖手工英文、不补回翻译记忆旧词条
  const mo1 = await runPython([extractor, '--root', fx, '--missing-only', '--report', reportPath]);
  const repMo1 = readJson(reportPath);
  const afterMo1 = readJson(locPath);
  check(mo1.code === 0 && afterMo1.entries.find(function (e) { return e.key === '甲'; }).en === 'Alpha Existing' && afterMo1.entries.find(function (e) { return e.key === '冲突'; }).en === 'Existing Conflict', '--missing-only：保留手工编辑的英文（甲 / 冲突 不被覆盖）');
  check(afterMo1.entries.length === 11 && !afterMo1.entries.some(function (e) { return e.key === '用户旧名'; }), '--missing-only：不把翻译记忆中的旧代码词条「用户旧名」补回 localization');
  check(repMo1.added.length === 0 && repMo1.keptExistingDiff.length === 2, '--missing-only 报告：新增 0、保留差异 2');

  // --resync：用代码英文重写 甲/冲突，保留用户改名条目
  const rs1 = await runPython([extractor, '--root', fx, '--resync', '--report', reportPath]);
  const repRs1 = readJson(reportPath);
  const afterRs1 = readJson(locPath);
  check(rs1.code === 0 && afterRs1.entries.find(function (e) { return e.key === '甲'; }).en === 'Alpha Code' && afterRs1.entries.find(function (e) { return e.key === '冲突'; }).en === 'Content Conflict', '--resync：按代码英文重写（Content 优先：冲突 → Content Conflict）');
  check(afterRs1.entries.length === 11 && afterRs1.entries.find(function (e) { return e.key === '用户改名 '; }).en === 'User Renamed', '--resync：保留用户改名条目，不新增旧代码词条 用户旧名');
  check(repRs1.updated.length === 2 && repRs1.added.length === 0, '--resync 报告：更新 2 条、新增 0');
  const ck2 = await runPython([extractor, '--root', fx, '--check']);
  check(ck2.code === 0, '--resync 后 --check 通过');

  // 新代码词条：追加到 C# → --check 缺失 → --missing-only 新增 key + builtin
  fs.writeFileSync(mainPath, mainText(true), 'utf8');
  const ck3 = await runPython([extractor, '--root', fx, '--check', '--report', reportPath]);
  const repCk3 = readJson(reportPath);
  check(ck3.code === 1 && repCk3.missing.length === 1 && repCk3.missing[0].zh === '新增代码词条', '新代码词条：--check 报告缺失 1 条（新增代码词条）');
  const mo2 = await runPython([extractor, '--root', fx, '--missing-only', '--report', reportPath]);
  const repMo2 = readJson(reportPath);
  const afterMo2 = readJson(locPath);
  const newEntry = afterMo2.entries.find(function (e) { return e.key === '新增代码词条'; });
  check(mo2.code === 0 && newEntry && newEntry.zh === '新增代码词条' && newEntry.en === 'New Code Entry', '--missing-only：新代码词条新增为 key=新增代码词条 的条目');
  check(repMo2.added.length === 1 && readJson(manPath).keys.includes('新增代码词条') && readJson(manPath).keys.length === 12, '新代码词条：builtin-keys 追加其 key（11 → 12）');
  const ck4 = await runPython([extractor, '--root', fx, '--check']);
  check(ck4.code === 0, '补充新代码词条后 --check 通过');

  // 自定义词条 + 手工改英文：--missing-only / --resync 保留
  const curLoc = readJson(locPath);
  curLoc.entries.push({ key: 'custom_77', zh: '自定义词条', en: 'Custom Entry' });
  curLoc.entries.find(function (e) { return e.key === '甲'; }).en = 'Manual Alpha';
  fs.writeFileSync(locPath, JSON.stringify(curLoc, null, 2) + '\n', 'utf8');
  const mo3 = await runPython([extractor, '--root', fx, '--missing-only']);
  const afterMo3 = readJson(locPath);
  check(mo3.code === 0 && afterMo3.entries.find(function (e) { return e.key === 'custom_77'; }).en === 'Custom Entry' && afterMo3.entries.find(function (e) { return e.key === '甲'; }).en === 'Manual Alpha', '--missing-only：保留自定义词条与手工英文');
  const rs2 = await runPython([extractor, '--root', fx, '--resync']);
  const afterRs2 = readJson(locPath);
  check(rs2.code === 0 && afterRs2.entries.find(function (e) { return e.key === 'custom_77'; }).en === 'Custom Entry' && afterRs2.entries.find(function (e) { return e.key === '甲'; }).en === 'Alpha Code', '--resync：保留自定义词条、重写代码词条英文');
  check(!readJson(manPath).keys.includes('custom_77'), '--resync 不把自定义 key 加入 builtin-keys');

  // 损坏源码 / 缺文件
  const broken = path.join(tmpBase, 'fixture-v2-broken');
  fs.mkdirSync(path.join(broken, 'Assets/Scripts/UI'), { recursive: true });
  fs.writeFileSync(path.join(broken, 'Assets/Scripts/UI/GameLocalization.cs'), 'Exact = new Dictionary<string, string>() { { "甲", "未闭合 } };', 'utf8');
  fs.writeFileSync(path.join(broken, 'Assets/Scripts/UI/GameLocalization.Content.cs'), '// empty\n', 'utf8');
  const rBroken = await runPython([extractor, '--root', broken]);
  check(rBroken.code === 1 && (rBroken.stdout + rBroken.stderr).length > 0, '提取器遇到损坏源码明确失败（非 0 退出）');
  const missing = path.join(tmpBase, 'fixture-v2-missing');
  fs.mkdirSync(path.join(missing, 'Assets/Scripts/UI'), { recursive: true });
  fs.copyFileSync(mainPath, path.join(missing, 'Assets/Scripts/UI/GameLocalization.cs'));
  fs.copyFileSync(contentPath, path.join(missing, 'Assets/Scripts/UI/GameLocalization.Content.cs'));
  const rMissing = await runPython([extractor, '--root', missing, '--check']);
  check(rMissing.code === 1, '--check 在 localization.json 缺失时返回非 0');
}

// ======================= 4. HTTP（临时 Git 仓库） =======================

async function httpTests(tmpBase, ctx) {
  section('4. 本地服务器（--root 临时 Git 仓库）：绑定/保存/错误/提交隔离/降级');
  const N = ctx.N;
  const manifestKeys = ctx.man.keys;
  const repo = makeTempGitRepo(tmpBase, 'api-repo');
  const p = projectPaths(repo);
  let server = null;

  async function freshState() {
    const g = await getData(server.url);
    if (!g.body || !g.body.ok) throw new Error('GET /api/data 失败：' + JSON.stringify(g.body) + ' ' + (g.error || ''));
    return Core.hydrateWorkspace(g.body);
  }
  function head() { return runGitText(repo, ['rev-parse', 'HEAD']).stdout; }
  function changedPathsSinceHead() {
    const r = runGitText(repo, ['diff', '--name-only', 'HEAD', '--'].concat(DATA_RELS));
    return r.stdout ? r.stdout.split(/\r?\n/).filter(Boolean) : [];
  }

  try {
    server = await startServer(repo);
    check(server.port > 0 && server.url.indexOf('127.0.0.1') >= 0, 'serve.py 启动（端口 ' + server.port + '，仅 127.0.0.1）');
    check(p.catalog.indexOf(repo) === 0, '临时副本/仓库位于系统临时目录');
    const head0 = head();

    // ---- GET /api/data ----
    let g = await getData(server.url);
    let data = g.body;
    check(g.status === 200 && data && data.ok === true && data.schemaVersion === 2, 'GET /api/data 返回 200 / ok / schemaVersion 2');
    check(data.catalog.items.length === 48 && data.config.upgrades.length === 6 && data.config.consumables.length === 2 && data.localization.entries.length === N, 'GET 条目数：48 / 6 / 2 / ' + N);
    check(Array.isArray(data.config.rarities) && data.config.rarities.length === 4 && data.config.rarities.map(function (r) { return r.rarity; }).join(',') === '3,4,5,6', 'GET config.rarities：4 行（3,4,5,6★）');
    check(data.config.rarities.every(function (r, i) { return Object.keys(r).join(',') === RARITY_FIELDS && r.accent === EXPECTED_RARITIES[i].accent && r.sub === EXPECTED_RARITIES[i].sub && r.baseWeight === EXPECTED_RARITIES[i].baseWeight && r.priceWeightExponent === EXPECTED_RARITIES[i].priceWeightExponent; }), 'GET config.rarities：字段顺序/默认值正确');
    check(Array.isArray(data.meta.builtinItemIds) && data.meta.builtinItemIds.length === 48 && data.meta.builtinItemIds.includes('i301') && data.meta.builtinItemIds.includes('i612'), 'GET meta.builtinItemIds = 48 个内置物品 id');
    check(data.catalog.items[0].accent === '#6FA8A0' && data.catalog.items[0].sub === '#3F6F68' && data.catalog.items[12].accent === '#9A82B8' && data.catalog.items[24].accent === '#D8B25C' && data.catalog.items[36].accent === '#C24C58', 'GET 物品 accent/sub 由星级表派生（3/4/5/6★ 主色）');
    check(data.localization.entries.every(function (e) { return Object.keys(e).join(',') === 'key,zh,en'; }), 'GET localization 为 key/zh/en 结构');
    check(data.catalog.items[0].nameKey === '复古游戏卡带' && data.catalog.items[0].categoryKey === '怀旧潮玩' && data.catalog.items[0].descKey === '八位机时代的绝版金卡，外壳磨得发亮，仍能读出像素小人的呼吸。据说这是某间午夜游戏厅最后一盘未开封的存货。', 'GET 物品按 zh 匹配回稳定 key（nameKey/categoryKey/descKey）');
    check(data.catalog.items[0].nameEn === 'Retro Game Cartridge' && data.catalog.items[0].categoryEn === 'Retro Toys', 'GET 物品 English 列由绑定 key 派生');
    check(data.config.upgrades[0].nameKey === '巨型钛金爪' && data.config.upgrades[0].nameEn === 'Giant Titanium Claw', 'GET 强化 nameKey/nameEn 正确（clawSize）');
    check(data.config.consumables[0].nameKey === FEVER_KEY && data.config.consumables[0].name === FEVER_KEY && data.config.consumables[0].nameEn === FEVER_EN, 'GET 道具 fever：key=「狂热幸运券 」/ zh=「狂热幸运券 」/ en=Fever Ticket（用户数据保留）');
    check(Array.isArray(data.glyphMap.glyphs) && data.glyphMap.glyphs.length === 48 && data.glyphMap.columns === 8 && data.glyphMap.rows === 6 && data.glyphMap.tile === 384 && data.glyphMap.atlasUrl === '/api/atlas.png', 'GET glyphMap：48 glyph / 8×6 / tile 384 / atlasUrl');
    check(Array.isArray(data.translationMemory) && data.translationMemory.length === 305, 'GET translationMemory 305 条');
    check(Array.isArray(data.meta.builtinKeys) && data.meta.builtinKeys.length === manifestKeys.length && data.meta.builtinKeys.includes(FEVER_KEY), 'GET meta.builtinKeys = 304 稳定 key（含 狂热幸运券 ）');
    const pathKey = function (x) { const s = String(x); try { return (fs.realpathSync.native ? fs.realpathSync.native(s) : fs.realpathSync(s)).toLowerCase(); } catch (e) { return path.resolve(s).toLowerCase(); } };
    check(pathKey(data.meta.paths.catalog) === pathKey(p.catalog) && pathKey(data.meta.paths.localization) === pathKey(p.localization), 'GET meta.paths 指向临时仓库');
    check(data.git && data.git.available === true, 'GET git.available = true（临时 Git 仓库）');
    check(data.git.branch === runGitText(repo, ['rev-parse', '--abbrev-ref', 'HEAD']).stdout && data.git.head.hash === head0, 'GET git.branch / HEAD hash 与临时仓库一致');
    check(data.git.head.short === head0.slice(0, 7) && data.git.head.message === 'baseline', 'GET git.head：short hash 与 message 正确');
    check(data.git.baseline && data.git.baseline.catalog && data.git.baseline.config && data.git.baseline.localization, 'GET git.baseline 含三份 HEAD 文件');
    check(!Object.prototype.hasOwnProperty.call(data.git.baseline.localization.entries[0], 'key') && data.git.baseline.config.consumables[0].name === FEVER_OLD_ZH, 'GET git.baseline 为 HEAD 旧 schema/旧用户值（无 key；fever 旧名）');
    let g2 = await getData(server.url);
    check(JSON.stringify(g2.body.catalog) === JSON.stringify(data.catalog) && JSON.stringify(g2.body.localization) === JSON.stringify(data.localization), 'GET 幂等（两次内容一致）');
    const gs = await httpJson(server.url + 'api/git/status');
    check(gs.status === 200 && gs.body.git.available && gs.body.git.head.hash === head0 && gs.body.git.baseline, '/api/git/status 返回分支/HEAD/基线');
    const tm = await httpJson(server.url + 'api/translation-memory');
    check(tm.status === 200 && tm.body.entries.length === 305, '/api/translation-memory 返回 305 条');
    const gm = await httpJson(server.url + 'api/glyph-map');
    check(gm.status === 200 && gm.body.glyphs.length === 48 && gm.body.columns === 8, '/api/glyph-map 返回 48 glyph 映射');
    const health = await httpJson(server.url + 'api/health');
    check(health.status === 200 && health.body.version === 2 && health.body.atlasAvailable === true && health.body.memoryCount === 305 && health.body.builtinItemCount === 48, '/api/health：version 2 / atlasAvailable / memoryCount / builtinItemCount 48');
    // 图集
    const atlasRes = await fetch(server.url + 'api/atlas.png');
    const atlasBuf = Buffer.from(await atlasRes.arrayBuffer());
    check(atlasRes.status === 200 && (atlasRes.headers.get('content-type') || '').includes('image/png'), '/api/atlas.png 返回 200 image/png');
    check(atlasBuf.length === fs.statSync(REAL.atlas).size && atlasBuf.slice(0, 8).toString('hex') === '89504e470d0a1a0a', '/api/atlas.png 字节数与真实 Treasures.png 相同、PNG 签名正确（未复制进工具目录）');
    check(atlasBuf.readUInt32BE(16) === 3072 && atlasBuf.readUInt32BE(20) === 2304, '/api/atlas.png 尺寸 3072×2304（8×6 × 384）');
    const pageRes = await fetch(server.url);
    const pageHtml = await pageRes.text();
    check(pageRes.status === 200 && pageHtml.includes('配表工坊') && pageHtml.includes('git-sidebar') && pageHtml.includes('en-context-menu'), 'GET / 返回含左侧栏/右键菜单的新页面');
    const jsRes = await fetch(server.url + 'editor.js');
    check(jsRes.status === 200 && (await jsRes.text()).includes('syncEnFromMemory'), 'GET /editor.js 可访问新交互');
    check((await httpJson(server.url + 'api/nope')).status === 404, '未知 /api/* 返回 404 JSON');

    // ---- 基线保存（GET → POST）：幂等 ----
    let before = projectHashes(repo);
    let payload = { catalog: { items: data.catalog.items }, config: data.config, localization: data.localization };
    let r = await postPayload(server.url, payload);
    let after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, '基线 POST /api/save 成功', 'status=' + r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(sameHashes(before, after), '无修改回存：三份文件字节不变（幂等）');
    check(JSON.stringify(after) === JSON.stringify({ catalog: ctx.realHashes.catalog, config: ctx.realHashes.config, localization: ctx.realHashes.localization }), '临时仓库保存后的三文件与真实当前三文件逐字节一致（含 CRLF 换行风格）');
    const sum0 = r.body.summary || {};
    check(sum0.items === 48 && sum0.rarities === 4 && sum0.upgrades === 6 && sum0.consumables === 2 && sum0.localizationEntries === N, '保存摘要：48 / 4 / 6 / 2 / ' + N);
    check(sum0.bytes && sum0.totalBytes === sum0.bytes.catalog + sum0.bytes.config + sum0.bytes.localization && sum0.totalBytes > 0, '保存摘要：bytes / totalBytes 正确');
    check(typeof sum0.savedAt === 'string' && !isNaN(new Date(sum0.savedAt).getTime()) && typeof sum0.elapsedMs === 'number', '保存摘要：savedAt 合法时间 + elapsedMs');
    check(r.body.catalog.items[0].nameKey === '复古游戏卡带' && r.body.git && r.body.git.head.hash === head0, '保存响应回读数据 + git 信息（HEAD 未动）');
    check(head() === head0, '单纯保存不产生 Git 提交');

    // ============ A. 物品：改中文（key 不变）、英文、数值 ============
    let st = await freshState();
    Core.setTableEn(st, 'items', 0, 'nameEn', 'Retro Game Cartridge Deluxe');
    Core.setTableZh(st, 'items', 0, 'name', '复古游戏卡带·改');
    st.items[0].basePrice = 4661;
    check(Core.validateWorkspace(st).ok, 'A. 改物品后校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, 'A. 改物品 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    let catDisk = readJson(p.catalog);
    let locDisk = readJson(p.localization);
    let locByKey = {};
    locDisk.entries.forEach(function (e) { locByKey[e.key] = e; });
    check(after.config === before.config, 'A. 改物品不改 game-config.json（字节不变）');
    check(catDisk.items[0].name === '复古游戏卡带·改' && catDisk.items[0].basePrice === 4661 && catDisk.items[0].sub === '#3F6F68' && catDisk.items[0].glyph === 'cassette', 'A. catalog.json 落盘：中文名/价格/大写颜色正确');
    check(Object.keys(catDisk.items[0]).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', 'A. catalog.json 只有 9 个字段（无 key / English 字段）');
    check(!!locByKey['复古游戏卡带'] && locByKey['复古游戏卡带'].zh === '复古游戏卡带·改' && locByKey['复古游戏卡带'].en === 'Retro Game Cartridge Deluxe', 'A. localization：key「复古游戏卡带」固定不变，zh/en 更新为新值');
    check(locDisk.entries.length === N && !locByKey['复古游戏卡带·改'], 'A. 改中文不再重命名 key（不产生新 key，条数不变）');
    let shot = await getData(server.url);
    check(shot.body.catalog.items[0].name === '复古游戏卡带·改' && shot.body.catalog.items[0].nameKey === '复古游戏卡带' && shot.body.catalog.items[0].nameEn === 'Retro Game Cartridge Deluxe', 'A. 重新 GET：中文 nameKey 仍为 复古游戏卡带，nameEn 为 Deluxe');
    check(head() === head0 && changedPathsSinceHead().length >= 1, 'A. 保存不提交：HEAD 未动，工作区有未提交修改');

    // ============ A2. 本地化表改 zh/en → 表格同步（catalog 中文跟着变；key 不变） ============
    st = await freshState();
    Core.setLocZh(st, Core.findLocIndexByKey(st, '蓝釉招财猫'), '蓝釉招财猫·改');
    Core.setLocEn(st, Core.findLocIndexByKey(st, '蓝釉招财猫'), 'Blue-Glaze Lucky Cat Deluxe');
    check(Core.validateWorkspace(st).ok, 'A2. 本地化表改 zh/en 后校验通过');
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200, 'A2. 本地化表改表引用 key 的 zh/en 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(after.config === before.config, 'A2. 仅改本地化/物品：game-config.json 字节不变');
    catDisk = readJson(p.catalog); locDisk = readJson(p.localization); locByKey = {}; locDisk.entries.forEach(function (e) { locByKey[e.key] = e; });
    check(catDisk.items[1].name === '蓝釉招财猫·改' && locByKey['蓝釉招财猫'].zh === '蓝釉招财猫·改' && locByKey['蓝釉招财猫'].en === 'Blue-Glaze Lucky Cat Deluxe', 'A2. catalog 物品中文同步为新 zh（key 仍 蓝釉招财猫），localization 同步');
    shot = await getData(server.url);
    check(shot.body.catalog.items[1].nameKey === '蓝釉招财猫' && shot.body.catalog.items[1].nameEn === 'Blue-Glaze Lucky Cat Deluxe', 'A2. 重新 GET：i302 绑定原 key，English 新值可见');

    // ============ B. 强化：改中文（key 不变）+ 英文 + 数值 ============
    st = await freshState();
    Core.setTableZh(st, 'upgrades', 0, 'name', '巨型钛金爪·改');
    Core.setTableEn(st, 'upgrades', 0, 'nameEn', 'Giant Titanium Claw Mk II');
    st.upgrades[0].step = 0.06; st.upgrades[0].baseCost = 4100; st.upgrades[0].maxLevel = 13; st.upgrades[0].costScale = 1.85;
    check(Core.validateWorkspace(st).ok, 'B. 改强化后校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, 'B. 改强化 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    let cfgDisk = readJson(p.config); locDisk = readJson(p.localization); locByKey = {}; locDisk.entries.forEach(function (e) { locByKey[e.key] = e; });
    check(after.catalog === before.catalog, 'B. 改强化不改 catalog.json（字节不变）');
    check(cfgDisk.upgrades[0].step === 0.06 && cfgDisk.upgrades[0].baseCost === 4100 && cfgDisk.upgrades[0].maxLevel === 13 && cfgDisk.upgrades[0].costScale === 1.85, 'B. game-config 落盘：step/baseCost/maxLevel/costScale 正确');
    check(cfgDisk.upgrades[0].name === '巨型钛金爪·改' && locByKey['巨型钛金爪'].zh === '巨型钛金爪·改' && locByKey['巨型钛金爪'].en === 'Giant Titanium Claw Mk II', 'B. 强化中文改名：key「巨型钛金爪」不变，loc zh/en 更新，game-config name 同步');
    check(Object.keys(cfgDisk.upgrades[0]).join(',') === 'id,name,tag,desc,maxLevel,baseCost,costScale,step', 'B. game-config 强化只有 8 字段（无 key / English）');
    shot = await getData(server.url);
    check(shot.body.config.upgrades[0].step === 0.06 && shot.body.config.upgrades[0].nameKey === '巨型钛金爪' && shot.body.config.upgrades[0].nameEn === 'Giant Titanium Claw Mk II', 'B. 重新 GET 可见新强化数值与 key/英文');

    // ============ C. 道具：改别的道具（fever 用户数据保持不动）；改中文描述/英文/数值 ============
    st = await freshState();
    const oldDescKey = st.consumables[1].descKey;
    Core.setTableZh(st, 'consumables', 1, 'desc', '从上往下升级普通娃\n1-24只，不足24只全升！');
    Core.setTableEn(st, 'consumables', 1, 'descEn', 'Upgrade top normal dolls\n1-24; all if under 24!');
    st.consumables[1].baseCost = 28800;
    check(st.consumables[0].nameKey === FEVER_KEY && Core.getZhForKey(st, FEVER_KEY) === FEVER_KEY && Core.getEnForKey(st, FEVER_KEY) === FEVER_EN, 'C. 操作前：fever_charm 仍绑定 狂热幸运券  / Fever Ticket');
    check(Core.validateWorkspace(st).ok, 'C. 改道具后校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, 'C. 改道具 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(after.catalog === before.catalog, 'C. 改道具不改 catalog.json（字节不变）');
    cfgDisk = readJson(p.config); locDisk = readJson(p.localization); locByKey = {}; locDisk.entries.forEach(function (e) { locByKey[e.key] = e; });
    check(cfgDisk.consumables[1].baseCost === 28800 && cfgDisk.consumables[0].name === FEVER_KEY && cfgDisk.consumables[0].baseCost === 8000, 'C. game-config：gold_bless baseCost=28800；fever_charm 仍 狂热幸运券 / 8000');
    check(locByKey[oldDescKey].zh === '从上往下升级普通娃\n1-24只，不足24只全升！' && locByKey[oldDescKey].en === 'Upgrade top normal dolls\n1-24; all if under 24!', 'C. 道具描述改名：key 仍为旧描述（固定），zh/en 更新，换行保留');
    check(locByKey[FEVER_KEY].zh === FEVER_KEY && locByKey[FEVER_KEY].en === FEVER_EN, 'C. localization 中 狂热幸运券  / Fever Ticket 未被破坏');
    shot = await getData(server.url);
    check(shot.body.config.consumables[1].baseCost === 28800 && shot.body.config.consumables[1].descKey === oldDescKey && shot.body.config.consumables[1].descEn.includes('all if under 24!'), 'C. 重新 GET 可见新道具数值/描述与固定 key');

    // ============ D. 本地化表：纯 UI 词条、新增/删除自定义 ============
    st = await freshState();
    Core.setLocZh(st, Core.findLocIndexByKey(st, '开始游戏'), '开始游戏！');
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Start Game Now');
    Core.setTableEn(st, 'items', 0, 'nameEn', 'Retro Game Cartridge UI'); // 同轮再改一个已保存的英文
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200, 'D1. 改本地化表纯 UI 词条 zh/en 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(after.catalog === before.catalog && after.config === before.config, 'D1. 只改本地化表：catalog/game-config 字节不变');
    locDisk = readJson(p.localization); locByKey = {}; locDisk.entries.forEach(function (e) { locByKey[e.key] = e; });
    check(locByKey['开始游戏'].zh === '开始游戏！' && locByKey['开始游戏'].en === 'Start Game Now' && locByKey['复古游戏卡带'].en === 'Retro Game Cartridge UI', 'D1. localization 落盘：开始游戏！→ Start Game Now；复古游戏卡带 en → UI');
    shot = await getData(server.url);
    check(shot.body.localization.entries.find(function (e) { return e.key === '开始游戏'; }).zh === '开始游戏！' && shot.body.catalog.items[0].nameEn === 'Retro Game Cartridge UI', 'D1. 重新 GET 可见新中文/英文');

    st = await freshState();
    const newIdx = Core.addLocEntry(st);
    check(st.loc[newIdx].key === 'custom_1', 'D2. 新增自定义行：自动生成唯一 key custom_1');
    Core.setLocZh(st, newIdx, '测试自定义词条');
    Core.setLocEn(st, newIdx, 'Custom Test Entry');
    check(Core.validateWorkspace(st).ok, 'D2. 新增自定义词条后校验通过');
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && sameHashes({ catalog: before.catalog, config: before.config, localization: 'x' }, { catalog: after.catalog, config: after.config, localization: 'x' }), 'D2. 新增自定义词条：catalog/config 字节不变，保存成功');
    shot = await getData(server.url);
    check(shot.body.localization.entries.length === N + 1 && shot.body.localization.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '测试自定义词条' && e.en === 'Custom Test Entry'; }), 'D2. 新增自定义词条落盘并可 GET 回读（custom_1，' + (N + 1) + ' 条）');
    check(shot.body.meta.builtinKeys.length === 304 && !shot.body.meta.builtinKeys.includes('custom_1'), 'D2. 自定义 key 不进入 builtinKeys');

    st = await freshState();
    const delIdx = Core.findLocIndexByKey(st, 'custom_1');
    check(Core.canDeleteLocEntry(st, delIdx) === true, 'D3. 未被引用的自定义行可删除');
    Core.deleteLocEntry(st, delIdx);
    check(Core.validateWorkspace(st).ok, 'D3. 删除自定义行后校验通过');
    r = await postPayload(server.url, Core.buildPayload(st));
    shot = await getData(server.url);
    check(r.status === 200 && shot.body.localization.entries.length === N && !shot.body.localization.entries.some(function (e) { return e.key === 'custom_1'; }), 'D3. 删除自定义行落盘并可 GET 回读（回到 ' + N + ' 条）');

    // ============ E. 原始文件形状（无 *Key / *En）→ 按 zh 匹配 key ============
    before = projectHashes(repo);
    const rawPayload = { catalog: readJson(p.catalog), config: readJson(p.config), localization: readJson(p.localization) };
    check(!('nameKey' in rawPayload.catalog.items[0]) && !('nameEn' in rawPayload.catalog.items[0]), 'E. 原始文件形状 payload 不含 *Key / *En');
    r = await postPayload(server.url, rawPayload);
    after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, 'E. 省略 *Key / *En 的 payload 按 zh 匹配绑定并通过校验', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(sameHashes(before, after), 'E. 原始形状 payload 回存后内容不变（规范格式，字节一致）');
    check(r.body.catalog.items[0].nameKey === '复古游戏卡带' && r.body.catalog.items[1].nameKey === '蓝釉招财猫', 'E. 服务端按 zh 匹配回稳定 key');

    // ============ F. GET → POST 幂等 ============
    before = projectHashes(repo);
    shot = await getData(server.url);
    r = await postPayload(server.url, { catalog: { items: shot.body.catalog.items }, config: shot.body.config, localization: shot.body.localization });
    after = projectHashes(repo);
    check(r.status === 200 && sameHashes(before, after), 'F. GET → POST 幂等（字节不变）');

    // ============ G. 提交（POST /api/commit） ============
    const preCommitHead = head();
    const statusBefore = runGitText(repo, ['status', '--porcelain']).stdout;
    check(statusBefore.indexOf('A  unrelated-staged.txt') >= 0 && statusBefore.indexOf('?? untracked.txt') >= 0, 'G0. 提交前：无关文件 unrelated-staged.txt 已暂存、untracked.txt 未跟踪');
    check(changedPathsSinceHead().sort().join(',') === DATA_RELS.slice().sort().join(','), 'G0. 提交前：三份数据文件相对 HEAD 均有变更', changedPathsSinceHead().join(','));
    const preHashes = projectHashes(repo);
    let rc = await postCommit(server.url, { message: '   ' });
    check(rc.status === 400 && rc.body && rc.body.ok === false && /提交说明不能为空/.test(rc.body.error), 'G1. 空消息提交 → 400 明确报错');
    rc = await postCommit(server.url, { message: 'x'.repeat(201) });
    check(rc.status === 400 && /提交说明过长/.test(rc.body.error || ''), 'G2. 超长（201 字）提交说明 → 400');
    let stBad = await freshState();
    stBad.upgrades[0].step = 0;
    rc = await postCommit(server.url, { message: 'should fail', workspace: Core.buildPayload(stBad) });
    check(rc.status === 400 && Array.isArray(rc.body.errors) && rc.body.errors.some(function (e) { return /step/.test(e.message); }), 'G3. 校验失败的 workspace 提交 → 400 错误列表');
    check(head() === preCommitHead && sameHashes(preHashes, projectHashes(repo)), 'G3. 校验失败不写盘、不提交（HEAD 与三文件哈希不变）');
    check(runGitText(repo, ['status', '--porcelain']).stdout === statusBefore, 'G3. 校验失败后 git 工作区/暂存状态不变');

    st = await freshState();
    const commitMessage = '配表更新 2026-12-26 15:30 · verify HTTP commit';
    rc = await postCommit(server.url, { message: commitMessage, workspace: Core.buildPayload(st) });
    const commitBody = rc.body || {};
    check(rc.status === 200 && commitBody.ok === true && commitBody.commit, 'G4. POST /api/commit 成功（带 workspace）', rc.status + ' ' + JSON.stringify(commitBody.error || commitBody.errors || '').slice(0, 300));
    const newHead = head();
    const c = commitBody.commit || {};
    check(newHead !== preCommitHead && c.hash === newHead && c.short === newHead.slice(0, 7), 'G4. HEAD 前进，commit.hash/short 与新 HEAD 一致');
    check(c.message === commitMessage && c.pushed === false && JSON.stringify(c.files.slice().sort()) === JSON.stringify(DATA_RELS.slice().sort()), 'G4. commit.message 正确、files=三份数据、pushed=false');
    const showOut = runGitText(repo, ['show', '--name-only', '--format=%s', 'HEAD']).stdout;
    const showLines = showOut.split(/\r?\n/).filter(Boolean);
    check(showLines[0] === commitMessage, 'G4. git log HEAD 提交说明正确（' + showLines[0] + '）');
    check(JSON.stringify(showLines.slice(1).sort()) === JSON.stringify(DATA_RELS.slice().sort()), 'G4. 提交只包含三份配表数据文件（git show --name-only）', JSON.stringify(showLines.slice(1)));
    const statusAfter = runGitText(repo, ['status', '--porcelain']).stdout;
    const statusLines = statusAfter.split(/\r?\n/).filter(Boolean);
    check(statusLines.some(function (l) { return l === 'A  unrelated-staged.txt'; }), 'G4. 无关已暂存文件仍处于暂存状态（A  unrelated-staged.txt）', JSON.stringify(statusLines));
    check(statusLines.some(function (l) { return l === '?? untracked.txt'; }), 'G4. 无关未跟踪文件仍未跟踪（?? untracked.txt）');
    const staged = runGitText(repo, ['diff', '--cached', '--name-only']).stdout.split(/\r?\n/).filter(Boolean);
    check(JSON.stringify(staged) === JSON.stringify(['unrelated-staged.txt']), 'G4. 暂存区仅剩 unrelated-staged.txt（三数据文件已提交）', JSON.stringify(staged));
    const showUnrelated = runGitText(repo, ['cat-file', '-e', 'HEAD:unrelated-staged.txt']);
    check(showUnrelated.code !== 0, 'G4. unrelated-staged.txt 未被带进提交（HEAD 中不存在）');
    check(statusLines.every(function (l) { return !/^.. (Assets\/Resources\/Catalog\/catalog\.json|Assets\/Resources\/Config\/game-config\.json|Assets\/Resources\/Config\/localization\.json)$/.test(l); }), 'G4. 三份数据文件提交后工作区干净');
    const catHeadNow = execFileSync('git', ['-C', repo, 'show', 'HEAD:' + DATA_RELS[0]]);
    check(catHeadNow.equals(fs.readFileSync(p.catalog)) && execFileSync('git', ['-C', repo, 'show', 'HEAD:' + DATA_RELS[2]]).equals(fs.readFileSync(p.localization)), 'G4. HEAD 中 catalog/localization 与磁盘当前内容一致');
    check(commitBody.git && commitBody.git.available && commitBody.git.head.hash === newHead && commitBody.git.head.short === newHead.slice(0, 7), 'G4. 响应 git 信息已刷新到新 HEAD');
    check(commitBody.git.baseline && commitBody.git.baseline.localization.entries[0].key === '亿万娃娃屋', 'G4. 响应基线刷新为新 schema HEAD（含 key）');
    check(commitBody.summary && commitBody.summary.items === 48 && commitBody.summary.localizationEntries === N, 'G4. 响应 summary 含条目数/字节/时间');
    shot = await getData(server.url);
    check(shot.body.git.head.hash === newHead && shot.body.git.baseline.catalog.items[0].name === '复古游戏卡带·改', 'G4. 提交后重新 GET：git 基线/HEAD 为新提交内容');
    const stAfterCommit = Core.hydrateWorkspace(shot.body);
    const diffAfter = Core.computeDiff(stAfterCommit, shot.body.git);
    check(diffAfter.count === 0 && diffAfter.available === true, 'G4. 提交后相对 HEAD 的逐格 diff = 0（高亮/侧栏清空依据）');
    // 无变更提交 → 409
    rc = await postCommit(server.url, { message: '再次提交但无变更' });
    check(rc.status === 409 && rc.body && rc.body.ok === false && /没有可提交的配表变更/.test(rc.body.error || '') && head() === newHead, 'G5. 无数据变更提交 → 409，HEAD 不变');
    // 先保存再提交（无 workspace）→ 成功；只改 localization，提交只含该文件
    st = await freshState();
    Core.setLocEn(st, Core.findLocIndexByKey(st, '设置'), 'Settings!');
    const rs6 = await postPayload(server.url, Core.buildPayload(st));
    check(rs6.status === 200, 'G6. 仅本地化改动经 /api/save 保存成功');
    rc = await postCommit(server.url, { message: '配表更新 2026-12-26 15:35 · 仅提交已保存修改' });
    check(rc.status === 200 && rc.body.ok === true && rc.body.saved === false, 'G6. 无 workspace 提交（先保存后 commit）成功，saved=false');
    const showOut2 = runGitText(repo, ['show', '--name-only', '--format=', 'HEAD']).stdout.split(/\r?\n/).filter(Boolean);
    check(JSON.stringify(showOut2) === JSON.stringify([DATA_RELS[2]]), 'G6. 只改了 localization → 提交只包含该文件（仍只允许三数据路径）', JSON.stringify(showOut2));
    check(runGitText(repo, ['diff', '--cached', '--name-only']).stdout === 'unrelated-staged.txt', 'G6. 第二次提交后 unrelated-staged.txt 仍在暂存区');
    const headAfterSecond = head();

    // ============ H. 错误输入：400 且绝不写盘、不提交 ============
    async function expect400(name, mutate, wantSubstr) {
      const hBefore = projectHashes(repo);
      const hHead = head();
      const baseState = await freshState();
      const basePayload = Core.buildPayload(baseState);
      mutate(basePayload, baseState);
      const rr = await postPayload(server.url, basePayload);
      const hAfter = projectHashes(repo);
      const errs = (rr.body && Array.isArray(rr.body.errors)) ? rr.body.errors : [];
      const msgs = errs.map(function (e) { return e && e.message ? e.message : String(e); }).join('\n') + '\n' + ((rr.body && rr.body.error) || '');
      const unchanged = sameHashes(hBefore, hAfter) && head() === hHead;
      check(rr.status === 400 && rr.body && rr.body.ok === false && errs.length > 0 && unchanged && msgs.includes(wantSubstr), name,
        'status=' + rr.status + ' unchanged=' + unchanged + ' msgs=' + JSON.stringify(msgs.slice(0, 260)));
    }
    function locEntry(pl, key) { return pl.localization.entries.find(function (e) { return e.key === key; }); }

    await expect400('H1. 物品 0 条 → 400 不写盘（1–200 条）', function (pl) { pl.catalog.items = []; }, '物品表必须为 1–200 条，当前 0 条');
    await expect400('H1b. 删除内置物品 i301 → 400（内置 48 个 id 不可删）', function (pl) { pl.catalog.items.splice(0, 1); }, '内置物品不可删除：缺少 id=i301');
    await expect400('H2. 物品星级 9 → 400', function (pl) { pl.catalog.items[0].rarity = 9; }, '星级必须为 3–6 的整数');
    await expect400('H3. 物品价格带重叠 → 400', function (pl) { pl.catalog.items[0].basePrice = 25250; }, '价格带重叠');
    await expect400('H4. 星级表 accent 非法 → 400', function (pl) { pl.config.rarities[0].accent = 'red'; }, 'accent 必须为 #RRGGBB 颜色');
    await expect400('H5. 物品 glyph 为空 → 400', function (pl) { pl.catalog.items[0].glyph = ''; }, 'glyph 不能为空');
    await expect400('H6. 物品中文名（loc zh）为空 → 400', function (pl) { locEntry(pl, pl.catalog.items[0].nameKey).zh = '   '; }, '中文文本不能为空');
    await expect400('H7. 物品 English name 为空 → 400', function (pl) { locEntry(pl, pl.catalog.items[0].nameKey).en = ''; }, 'English 不能为空');
    await expect400('H8. 物品绑定 key 不存在 → 400', function (pl) { pl.catalog.items[0].nameKey = '不存在key'; }, '不存在');
    await expect400('H9. 物品中文与绑定 loc 不一致 → 中文冲突', function (pl) { pl.catalog.items[0].name = '不一致中文'; }, '中文冲突');
    await expect400('H10. 物品 English 与绑定 loc 不一致 → 英文冲突', function (pl) { pl.catalog.items[0].nameEn = 'WRONG EN'; }, '英文冲突');
    await expect400('H11. 无 key 且中文不匹配 → 未绑定', function (pl) { delete pl.catalog.items[0].nameKey; pl.catalog.items[0].name = '不存在中文'; }, '未绑定本地化词条');
    await expect400('H12. 强化 step=0 → 400', function (pl) { pl.config.upgrades[0].step = 0; }, 'step 必须大于 0 且不超过 1');
    await expect400('H13. 强化新增 id → 400', function (pl) { pl.config.upgrades[0].id = 'other'; }, '不可新增 id');
    await expect400('H14. 强化缺 id → 400', function (pl) { pl.config.upgrades[0].id = 'other'; }, '强化表缺少 id：clawSize');
    await expect400('H15. 道具 baseCost=0 → 400', function (pl) { pl.config.consumables[0].baseCost = 0; }, 'baseCost 必须为正整数');
    await expect400('H16. 道具少一条 → 400', function (pl) { pl.config.consumables.pop(); }, '道具表必须恰好 2 条');
    await expect400('H17. 本地化 key 重复 → 400', function (pl) { pl.localization.entries.push({ key: '开始游戏', zh: '唯一新中文A', en: 'X' }); }, 'key 重复');
    await expect400('H18. 本地化 key 为空 → 400', function (pl) { pl.localization.entries.push({ key: '', zh: '唯一新中文B', en: 'X' }); }, 'key 不能为空');
    await expect400('H19. 本地化 zh 重复 → 400', function (pl) { pl.localization.entries.push({ key: 'custom_99', zh: locEntry(pl, '开始游戏').zh, en: 'X' }); }, '中文文本重复');
    await expect400('H20. 本地化 en 为空 → 400', function (pl) { locEntry(pl, '设置').en = '   '; }, 'English 不能为空');
    await expect400('H21. 删除纯 UI 内置 key → 400', function (pl) {
      const i = pl.localization.entries.findIndex(function (e) { return e.key === '开始游戏'; });
      pl.localization.entries.splice(i, 1);
    }, '内置词条不可删除');
    await expect400('H22. 删除被表引用的内置 key → 400', function (pl) {
      const i = pl.localization.entries.findIndex(function (e) { return e.key === pl.catalog.items[2].nameKey; });
      pl.localization.entries.splice(i, 1);
    }, '内置词条不可删除');
    await expect400('H23. 同一中文两条 zh（不同 en）→ 400', function (pl) {
      pl.localization.entries.push({ key: 'custom_99', zh: locEntry(pl, '巨型钛金爪').zh, en: 'Other English' });
    }, '中文文本重复');
    await expect400('H24. 星级表少一行 → 400', function (pl) { pl.config.rarities.pop(); }, '星级表必须恰好 4 条');
    await expect400('H25. 星级 rarity=9 → 400', function (pl) { pl.config.rarities[0].rarity = 9; }, 'rarity 必须为 3–6 的整数');
    await expect400('H26. 星级 rarity 重复 → 400', function (pl) { pl.config.rarities[1].rarity = 3; }, '星级表 rarity 重复：3');
    await expect400('H27. 星级缺少 rarity 4 → 400', function (pl) { pl.config.rarities[1].rarity = 5; }, '星级表缺少 rarity：4');
    await expect400('H28. 星级 sub 非法 → 400', function (pl) { pl.config.rarities[0].sub = '#12345'; }, 'sub 必须为 #RRGGBB 颜色');
    await expect400('H29. 星级 baseWeight=0 → 400', function (pl) { pl.config.rarities[0].baseWeight = 0; }, 'baseWeight 必须为大于 0 的有限数');
    await expect400('H30. 星级 baseWeight 非数字 → 400', function (pl) { pl.config.rarities[0].baseWeight = 'abc'; }, 'baseWeight 必须为大于 0 的有限数');
    await expect400('H31. 星级 priceWeightExponent=3 → 400', function (pl) { pl.config.rarities[0].priceWeightExponent = 3; }, 'priceWeightExponent 必须为 0–2 之间的有限数');
    await expect400('H32. 星级 priceWeightExponent=-0.1 → 400', function (pl) { pl.config.rarities[1].priceWeightExponent = -0.1; }, 'priceWeightExponent 必须为 0–2 之间的有限数');
    await expect400('H33. 星级 accent 为空 → 400', function (pl) { pl.config.rarities[0].accent = ''; }, 'accent 必须为 #RRGGBB 颜色');

    // 畸形请求
    before = projectHashes(repo);
    let res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"catalog":' });
    check(res.status === 400, '畸形 JSON 请求返回 400', 'status=' + res.status);
    res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'text/plain' }, body: '{}' });
    check(res.status === 415, '错误 Content-Type 返回 415', 'status=' + res.status);
    res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '' });
    check(res.status === 400, '空 body 返回 400', 'status=' + res.status);
    res = await fetch(server.url + 'api/save', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '[]' });
    check(res.status === 400, '非对象 JSON 返回 400', 'status=' + res.status);
    res = await fetch(server.url + 'api/commit', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"message":' });
    check(res.status === 400, 'commit 畸形 JSON 返回 400', 'status=' + res.status);
    after = projectHashes(repo);
    check(sameHashes(before, after) && head() === headAfterSecond, '畸形/非法请求均未写盘、未提交');
    shot = await getData(server.url);
    check(shot.status === 200 && shot.body.ok === true, '错误请求后 GET 仍正常（文件未被破坏）');
    before = projectHashes(repo);
    r = await postPayload(server.url, { catalog: { items: shot.body.catalog.items }, config: shot.body.config, localization: shot.body.localization });
    after = projectHashes(repo);
    check(r.status === 200 && sameHashes(before, after), '错误请求后正常保存仍可用（GET→POST 幂等）');

    // ============ R. 星级表：保存 / 重载 / 派生 accent-sub / 异星不变 ============
    st = await freshState();
    st.rarities[0].accent = '#aa11bb';
    st.rarities[0].baseWeight = 80;
    st.rarities[0].priceWeightExponent = 0.7;
    check(Core.validateWorkspace(st).ok, 'R. 改星级表（3★ accent 小写 / baseWeight 80 / 指数 0.7）后校验通过', JSON.stringify(Core.validateWorkspace(st).errors.slice(0, 3)));
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, 'R. 星级表 POST 保存成功', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    cfgDisk = readJson(p.config); catDisk = readJson(p.catalog);
    check(Object.keys(cfgDisk).join(',') === 'rarities,upgrades,consumables' && cfgDisk.rarities.length === 4, 'R. game-config 落盘顶层顺序 rarities,upgrades,consumables');
    check(cfgDisk.rarities[0].accent === '#AA11BB' && cfgDisk.rarities[0].sub === '#3F6F68' && cfgDisk.rarities[0].baseWeight === 80 && cfgDisk.rarities[0].priceWeightExponent === 0.7, 'R. game-config.rarities[0] 落盘：accent 大写 #AA11BB / sub 不变 / baseWeight 80 / 指数 0.7', JSON.stringify(cfgDisk.rarities[0]));
    check(catDisk.items.filter(function (it) { return it.rarity === 3; }).length === 12 && catDisk.items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#AA11BB' && it.sub === '#3F6F68'; }), 'R. catalog.json：全部 12 件 3★ accent=#AA11BB / sub=#3F6F68（随星级表同步）');
    check(catDisk.items.filter(function (it) { return it.rarity !== 3; }).every(function (it) { var e = EXPECTED_RARITIES[it.rarity - 3]; return it.accent === e.accent && it.sub === e.sub; }), 'R. catalog.json：4★/5★/6★ accent/sub 不变');
    check(after.localization === before.localization && after.config !== before.config && after.catalog !== before.catalog, 'R. 改星级表只写 config + catalog，localization 字节不变');
    check(Object.keys(catDisk.items[0]).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', 'R. 派生 accent/sub 写回后 catalog 仍 9 字段');
    check(hashFile(p.config) === after.config && head() !== head0, 'R. 保存不提交（HEAD 未动；工作区有未提交修改）');
    shot = await getData(server.url);
    const stAfterR = Core.hydrateWorkspace(shot.body);
    check(shot.body.config.rarities[0].accent === '#AA11BB' && shot.body.config.rarities[0].baseWeight === 80 && shot.body.config.rarities[0].priceWeightExponent === 0.7, 'R. 重新 GET 星级表保留新值（accent/baseWeight/指数）');
    check(Core.probabilityModel(stAfterR).rarities[3].probability === 80 / (80 + 25 + 9 + 2) && Core.itemColors(stAfterR, 3).accent === '#AA11BB', 'R. 重新 GET 后基础概率与 itemColors 按新星级表计算');
    // 恢复默认星级表，后续新增物品测试用默认派生色
    stAfterR.rarities[0].accent = '#6FA8A0'; stAfterR.rarities[0].baseWeight = 64; stAfterR.rarities[0].priceWeightExponent = 0.5;
    r = await postPayload(server.url, Core.buildPayload(stAfterR));
    check(r.status === 200 && r.body.ok === true && readJson(p.config).rarities[0].priceWeightExponent === 0.5, 'R. 星级表恢复默认值保存成功');
    catDisk = readJson(p.catalog);
    check(catDisk.items[0].accent === '#6FA8A0' && catDisk.items.every(function (it) { return it.accent === EXPECTED_RARITIES[it.rarity - 3].accent; }), 'R. 恢复默认 accent 后 catalog 3★ accent 全部回到 #6FA8A0');

    // ============ I. 物品新增 / 保存 / 重载 / 删除自定义 / 内置不可删 ============
    st = await freshState();
    check(Core.canDeleteItem(st, 0) === false && Core.canDeleteItem(st, 47) === false, 'I. 内置 48 个物品在 HTTP 状态中不可删');
    const addIdx = Core.addItem(st);
    check(addIdx === 48 && st.items[48].id === 'i313' && st.items[48].basePrice === 10205, 'I. 新增物品：第 49 行 i313 / 3★ / basePrice 10205');
    check(st.loc.length === N + 3 && Core.locStats(st).total === 307 && Core.locStats(st).bound === 162 && Core.locStats(st).generic === 145, 'I. 新增后 localization 307 / 表内绑定 162 / 通用 145');
    check(Core.validateWorkspace(st).ok, 'I. 新增物品后 validateWorkspace 通过（1–200 条）');
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && r.body.ok === true && r.body.summary.items === 49 && r.body.summary.localizationEntries === 307 && r.body.summary.rarities === 4, 'I. 新增物品 POST 保存成功：摘要 物品 49 / 本地化 307 / 星级 4', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(after.config === before.config && after.catalog !== before.catalog && after.localization !== before.localization, 'I. 新增物品只写 catalog + localization，game-config 字节不变');
    catDisk = readJson(p.catalog); locDisk = readJson(p.localization);
    const newDisk = catDisk.items[48] || {};
    check(catDisk.items.length === 49 && newDisk.id === 'i313' && newDisk.rarity === 3 && newDisk.basePrice === 10205 && newDisk.glyph === 'cassette', 'I. catalog.json 落盘 49 条：新增项 i313 / 3★ / basePrice 10205 / glyph cassette');
    check(newDisk.name === '新物品 1' && newDisk.category === '新类别 1' && newDisk.desc === '新物品 1 的占位描述。', 'I. catalog.json 新增项中文取绑定本地化默认值（新物品 1 / 新类别 1 / 描述占位）');
    check(newDisk.accent === '#6FA8A0' && newDisk.sub === '#3F6F68' && Object.keys(newDisk).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', 'I. catalog.json 新增项 accent/sub 由星级表派生（大写）且仍为 9 字段', JSON.stringify(newDisk));
    check(locDisk.entries.length === 307 && locDisk.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '新物品 1' && e.en === 'New Item 1'; }) &&
      locDisk.entries.some(function (e) { return e.key === 'custom_2' && e.zh === '新类别 1' && e.en === 'New Category 1'; }) &&
      locDisk.entries.some(function (e) { return e.key === 'custom_3' && e.zh === '新物品 1 的占位描述。' && e.en === 'Placeholder description for New Item 1.'; }), 'I. localization.json 落盘 307 条：新增 custom_1/2/3（zh 全局唯一 / en 非空）');
    check(new Set(locDisk.entries.map(function (e) { return e.zh; })).size === 307 && new Set(locDisk.entries.map(function (e) { return e.key; })).size === 307, 'I. 落盘 localization 307 条 key / zh 均唯一');
    shot = await getData(server.url);
    let stNew = Core.hydrateWorkspace(shot.body);
    check(shot.body.catalog.items.length === 49 && shot.body.localization.entries.length === 307 && Core.validateWorkspace(stNew).ok, 'I. 重新 GET：49 件 / 307 词条 / 校验通过');
    check(Core.canDeleteItem(stNew, 48) === true && Core.canDeleteItem(stNew, 0) === false && Core.locStats(stNew).bound === 162 && Core.locStats(stNew).generic === 145, 'I. 重新 GET 后新增物仍可删（内置不可删）、绑定 162 / 通用 145');
    check(Core.probabilityModel(stNew).rarities[3].count === 13 && Core.probabilityModel(stNew).items[48].valid && Core.formatProbability(Core.probabilityModel(stNew).items[48].probability) !== '—', 'I. 重新 GET：3★ 件数 13、新增物基础概率有效');
    // 编辑新增物：改中文 / 英文 / 价格 / glyph
    Core.setTableZh(stNew, 'items', 48, 'name', '新物品 1·改');
    Core.setTableEn(stNew, 'items', 48, 'nameEn', 'New Item One Custom');
    stNew.items[48].basePrice = 10400;
    stNew.items[48].glyph = 'cat';
    check(Core.validateWorkspace(stNew).ok, 'I. 编辑新增物（中文名 / 英文名 / basePrice / glyph）后校验通过');
    r = await postPayload(server.url, Core.buildPayload(stNew));
    check(r.status === 200 && r.body.ok === true, 'I. 编辑新增物后保存成功');
    catDisk = readJson(p.catalog); locDisk = readJson(p.localization);
    check(catDisk.items[48].name === '新物品 1·改' && catDisk.items[48].basePrice === 10400 && catDisk.items[48].glyph === 'cat' && locDisk.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '新物品 1·改' && e.en === 'New Item One Custom'; }), 'I. 编辑新增物落盘：catalog 新名/新价/cat；custom_1 zh/en 同步');
    // 尝试删除内置 → 400 不写盘
    before = projectHashes(repo);
    let plBadDel = Core.buildPayload(stNew);
    plBadDel.catalog.items.splice(0, 1);
    r = await postPayload(server.url, plBadDel);
    check(r.status === 400 && Array.isArray(r.body.errors) && r.body.errors.some(function (e) { return String(e.message).includes('内置物品不可删除：缺少 id=i301'); }) && sameHashes(before, projectHashes(repo)), 'I. 删除内置 i301 的 payload → 400「内置物品不可删除」，不写盘');
    // 重载 → 删除自定义 → 回 48 / 304
    shot = await getData(server.url);
    stNew = Core.hydrateWorkspace(shot.body);
    check(stNew.items.length === 49 && Core.canDeleteItem(stNew, 48) === true && Core.deleteItem(stNew, 48) === true, 'I. 重载后新增物仍可删除（deleteItem 成功）');
    check(stNew.items.length === 48 && stNew.loc.length === 304 && !stNew.loc.some(function (e) { return e.key === 'custom_1' || e.key === 'custom_2' || e.key === 'custom_3'; }), 'I. 删除自定义物品：物品 49→48，localization 307→304（清理独占 3 条）');
    check(Core.validateWorkspace(stNew).ok && Core.locStats(stNew).bound === 159 && Core.locStats(stNew).generic === 145, 'I. 删除自定义物品后校验通过、绑定 159 / 通用 145');
    r = await postPayload(server.url, Core.buildPayload(stNew));
    shot = await getData(server.url);
    catDisk = readJson(p.catalog); locDisk = readJson(p.localization);
    check(r.status === 200 && r.body.ok === true && catDisk.items.length === 48 && locDisk.entries.length === 304 && shot.body.catalog.items.length === 48 && shot.body.localization.entries.length === 304, 'I. 删除后保存成功：catalog 回 48 条 / localization 回 304 条，GET 回读一致');
    check(!locDisk.entries.some(function (e) { return e.key === 'custom_1' || e.key === 'custom_2' || e.key === 'custom_3'; }), 'I. 删除自定义物品后其独占 3 条自定义本地化词条已从落盘 localization 清理');
  } finally {
    await stopServer(server);
  }

  // ---- 无 Git 降级（非仓库临时目录） ----
  const plain = makeTempProject(tmpBase, 'no-git-project');
  let s2 = null;
  try {
    s2 = await startServer(plain);
    const g1 = await getData(s2.url);
    check(g1.status === 200 && g1.body.ok === true && g1.body.catalog.items.length === 48 && g1.body.config.rarities.length === 4 && g1.body.meta.builtinItemIds.length === 48, '无 Git 目录：GET /api/data 仍正常（48 件 / rarities 4 / 内置物品 id 48）');
    check(g1.body.git && g1.body.git.available === false && g1.body.git.baseline === null && !!g1.body.git.reason, '无 Git 目录：git.available=false / baseline=null / reason 非空');
    const gs2 = await httpJson(s2.url + 'api/git/status');
    check(gs2.status === 200 && gs2.body.git.available === false, '无 Git 目录：/api/git/status 返回 200 + available=false（不崩溃）');
    const rc2 = await postCommit(s2.url, { message: 'no git' });
    check(rc2.status === 409 && rc2.body.ok === false && /无法提交/.test(rc2.body.error || ''), '无 Git 目录：提交 → 409 明确报错');
    let p2 = { catalog: { items: g1.body.catalog.items }, config: g1.body.config, localization: g1.body.localization };
    p2.config.upgrades[0].step = 0.055;
    p2.config.rarities[0].accent = '#123456';
    p2.config.rarities[0].baseWeight = 70;
    const rs2 = await postPayload(s2.url, p2);
    const plainCfg = readJson(projectPaths(plain).config);
    check(rs2.status === 200 && rs2.body.ok === true && plainCfg.upgrades[0].step === 0.055 && plainCfg.rarities[0].accent === '#123456' && plainCfg.rarities[0].baseWeight === 70, '无 Git 目录：保存仍可用（提交禁用但不影响保存）；rarities 修改照常落盘（accent #123456 / baseWeight 70）');
    const g2NoGit = await getData(s2.url);
    check(g2NoGit.body.config.rarities[0].accent === '#123456' && g2NoGit.body.config.rarities[0].baseWeight === 70 && g2NoGit.body.catalog.items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#123456'; }), '无 Git 目录：重新 GET 星级表新值保留，3★ catalog accent 全部派生为 #123456');
  } finally {
    await stopServer(s2);
  }

  // ---- HEAD 缺少数据文件降级 ----
  const partial = path.join(tmpBase, 'partial-head-repo');
  fs.mkdirSync(path.join(partial, 'Assets/Resources/Config'), { recursive: true });
  fs.mkdirSync(path.join(partial, 'Assets/Resources/Catalog'), { recursive: true });
  fs.copyFileSync(REAL.catalog, path.join(partial, DATA_RELS[0]));
  fs.copyFileSync(REAL.config, path.join(partial, DATA_RELS[1]));
  fs.copyFileSync(REAL.localization, path.join(partial, DATA_RELS[2]));
  runGitText(partial, ['init', '-q']); runGitText(partial, ['config', 'user.name', 'T']); runGitText(partial, ['config', 'user.email', 't@e.invalid']); runGitText(partial, ['config', 'core.autocrlf', 'false']);
  runGitText(partial, ['add', '--', DATA_RELS[0]]);
  runGitText(partial, ['commit', '-qm', 'only catalog']);
  let s3 = null;
  try {
    s3 = await startServer(partial);
    const g3 = await getData(s3.url);
    check(g3.status === 200 && g3.body.ok === true && g3.body.git.available === false && /HEAD 中缺少/.test(g3.body.git.reason || ''), 'HEAD 缺少数据文件：降级为 available=false + 明确 reason（不崩溃）');
    const rc3 = await postCommit(s3.url, { message: 'partial' });
    check(rc3.status === 409 && rc3.body.ok === false, 'HEAD 缺少数据文件：提交 → 409 禁用');
  } finally {
    await stopServer(s3);
  }
  notes.push('HTTP 验证临时仓库：' + repo + '（如 --keep-temp 保留）');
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
  for (const c of candidates) { try { return require(c); } catch (e) { /* next */ } }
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
  section('5. 无头浏览器冒烟：本地化页仅显示通用词条（145 可见 / 159 隐藏）/ 单一入口 / 共享 key / glyph / 同步 / 侧栏 / 提交 / 错误跳转');
  if (NO_BROWSER) { skip('无头浏览器冒烟', '命令行指定 --no-browser'); return; }
  const puppeteer = loadPuppeteer();
  if (!puppeteer) { skip('无头浏览器冒烟', '找不到 puppeteer（可设置 PUPPETEER_MODULE；或只跑静态+HTTP 验证）'); return; }
  const chromePath = findChrome();
  if (!chromePath) { skip('无头浏览器冒烟', '找不到 Chrome/Edge（可设置 CHROME_PATH）'); return; }

  const N = ctx.N;
  const realState = Core.hydrateRaw(clone(ctx.cat), clone(ctx.cfg), clone(ctx.loc), ctx.man.keys, null, ctx.mem, clone(ctx.itemMan.ids));
  const stats0 = Core.locStats(realState);
  const G = stats0.generic; // 145
  const B = stats0.bound;   // 159
  const genericKeys = stats0.visibleIndexes.map(function (i) { return ctx.loc.entries[i].key; });
  const hiddenKeys = ['复古游戏卡带', '巨型钛金爪', FEVER_KEY, '潮流手办', ctx.cat.items[0].desc];
  if (G !== 145 || B !== 159) throw new Error('测试前置期望不符：generic=' + G + ' bound=' + B + '（期望 145 / 159）');
  const repo = makeTempGitRepo(tmpBase, 'browser-repo');
  const p = projectPaths(repo);
  let server = null;
  let browser = null;
  try {
    server = await startServer(repo);
    browser = await puppeteer.launch({ executablePath: chromePath, headless: true, args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage', '--window-size=1600,1000'] });
    const page = await browser.newPage();
    await page.setViewport({ width: 1600, height: 1000 });
    const pageErrors = [];
    const dialogMessages = [];
    page.on('pageerror', function (e) { pageErrors.push('pageerror: ' + String(e && e.message ? e.message : e)); });
    page.on('console', function (msg) { if (msg.type() === 'error') pageErrors.push('console: ' + msg.text()); });
    page.on('requestfailed', function (req) { pageErrors.push('requestfailed: ' + req.url() + ' ' + (req.failure() ? req.failure().errorText : '')); });
    page.on('dialog', async function (dialog) { dialogMessages.push(dialog.message()); try { await dialog.accept(); } catch (e) { /* ignore */ } });

    const evalText = async function (selector) { return page.$eval(selector, function (el) { return el.textContent.trim(); }); };
    const count = async function (selector) { return page.$$eval(selector, function (els) { return els.length; }); };
    const setVal = async function (selector, value, events) {
      await page.$eval(selector, function (el, v, evs) {
        el.focus(); el.value = v;
        for (const type of evs) el.dispatchEvent(new Event(type, { bubbles: true }));
      }, value, events || ['input']);
      await sleep(170);
    };
    const clickTab = async function (tab, rows) {
      await page.click('#tab-' + tab);
      await page.waitForFunction(function (expected) {
        return document.querySelectorAll('#table-host tbody tr').length === expected;
      }, { timeout: 8000 }, rows);
      await sleep(150);
    };
    const waitState = async function (fn, arg) {
      await page.waitForFunction(fn, { timeout: 15000 }, arg);
      await sleep(150);
    };
    const stateInfo = async function () {
      return page.evaluate(function () {
        const s = window.__configEditor.getState();
        const d = window.__configEditor.getDiff();
        const ls = window.ConfigCore.locStats(s);
        return { count: d.count, locLen: s.loc.length, total: ls.total, bound: ls.bound, generic: ls.generic, dirty: window.__configEditor.isDirty(), valOk: window.__configEditor.getValidation().ok, git: window.__configEditor.getGit() };
      });
    };
    const renderedLocKeys = async function () { return page.$$eval('#table-host input.loc-key-input', function (els) { return els.map(function (e) { return e.value; }); }); };
    const locRowCount = async function () { return page.$$eval('#table-host tr[data-loc-row]', function (els) { return els.length; }); };
    const activeInfo = async function () {
      return page.evaluate(function () {
        const a = document.activeElement;
        if (!a || !a.dataset) return null;
        return { tag: a.tagName, table: a.dataset.table || null, index: a.dataset.index || null, field: a.dataset.field || null, flash: a.classList.contains('flash-target') };
      });
    };
    const shots = [];
    const snap = async function (name) {
      fs.mkdirSync(EVIDENCE_DIR, { recursive: true });
      const file = path.join(EVIDENCE_DIR, name);
      await page.screenshot({ path: file });
      shots.push(path.relative(ROOT, file).replace(/\\/g, '/'));
      browserEvidence.push(shots[shots.length - 1]);
    };
    const reloadClean = async function () {
      const before = dialogMessages.length;
      await page.click('#btn-reload');
      await waitState(function () { return !window.__configEditor.isDirty(); }, null);
      await sleep(200);
      return dialogMessages.length - before;
    };

    await page.goto(server.url, { waitUntil: 'domcontentloaded', timeout: 20000 });
    await page.waitForSelector('body[data-ready="true"]', { timeout: 20000 });
    await sleep(300);

    // ===================== 初始状态 / 计数 / 左侧栏 =====================
    check((await evalText('#mode-badge')).includes('本地服务器') && (await evalText('#validation-count')) === '通过', '浏览器：加载状态/模式/校验通过');
    const initLoadState = await evalText('#load-state');
    check(initLoadState.includes('本地化 304（表内 159 / 通用 145）') && initLoadState.includes('星级 4'), '浏览器：顶部载入摘要区分 本地化 304（表内 159 / 通用 145）并含 星级 4：' + initLoadState);
    check((await evalText('#count-items')) === '48' && (await evalText('#count-rarities')) === '4' && (await evalText('#count-upgrades')) === '6' && (await evalText('#count-consumables')) === '2' && (await evalText('#count-localization')) === String(G), '浏览器：页签计数 48 / 4（星级）/ 6 / 2 / 本地化页 145（只计通用可见）');
    check((await evalText('#tab-localization')).includes(String(G)), '浏览器：本地化页签徽标显示 145（本地化文本 145）');
    check((await evalText('#dirty-state')).includes('与磁盘一致'), '浏览器：初始与磁盘一致');
    const initInfo = await stateInfo();
    check(initInfo.count === 26 && initInfo.total === 304 && initInfo.bound === 159 && initInfo.generic === 145, '浏览器：初始 diff=26（旧 schema 6 项 + 星级表新增 20 格）；state 统计 304 / 绑定 159 / 通用 145');
    check((await count('#git-diff-list li')) === 26 && (await evalText('#git-change-count')) === '26' && (await evalText('#top-change-count')) === '26', '浏览器：左侧栏 26 条逐格变更，计数徽标同步');
    check((await evalText('#git-diff-list')).includes('星级表') && (await evalText('#git-diff-list')).includes('基础权重 baseWeight'), '浏览器：左侧栏列出星级表新增（4 行 / baseWeight 等）');
    check((await evalText('#git-sidebar')).includes('狂热幸运券'), '浏览器：左侧栏显示 fever 改名（狂热幸运券）');
    check((await count('#git-diff-list .diff-sync-tag')) >= 2 && (await count('#git-diff-list .diff-item[data-diff-bound="1"]')) >= 2, '浏览器：左侧栏绑定词的 localization diff 标「由表同步」（初始 fever 新增行 2 条）');
    const branchExpected = runGitText(repo, ['rev-parse', '--abbrev-ref', 'HEAD']).stdout;
    check((await evalText('#git-branch')) === branchExpected && (await evalText('#git-head')).indexOf('@') === 0, '浏览器：显示分支与 HEAD 短 hash（' + branchExpected + ' / ' + (await evalText('#git-head')) + '）');
    check((await page.$eval('#git-notice', (el) => el.hidden)) === true, '浏览器：Git 可用时无未连接提示');
    const defaultMsg = await page.$eval('#commit-message', (el) => el.value);
    check(/^配表更新 \d{4}-\d{2}-\d{2} \d{2}:\d{2}$/.test(defaultMsg), '浏览器：提交说明默认自动填「配表更新 YYYY-MM-DD HH:mm」', defaultMsg);
    check((await page.$eval('#btn-commit', (el) => el.disabled)) === false, '浏览器：有变更时「提交到 Git」可用');
    const unityNote = await evalText('#unity-note');
    check(unityNote.includes('停止 Play') && unityNote.includes('Ctrl+R') && unityNote.includes('不会热更新配置'), '浏览器：左侧栏含 Unity 刷新提示');
    check((await page.evaluate(function () { const m = window.__configEditor.getDiff().marks; return !!(m.consumables && m.consumables[0] && m.consumables[0].name && m.consumables[0].nameEn); })) === true, '浏览器：未提交标记：fever_charm 中文名/English name 相对 HEAD 变更');
    check((await count('#table-host tbody tr')) === 48 && (await count('#table-host .sync-btn')) === 144 && (await count('#table-host .glyph-preview')) === 48, '浏览器：物品表 48 行 / 144 个英文同步按钮 / 48 个 glyph 预览');
    check((await page.$eval('[data-table="items"][data-index="2"][data-field="category"]', (el) => el.title)).includes('同 key 共 2 处引用') && (await page.$eval('[data-table="items"][data-index="2"][data-field="category"]', (el) => el.title)).includes('items[2].category / items[13].category'), '浏览器：共享类别 input title =「同 key 共 2 处引用，如 items[2].category / items[13].category」');
    check((await page.$eval('[data-table="items"][data-index="2"][data-field="category"]', (el) => el.getAttribute('data-shared-count'))) === '2' && (await page.$eval('[data-table="items"][data-index="13"][data-field="category"]', (el) => el.getAttribute('data-shared-count'))) === '2', '浏览器：共享类别两行均标 data-shared-count=2');
    check((await evalText('#table-footnote')).includes('共享 key：潮流手办') && (await evalText('#table-footnote')).includes('items[2].category / items[13].category') && (await evalText('#table-footnote')).includes('改一处会同步所有引用行'), '浏览器：物品表脚注标出共享 key 潮流手办及 owning 位置');
    check((await evalText('#table-hint')).includes('本地化唯一入口') && (await evalText('#table-hint')).includes('本地化页不再显示表内词条'), '浏览器：物品表说明强调本地化唯一入口（表内词条不在本地化页）');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="name"]', (el) => el.classList.contains('is-uncommitted'))) === false, '浏览器：未修改的 items 名称不带 is-uncommitted');

    // 初始：点击绑定词（fever 新增行）的 localization 侧栏项 → 映射到道具表 fever_charm.name（不跳隐藏行）
    const initSidebarClick = await page.evaluate(function () {
      const items = Array.from(document.querySelectorAll('.diff-item[data-diff-table="localization"][data-diff-bound="1"]'));
      const target = items.find(function (x) { return x.textContent.includes('狂热幸运券'); });
      if (!target) return null;
      target.click();
      return target.getAttribute('data-diff-field');
    });
    await sleep(350);
    check(initSidebarClick === 'zh', '浏览器：初始侧栏存在绑定词 localization diff（由表同步）可点击');
    check((await page.$eval('#tab-consumables', (el) => el.classList.contains('is-active'))) === true, '浏览器：点击绑定词 localization 侧栏项 → 切到 owning 道具表（不是隐藏行）');
    const initAct = await activeInfo();
    check(initAct && initAct.table === 'consumables' && initAct.index === '0' && initAct.field === 'name' && initAct.flash === true, '浏览器：侧栏绑定词 localization 项 → 聚焦/闪烁 consumables[0].name', JSON.stringify(initAct));
    check((await evalText('#toast')).includes('由道具表管理') && (await evalText('#toast')).includes('consumables[0].name'), '浏览器：侧栏映射跳转 toast 提示由道具表管理 + owning 位置');
    await clickTab('items', 48);

    // ===================== 物品表：只读基础概率 / 无 accent-sub 输入 / 内置删除保护 =====================
    const tabOrder = await page.$$eval('.tabs .tab', function (els) { return els.map(function (e) { return e.dataset.tab; }); });
    check(tabOrder.join(',') === 'items,upgrades,consumables,rarities,localization', '浏览器：5 个页签顺序 物品/强化/道具/星级/本地化', tabOrder.join(','));
    const itemHeads = await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); });
    check(itemHeads.length === 13 && itemHeads.indexOf('基础概率') >= 0 && itemHeads.indexOf('操作') >= 0 && itemHeads.every(function (h) { return h !== 'accent' && h !== 'sub'; }), '浏览器：物品表 13 列：含只读「基础概率」与「操作」列，已无 accent / sub 可编辑列', JSON.stringify(itemHeads));
    check((await count('[data-table="items"][data-field="accent"], [data-table="items"][data-field="sub"]')) === 0, '浏览器：物品表不存在 accent/sub 输入控件（由星级表派生）');
    check((await evalText('[data-item-prob="0"]')) === '6.502%' && (await evalText('[data-item-prob="47"]')) === '0.136%', '浏览器：物品表基础概率初始显示 3 位小数（i301 6.502% / i612 0.136%）');
    const itemProbTitle = await page.$eval('[data-item-prob="0"]', function (el) { return el.title; });
    check(itemProbTitle.includes('基础概率') && itemProbTitle.includes('幸运') && itemProbTitle.includes('形态') && itemProbTitle.includes('保底'), '浏览器：基础概率 tooltip 说明是基础概率，实际还受幸运、形态下限、5★/6★ 保底影响');
    check((await count('[data-action="delete-item"]')) === 48 && (await page.$$eval('[data-action="delete-item"]', function (els) { return els.every(function (e) { return e.disabled; }); })) === true, '浏览器：物品表 48 行均有删除按钮，且内置 48 个全部禁用（不可删）');
    check((await page.$eval('#btn-add-item', function (el) { return el.disabled; })) === false && (await evalText('#btn-add-item')).includes('新增物品'), '浏览器：物品表工具区有「＋ 新增物品」按钮（可用）');
    check((await evalText('#table-footnote')).includes('1–200 条') && (await evalText('#table-footnote')).includes('内置 48 个 id') && (await evalText('#table-footnote')).includes('accent / sub 取星级表对应值'), '浏览器：物品表脚注说明 1–200 条 / 内置保护 / accent-sub 派生');

    // ===================== 星级表：4 行 / 只读概率 / 实时刷新 / accent 派生 =====================
    await clickTab('rarities', 4);
    const rarityHeads = await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); });
    check(rarityHeads.length === 8 && rarityHeads.indexOf('基础星级概率') >= 0 && rarityHeads.indexOf('件数') >= 0 && rarityHeads.some(function (h) { return h.includes('accent'); }) && rarityHeads.some(function (h) { return h.includes('sub'); }) && rarityHeads.some(function (h) { return h.includes('baseWeight'); }) && rarityHeads.some(function (h) { return h.includes('priceWeightExponent'); }), '浏览器：星级表 8 列（# / rarity / accent / sub / baseWeight / priceWeightExponent / 基础星级概率 / 件数）', JSON.stringify(rarityHeads));
    check((await count('#table-host tbody tr')) === 4 && (await count('[data-table="rarities"][data-field="rarity"]')) === 4 && (await page.$$eval('[data-table="rarities"][data-field="rarity"]', function (els) { return els.every(function (e) { return e.readOnly; }); })) === true, '浏览器：星级表恰好 4 行，rarity 只读');
    check((await page.$$eval('[data-table="rarities"]', function (els) { return els.map(function (e) { return e.dataset.field; }).filter(function (f) { return f !== 'rarity'; }); })).join(',') === 'accent,sub,baseWeight,priceWeightExponent,accent,sub,baseWeight,priceWeightExponent,accent,sub,baseWeight,priceWeightExponent,accent,sub,baseWeight,priceWeightExponent', '浏览器：星级表可编辑列 = accent / sub / baseWeight / priceWeightExponent');
    const starProbTexts = await page.$$eval('[data-rarity-prob]', function (els) { return els.map(function (e) { return e.textContent; }); });
    const starCountTexts = await page.$$eval('[data-rarity-count]', function (els) { return els.map(function (e) { return e.textContent; }); });
    check(starProbTexts.join(' ') === '64.000% 25.000% 9.000% 2.000%' && starCountTexts.join(',') === '12,12,12,12', '浏览器：初始基础星级概率 64.000% / 25.000% / 9.000% / 2.000%，件数均为 12', starProbTexts.join(' ') + ' | ' + starCountTexts.join(','));
    const starProbTitle = await page.$eval('[data-rarity-prob="0"]', function (el) { return el.title; });
    check(starProbTitle.includes('基础星级概率') && starProbTitle.includes('baseWeight') && starProbTitle.includes('保底') && (await evalText('#table-hint')).includes('程序化备用图标') && (await evalText('#table-hint')).includes('不改变卡面'), '浏览器：星级表说明 / tooltip 说明备用图标配色与基础概率口径（含保底）');
    check((await evalText('#table-footnote')).includes('priceWeightExponent') && (await evalText('#table-footnote')).includes('0=同星等概率') && (await evalText('#table-footnote')).includes('实际还受幸运、形态下限、保底影响'), '浏览器：星级表脚注写清指数 0/0.5/1 含义与幸运/形态/保底影响');
    await snap('browser-rarity-table.png');

    // baseWeight 实时变化：基础星级概率 + 物品表概率都不重建表直接刷新
    await setVal('[data-table="rarities"][data-index="0"][data-field="baseWeight"]', '80', ['input']);
    await sleep(220);
    const probAfterWeight = await page.evaluate(function () {
      const Core = window.ConfigCore;
      const s = window.__configEditor.getState();
      const pm = Core.probabilityModel(s);
      return { star: Core.formatProbability(pm.rarities[3].probability), item0: Core.formatProbability(pm.items[0].probability), ok: window.__configEditor.getValidation().ok };
    });
    check(probAfterWeight.star === '68.966%' && probAfterWeight.item0 === '7.007%' && probAfterWeight.ok === true && (await evalText('[data-rarity-prob="0"]')) === '68.966%', '浏览器：3★ baseWeight 64→80 → 基础星级概率实时 68.966%，物品概率随之刷新（i301 7.007%）、校验通过', JSON.stringify(probAfterWeight));
    // 指数 0 → 同星等概率；指数 1 → 严格反比；最终回到 0.5
    await setVal('[data-table="rarities"][data-index="0"][data-field="priceWeightExponent"]', '0', ['input']);
    await sleep(200);
    const exp0Info = await page.evaluate(function () {
      const Core = window.ConfigCore; const s = window.__configEditor.getState(); const pm = Core.probabilityModel(s);
      const idx = []; s.items.forEach(function (it, i) { if (it.rarity === 3) idx.push(i); });
      return { allEqual: idx.every(function (i) { return Math.abs(pm.items[i].conditional - 1 / 12) < 1e-12; }), ok: window.__configEditor.getValidation().ok };
    });
    check(exp0Info.allEqual && exp0Info.ok, '浏览器：3★ 指数改 0 → 同星 12 件条件概率实时变为相等（1/12），校验通过');
    await setVal('[data-table="rarities"][data-index="0"][data-field="priceWeightExponent"]', '1', ['input']);
    await sleep(200);
    const exp1Info = await page.evaluate(function () {
      const Core = window.ConfigCore; const s = window.__configEditor.getState(); const pm = Core.probabilityModel(s);
      const idx = []; s.items.forEach(function (it, i) { if (it.rarity === 3) idx.push(i); });
      const inv = idx.map(function (i) { return 1 / s.items[i].basePrice; });
      const sum = inv.reduce(function (a, b) { return a + b; }, 0);
      return { strictInverse: idx.every(function (i, k) { return Math.abs(pm.items[i].conditional - inv[k] / sum) < 1e-12; }), probSameStar: Core.formatProbability(pm.rarities[3].probability), ok: window.__configEditor.getValidation().ok };
    });
    check(exp1Info.strictInverse && exp1Info.ok && exp1Info.probSameStar === '68.966%', '浏览器：3★ 指数改 1 → 严格 1/价格（实时），星概率仍 68.966%、校验通过');
    await setVal('[data-table="rarities"][data-index="0"][data-field="priceWeightExponent"]', '0.5', ['input']);
    await sleep(200);
    await setVal('[data-table="rarities"][data-index="0"][data-field="accent"]', '#aa11bb', ['input']);
    await sleep(220);
    const accentInfo = await page.evaluate(function () {
      const Core = window.ConfigCore; const s = window.__configEditor.getState(); const p = Core.buildPayload(s);
      const all3 = p.catalog.items.filter(function (it) { return it.rarity === 3; });
      const others = p.catalog.items.filter(function (it) { return it.rarity !== 3; });
      const d = window.__configEditor.getDiff();
      return {
        n3: all3.length, all3New: all3.every(function (it) { return it.accent === '#AA11BB'; }),
        othersSame: others.every(function (it) { return it.accent === ({ 4: '#9A82B8', 5: '#D8B25C', 6: '#C24C58' })[it.rarity]; }),
        stateAccent: s.rarities[0].accent, marked: !!(d.marks.rarities && d.marks.rarities[0] && d.marks.rarities[0].accent), ok: window.__configEditor.getValidation().ok
      };
    });
    check(accentInfo.n3 === 12 && accentInfo.all3New && accentInfo.othersSame && accentInfo.stateAccent === '#aa11bb' && accentInfo.ok, '浏览器：星级表 3★ accent 改 #aa11bb → payload 全部 12 件 3★ accent 派生为 #AA11BB，异星不变', JSON.stringify(accentInfo));
    check(accentInfo.marked && (await page.$eval('[data-table="rarities"][data-index="0"][data-field="accent"]', function (el) { return el.classList.contains('is-uncommitted'); })) === true, '浏览器：改星级表 accent → 该单元格未提交高亮（diff marks.rarities）');
    // 回物品表：概率列实时与公式一致；改 basePrice 实时刷新再还原
    await clickTab('items', 48);
    const probAfterWeight2 = await page.evaluate(function () {
      const Core = window.ConfigCore; const pm = Core.probabilityModel(window.__configEditor.getState());
      return Core.formatProbability(pm.items[0].probability);
    });
    check((await evalText('[data-item-prob="0"]')) === probAfterWeight2 && probAfterWeight2 !== '6.502%', '浏览器：切回物品表，基础概率列随 3★ baseWeight=80 的新值显示（' + probAfterWeight2 + '，不再 6.502%）');
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '5000', ['input']);
    await sleep(220);
    const probAfterPrice = await page.evaluate(function () {
      const Core = window.ConfigCore; const pm = Core.probabilityModel(window.__configEditor.getState());
      return { text: Core.formatProbability(pm.items[0].probability), ok: window.__configEditor.getValidation().ok };
    });
    check((await evalText('[data-item-prob="0"]')) === probAfterPrice.text && probAfterPrice.text !== probAfterWeight2 && probAfterPrice.ok, '浏览器：改 i301 basePrice 4660→5000 → 基础概率列实时刷新为 ' + probAfterPrice.text + '（与公式一致，校验通过）');
    const probOtherAfterPrice = await page.evaluate(function () {
      const Core = window.ConfigCore; const pm = Core.probabilityModel(window.__configEditor.getState());
      return Core.formatProbability(pm.items[1].probability);
    });
    check((await evalText('[data-item-prob="1"]')) === probOtherAfterPrice, '浏览器：改一个物品价格 → 同星其它物品概率也实时刷新（i302 ' + probOtherAfterPrice + '）');
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '4660', ['input']);
    await sleep(220);
    check((await evalText('[data-item-prob="0"]')) === probAfterWeight2, '浏览器：basePrice 还原 4660 → 基础概率回到 ' + probAfterWeight2);
    // 立即保存星级表改动：后续既有流程里的「重新载入（确认放弃）」不得丢掉这些已保存的 rarities 变更
    await page.click('#btn-save');
    await page.waitForFunction(function () {
      const el = document.getElementById('save-summary');
      return el && el.textContent.includes('已保存') && !window.__configEditor.isDirty();
    }, { timeout: 20000 });
    await sleep(250);
    check((await page.evaluate(function () { const r = window.__configEditor.getState().rarities[0]; return r.accent === '#AA11BB' && r.baseWeight === 80 && r.priceWeightExponent === 0.5; })) === true,
      '浏览器：星级表改动（accent #AA11BB / baseWeight 80 / 指数 0.5）提前保存回工程，后续重新载入保留');

    // ===================== Glyph 预览 =====================
    const glyphInfo = await page.evaluate(async function () {
      const el = document.querySelector('.glyph-preview[data-index="0"]');
      const cs = getComputedStyle(el);
      const r = el.getBoundingClientRect();
      const img = new Image();
      img.src = '/api/atlas.png';
      const decoded = await img.decode().then(function () { return true; }, function () { return false; });
      return { bg: cs.backgroundImage, pos: cs.backgroundPosition, size: cs.backgroundSize, w: r.width, h: r.height, nw: img.naturalWidth, nh: img.naturalHeight, decoded: decoded };
    });
    check(glyphInfo.w >= 36 && glyphInfo.w <= 48 && glyphInfo.h === glyphInfo.w, '浏览器：glyph 预览方块 40×40（36–48px 范围）', JSON.stringify({ w: glyphInfo.w, h: glyphInfo.h }));
    check(glyphInfo.bg.indexOf('/api/atlas.png') >= 0 && glyphInfo.decoded === true && glyphInfo.nw === 3072 && glyphInfo.nh === 2304, '浏览器：glyph 图标背景来自 /api/atlas.png 且图片已解码（3072×2304）');
    check(glyphInfo.pos === '0px 0px' && glyphInfo.size === '320px 240px', '浏览器：cassette 裁切位置正确（0,0 / 8×6×40px）');
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cat', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', (el) => el.style.backgroundPosition)) === '-40px 0px', '浏览器：改 glyph 文本 → 图标实时切换（cat → -40px 0px）');
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'no_such_glyph', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', (el) => el.classList.contains('is-unknown'))) === true && (await page.$eval('.glyph-preview[data-index="0"]', (el) => getComputedStyle(el).backgroundImage)) === 'none', '浏览器：未知 glyph 显示占位（is-unknown，无背景图）');
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cassette', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', (el) => el.classList.contains('is-unknown'))) === false, '浏览器：glyph 恢复 cassette → 图标恢复');

    // ===================== 同步按钮 / 旧记忆 / 右键菜单（通用文案） =====================
    check((await count('#table-host .sync-btn[title="按中文同步英文"]')) === 144, '浏览器：物品表所有英文单元格都有 title=「按中文同步英文」的同步按钮');
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '未在记忆中的中文', ['change']);
    await sleep(200);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.loc.find(function (e) { return e.key === '复古游戏卡带'; }).zh; })) === '未在记忆中的中文', '浏览器：改表格中文 → 更新绑定 key 的 localization.zh（key 仍 复古游戏卡带）');
    check((await evalText('#dirty-state')).includes('有未保存修改'), '浏览器：编辑后出现「有未保存修改」');
    await page.click('[data-action="sync-en"][data-sync-table="items"][data-sync-index="0"][data-sync-field="nameEn"]');
    await sleep(300);
    check((await evalText('#toast')).includes('未找到该中文对应的英文，请手动填写'), '浏览器：同步按钮找不到中文 → toast「未找到该中文对应的英文，请手动填写」');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="nameEn"]', (el) => el.value)) === 'Retro Game Cartridge', '浏览器：未找到时不清空英文');
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', FEVER_OLD_ZH, ['change']);
    await sleep(220);
    await page.click('[data-action="sync-en"][data-sync-table="items"][data-sync-index="0"][data-sync-field="nameEn"]');
    await sleep(320);
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="nameEn"]', (el) => el.value)) === FEVER_OLD_EN, '浏览器：按中文同步（旧记忆）→「狂热幸运券 (下15抽)」写入 Fever Ticket (15 pulls)');
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.loc.find(function (e) { return e.key === '复古游戏卡带'; }).en; })) === FEVER_OLD_EN, '浏览器：同步写入同 key 的 localization.en');
    check((await evalText('#validation-count')) === '通过', '浏览器：同步旧词条后校验仍通过');

    // 切到本地化页：只显示 145 条通用词条（前面改了物品名绑定的 zh，仍隐藏）
    await clickTab('localization', G);
    const rk0 = await renderedLocKeys();
    check(rk0.length === G && (await locRowCount()) === G, '浏览器：本地化页只渲染 145 行通用词条（绑定词条不渲染，不是置灰）', '实际 ' + rk0.length + ' 行');
    // 精确集合对比用 state.loc 原始索引（含换行/引号的通用 key 在只读 input 的 value 里会被 HTML 规范化，故以行索引为准）
    const rk0Indices = await page.$$eval('#table-host tr[data-loc-row]', function (els) { return els.map(function (e) { return Number(e.dataset.locRow); }); });
    check(JSON.stringify(rk0Indices) === JSON.stringify(stats0.visibleIndexes), '浏览器：本地化页渲染的行索引 == 145 个通用词条的 state.loc 原始索引（稀疏、精确一致）', JSON.stringify({ got: rk0Indices.slice(0, 6), want: stats0.visibleIndexes.slice(0, 6), len: rk0Indices.length }));
    // 通用 key 中有 1 个含换行/引号的提示文案（「重新开始会清空资金…」）；input type=text 的值净化会去掉换行，这里按去换行后比较。
    const normKey = function (k) { return k.replace(/[\r\n]/g, ''); };
    check(rk0.every(function (k) { return genericKeys.indexOf(k) >= 0 || genericKeys.some(function (g) { return normKey(g) === k; }); }), '浏览器：本地化页展示的 key 均来自 145 个通用 key（含换行 key 的 input 值已按 HTML 规范去换行，行索引已精确验证）');
    check(hiddenKeys.every(function (k) { return rk0.indexOf(k) < 0; }), '浏览器：DOM 中不存在绑定 key（复古游戏卡带 / 巨型钛金爪 / 狂热幸运券  / 潮流手办 / 物品0 desc）');
    check((await count('#table-host .sync-btn')) === G, '浏览器：本地化页同步按钮数 = 可见通用条数 145（不是 304）');
    check((await evalText('#count-localization')) === String(G) && (await evalText('#load-state')).includes('本地化 304（表内 159 / 通用 145）'), '浏览器：本地化页签计数 145、载入摘要仍区分 304/159/145（绑定状态未变）');
    const locHint0 = await evalText('#table-hint');
    check(locHint0.includes('仅显示未绑定到三张表') && locHint0.includes('145') && locHint0.includes('159') && locHint0.includes('已隐藏') && locHint0.includes('不需要两边都改'), '浏览器：本地化页说明（145 通用 / 159 已隐藏 / 同一份记录，不需要两边都改）', locHint0);
    check((await evalText('#loc-filter-count')).includes('145 / 145') && (await evalText('#loc-filter-count')).includes('表内已隐藏 159'), '浏览器：筛选计数初始 = 显示 145 / 145 通用 · 表内已隐藏 159');
    check((await count('#table-host thead th')) === 4 && (await page.$$eval('#table-host thead th', (ths) => ths.map((t) => t.textContent.trim()))).join('|').indexOf('key（只读 · 稳定）') === 0, '浏览器：本地化表恰好 4 列（key 只读 / 中文文本 / English / 操作）');
    await snap('browser-localization.png');

    // 筛选：只过滤当前可见通用词条；按绑定词搜索必须 0 条并给出隐藏说明
    await page.type('#loc-filter', '开始游戏');
    await sleep(300);
    check((await locRowCount()) === 1 && (await count('#table-host tr[data-loc-row] .sync-btn')) === 1, '浏览器：筛选「开始游戏」→ 1 条通用词条（同步按钮 1 个）');
    check((await evalText('#loc-filter-count')).includes('1 / 145') && (await evalText('#loc-filter-count')).includes('表内已隐藏 159'), '浏览器：筛选计数 = 1 / 145 通用（隐藏 159）');
    for (const kw of ['复古游戏卡带', '巨型钛金爪', '狂热幸运券 ', '潮流手办']) {
      await setVal('#loc-filter', kw, ['input']);
      await sleep(240);
      const rc = await locRowCount();
      const emptyText = await evalText('#table-host .loc-empty-row');
      const fcount = await evalText('#loc-filter-count');
      check(rc === 0 && (await count('#table-host .sync-btn')) === 0 && emptyText.includes('没有匹配的通用文案') && emptyText.includes('已隐藏') && emptyText.includes('对应表修改') && fcount.includes('0 / 145') && fcount.includes('159'),
        '浏览器：按绑定词「' + kw + '」筛选 → 0 条 + 空状态说明表内词条已隐藏 + 计数 0/145', JSON.stringify({ rc: rc, empty: emptyText.slice(0, 60), fcount: fcount }));
    }
    await setVal('#loc-filter', '', ['input']);
    await sleep(240);
    check((await locRowCount()) === G && (await count('#table-host .sync-btn')) === G, '浏览器：清空筛选恢复 145 条通用词条 / 145 个同步按钮');

    // 右键菜单 + 通用文案同步（开始游戏）
    const startIdx = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '开始游戏'; }); });
    check(startIdx >= 0 && (await page.$eval('tr[data-loc-row="' + startIdx + '"] input.loc-key-input', (el) => el.readOnly)) === true, '浏览器：本地化表含通用 key「开始游戏」；key 输入只读（原始索引 ' + startIdx + '）');
    await page.$eval('[data-table="localization"][data-index="' + startIdx + '"][data-field="zh"]', function (el) { el.scrollIntoView({ block: 'center' }); });
    await sleep(200);
    check((await page.$eval('[data-table="localization"][data-index="' + startIdx + '"][data-field="zh"]', (el) => el.readOnly)) === false, '浏览器：本地化表中文文本可编辑（通用内置 key 也可编辑）');
    check((await page.$eval('tr[data-loc-row="' + startIdx + '"] [data-action="delete-loc"]', (el) => el.disabled)) === true, '浏览器：内置 key 的删除按钮禁用');
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', 'WRONG EN', ['input']);
    await page.click('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', { button: 'right' });
    await sleep(200);
    check((await page.$eval('#en-context-menu', (el) => el.hidden)) === false && (await evalText('#ctx-sync-en')).includes('按中文同步英文'), '浏览器：通用文案 English 单元格右键出现菜单「按中文同步英文」');
    await snap('browser-context-menu.png');
    await page.click('#ctx-sync-en');
    await sleep(350);
    check((await page.$eval('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', (el) => el.value)) === 'Start Game' && (await evalText('#validation-count')) === '通过', '浏览器：右键「按中文同步英文」→ 开始游戏 → Start Game');
    check((await page.$eval('#en-context-menu', (el) => el.hidden)) === true, '浏览器：点击菜单项后右键菜单关闭');
    check((await locRowCount()) === G && hiddenKeys.every(async function (k) { return (await renderedLocKeys()).indexOf(k) < 0; }) === true, '浏览器：同步/右键后本地化页仍只显示 145 条通用词条');

    // 重新载入（确认框）重置；重载后绑定词仍隐藏
    const dlg0 = await reloadClean();
    check(dlg0 === 1, '浏览器：有未保存修改时「重新载入」弹出确认框');
    check((await evalText('#dirty-state')).includes('与磁盘一致') && (await evalText('#validation-count')) === '通过', '浏览器：放弃修改并重新载入后恢复与磁盘一致');
    await clickTab('localization', G);
    const rkReload = await renderedLocKeys();
    check(rkReload.length === G && hiddenKeys.every(function (k) { return rkReload.indexOf(k) < 0; }) && (await evalText('#count-localization')) === String(G), '浏览器：重新载入后绑定词仍不出现在本地化页（145 行 / 无隐藏 key）');

    // ===================== 主编辑流程：三表是唯一入口 =====================
    await clickTab('items', 48);
    // 物品：改中文名（key 不变）、英文名、glyph；i302 中文名；共享类别（两行同步）
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '复古游戏卡带·改', ['change']);
    await sleep(240);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.items[0].nameKey + '|' + s.loc.find(function (e) { return e.key === '复古游戏卡带'; }).zh; })) === '复古游戏卡带|复古游戏卡带·改', '浏览器：物品表改中文名 → 同一 loc 条目 zh 更新（key 仍 复古游戏卡带）');
    await setVal('[data-table="items"][data-index="0"][data-field="nameEn"]', 'Retro Game Cartridge UI', ['input']);
    check((await evalText('#dirty-state')).includes('有未保存修改'), '浏览器：改物品 English → 未保存修改提示');
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.loc.find(function (e) { return e.key === '复古游戏卡带'; }).en; })) === 'Retro Game Cartridge UI', '浏览器：物品表改 English → 同一 loc 条目 en 更新');
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cat', ['input']);
    await setVal('[data-table="items"][data-index="1"][data-field="name"]', '蓝釉招财猫·改', ['change']);
    await sleep(240);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); const i = s.loc.findIndex(function (e) { return e.key === '蓝釉招财猫'; }); return s.loc[i].zh + '|' + s.items[1].nameKey; })) === '蓝釉招财猫·改|蓝釉招财猫', '浏览器：物品 i302 改中文名 → loc 同 key zh 更新，key 不变');
    // 共享 key 潮流手办：items[2].category 改中文 → items[13] 同步；改 English 两行同步
    await setVal('[data-table="items"][data-index="2"][data-field="category"]', '潮流手办·改', ['change']);
    await sleep(300);
    check((await page.$eval('[data-table="items"][data-index="13"][data-field="category"]', (el) => el.value)) === '潮流手办·改', '浏览器：共享 key 改中文（items[2].category）→ items[13].category 同步显示「潮流手办·改」');
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); const i = s.loc.findIndex(function (e) { return e.key === '潮流手办'; }); return s.loc[i].zh + '|' + s.items[2].categoryKey + '|' + s.items[13].categoryKey; })) === '潮流手办·改|潮流手办|潮流手办', '浏览器：共享类别 loc key 仍为 潮流手办，zh 更新；两行绑定同一 key');
    await setVal('[data-table="items"][data-index="13"][data-field="categoryEn"]', 'Designer Toys v2', ['input']);
    check((await page.$eval('[data-table="items"][data-index="2"][data-field="categoryEn"]', (el) => el.value)) === 'Designer Toys v2' && (await page.evaluate(function () { return window.__configEditor.getState().loc.find(function (e) { return e.key === '潮流手办'; }).en; })) === 'Designer Toys v2', '浏览器：共享类别改 English（items[13].categoryEn）→ items[2].categoryEn 与 loc.en 同步为 Designer Toys v2');
    // 点击绑定词的 localization 侧栏项 → 映射到 owning 表单元格（共享类别 → items[2].category）
    const sharedBoundIdx = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '潮流手办'; }); });
    check((await count('#git-diff-list .diff-sync-tag')) >= 2, '浏览器：编辑绑定词后侧栏 localization diff 标「由表同步」');
    const clickedSharedDiff = await page.evaluate(function (idx) {
      const sel = '.diff-item[data-diff-table="localization"][data-diff-index="' + idx + '"][data-diff-field="zh"]';
      const el = document.querySelector(sel);
      if (!el) return null;
      el.click();
      return el.getAttribute('data-diff-bound');
    }, sharedBoundIdx);
    await sleep(350);
    check(clickedSharedDiff === '1', '浏览器：侧栏存在共享类别 localization.zh diff（由表同步）');
    const sharedAct = await activeInfo();
    check(sharedAct && sharedAct.table === 'items' && sharedAct.index === '2' && sharedAct.field === 'category' && sharedAct.flash === true, '浏览器：点击共享类别 localization.zh 侧栏项 → 聚焦/闪烁 items[2].category（不跳隐藏行）', JSON.stringify(sharedAct));
    check((await evalText('#toast')).includes('由物品表管理') && (await evalText('#toast')).includes('items[2].category'), '浏览器：共享类别侧栏跳转 toast 指出 owning 位置 items[2].category');
    check((await page.$eval('#table-scroll', (el) => el.scrollLeft)) >= 0, '浏览器：共享类别跳转后仍在物品表');
    // 截图：共享类别（滚动到 category 列）
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 430; el.scrollTop = 0; });
    await sleep(260);
    await snap('browser-shared-category.png');
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 0; el.scrollTop = 0; });
    await sleep(160);

    // 强化表：改中文名 + 英文名 + step；确认 loc 同步
    await clickTab('upgrades', 6);
    check((await evalText('#table-hint')).includes('本地化唯一入口'), '浏览器：强化表说明强调本地化唯一入口');
    check((await count('#table-host .sync-btn')) === 12, '浏览器：强化表 12 个英文同步按钮（6×2）');
    await setVal('[data-table="upgrades"][data-index="0"][data-field="name"]', '巨型钛金爪·改', ['change']);
    await sleep(240);
    await setVal('[data-table="upgrades"][data-index="0"][data-field="nameEn"]', 'Giant Titanium Claw Mk II', ['input']);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); const e = s.loc.find(function (x) { return x.key === '巨型钛金爪'; }); return e.zh + '|' + e.en + '|' + s.upgrades[0].nameKey; })) === '巨型钛金爪·改|Giant Titanium Claw Mk II|巨型钛金爪', '浏览器：强化表改中文/英文 → loc 同 key（巨型钛金爪）zh/en 同步，key 不变');
    await setVal('[data-table="upgrades"][data-index="0"][data-field="step"]', '0.06', ['input']);
    check((await evalText('[data-effect-index="0"]')).includes('爪径 +0.06/级'), '浏览器：强化 step 0.06 → 每级效果实时更新');

    // 道具表：fever 用户改名可编辑并回写 loc；gold_bless baseCost
    await clickTab('consumables', 2);
    check((await evalText('#table-hint')).includes('本地化唯一入口'), '浏览器：道具表说明强调本地化唯一入口');
    check((await count('#table-host .sync-btn')) === 4, '浏览器：道具表 4 个英文同步按钮（2×2）');
    check((await page.$eval('[data-table="consumables"][data-index="0"][data-field="name"]', (el) => el.value)) === FEVER_KEY && (await page.$eval('[data-table="consumables"][data-index="0"][data-field="nameEn"]', (el) => el.value)) === FEVER_EN, '浏览器：消耗品表加载用户改名：狂热幸运券  / Fever Ticket');
    await setVal('[data-table="consumables"][data-index="0"][data-field="name"]', '狂热幸运券 ·改', ['change']);
    await sleep(240);
    await setVal('[data-table="consumables"][data-index="0"][data-field="nameEn"]', 'Fever Ticket Deluxe', ['input']);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); const e = s.loc.find(function (x) { return x.key === '狂热幸运券 '; }); return e.key + '|' + e.zh + '|' + e.en + '|' + s.consumables[0].nameKey; })) === '狂热幸运券 |狂热幸运券 ·改|Fever Ticket Deluxe|狂热幸运券 ', '浏览器：fever 在道具表改中文/英文 → loc 同 key（狂热幸运券 ）回写；key 仍固定含末尾空格');
    await setVal('[data-table="consumables"][data-index="1"][data-field="baseCost"]', '28800', ['input']);
    check((await evalText('#validation-count')) === '通过', '浏览器：三表编辑后校验通过');

    // 回到本地化页：仍只有 145 条通用词条（表内绑定仍隐藏；fever/潮流手办/各表名称都不出现）
    await clickTab('localization', G);
    const rkAfterEdits = await renderedLocKeys();
    check(rkAfterEdits.length === G && hiddenKeys.every(function (k) { return rkAfterEdits.indexOf(k) < 0; }) && rkAfterEdits.indexOf('狂热幸运券 ·改') < 0 && rkAfterEdits.indexOf('蓝釉招财猫·改') < 0, '浏览器：三表编辑后本地化页仍只有 145 条通用词条（绑定词/新中文都不出现）');
    check((await evalText('#count-localization')) === String(G) && (await evalText('#loc-filter-count')).includes('145 / 145') && (await evalText('#loc-filter-count')).includes('表内已隐藏 159'), '浏览器：三表编辑后页签/筛选计数仍 145、隐藏 159');

    // 通用文案 开始游戏：改 zh/en 并保存
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="zh"]', '开始游戏！', ['change']);
    await sleep(280);
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', 'Start Game Now', ['input']);
    check((await page.evaluate(function (i) { const e = window.__configEditor.getState().loc[i]; return e.key + '|' + e.zh + '|' + e.en; }, startIdx)) === '开始游戏|开始游戏！|Start Game Now', '浏览器：通用文案「开始游戏」zh/en 可编辑（key 仍 开始游戏）');
    check((await locRowCount()) === G, '浏览器：改通用文案后仍在可见页（145 行）');

    // 新增 custom 词条：145 → 146；删除后再回 145
    await page.click('#btn-add-loc');
    await sleep(320);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.loc.length + '|' + s.loc[s.loc.length - 1].key; })) === (N + 1) + '|custom_1', '浏览器：新增自定义行 → custom_1（state.loc 305 条）');
    check((await locRowCount()) === G + 1 && (await evalText('#count-localization')) === String(G + 1) && (await evalText('#load-state')).includes('本地化 305（表内 159 / 通用 146）') && (await evalText('#loc-filter-count')).includes('146 / 146'), '浏览器：新增后本地化页 146 行；页签 146；载入摘要 305（表内 159 / 通用 146）');
    await setVal('[data-table="localization"][data-index="' + N + '"][data-field="zh"]', '界面测试词条', ['change']);
    await sleep(300);
    await setVal('[data-table="localization"][data-index="' + N + '"][data-field="en"]', 'UI Test Entry', ['input']);
    check((await page.evaluate(function (i) { const e = window.__configEditor.getState().loc[i]; return e.key + '|' + e.zh + '|' + e.en; }, N)) === 'custom_1|界面测试词条|UI Test Entry', '浏览器：新增自定义词条可编辑 zh/en（原始索引 304）');
    check((await page.$eval('tr[data-loc-row="' + N + '"]', (el) => el.classList.contains('is-uncommitted-row'))) === true, '浏览器：新增本地化行整行高亮（is-uncommitted-row）');
    await page.$eval('tr[data-loc-row="' + N + '"]', function (el) { el.scrollIntoView({ block: 'center' }); });
    await sleep(250);
    await snap('browser-localization-custom.png');
    await page.click('#btn-add-loc');
    await sleep(280);
    await setVal('[data-table="localization"][data-index="' + (N + 1) + '"][data-field="zh"]', '临时删除词条', ['change']);
    await sleep(300);
    check((await page.$eval('[data-action="delete-loc"][data-index="' + (N + 1) + '"]', (el) => el.disabled)) === false, '浏览器：未被表引用的自定义行删除按钮可用');
    await page.click('[data-action="delete-loc"][data-index="' + (N + 1) + '"]');
    await page.waitForFunction(function (expected) { return document.querySelectorAll('#table-host tr[data-loc-row]').length === expected; }, { timeout: 6000 }, G + 1);
    await sleep(220);
    check((await page.evaluate(function () { return window.__configEditor.getState().loc.some(function (e) { return e.zh === '临时删除词条'; }); })) === false && (await page.evaluate(function () { return window.__configEditor.getState().loc.length; })) === N + 1, '浏览器：删除新增行生效（state.loc 305，页内 146 行）');
    check((await locRowCount()) === G + 1 && (await evalText('#count-localization')) === String(G + 1) && (await evalText('#load-state')).includes('通用 146'), '浏览器：删除后本地化页 146 行 / 页签 146 / 通用 146');
    check((await evalText('#validation-count')) === '通过', '浏览器：删除新增行后校验通过');

    // 截图：物品表（glyph + 侧栏；未提交高亮）
    await clickTab('items', 48);
    check((await page.$eval('[data-table="items"][data-index="1"][data-field="name"]', (el) => el.value)) === '蓝釉招财猫·改', '浏览器：物品表 i302 中文名（表内编辑）为 蓝釉招财猫·改');
    check((await page.$eval('[data-table="items"][data-index="1"][data-field="name"]', (el) => el.classList.contains('is-uncommitted'))) === true && (await page.$eval('[data-table="items"][data-index="0"][data-field="nameEn"]', (el) => el.classList.contains('is-uncommitted'))) === true, '浏览器：物品表修改单元格带未提交高亮（i302 中文 / i301 English）');
    check((await page.$eval('[data-table="items"][data-index="2"][data-field="category"]', (el) => el.value)) === '潮流手办·改' && (await page.$eval('[data-table="items"][data-index="13"][data-field="category"]', (el) => el.value)) === '潮流手办·改', '浏览器：共享类别两行最终显示同一新中文 潮流手办·改');
    const beforeSaveInfo = await stateInfo();
    check(beforeSaveInfo.count > 6 && beforeSaveInfo.valOk === true && beforeSaveInfo.generic === 146 && beforeSaveInfo.bound === 159, '浏览器：保存前 diff 增长（' + beforeSaveInfo.count + ' 项）、校验通过、通用 146 / 绑定 159');
    check((await evalText('#git-change-count')) === String(beforeSaveInfo.count), '浏览器：左侧栏计数与 diff 实时一致');
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 1300; el.scrollTop = 0; });
    await sleep(260);
    await snap('browser-glyph-sidebar.png');
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 0; el.scrollTop = 0; });
    await sleep(160);
    await snap('browser-items-sidebar.png');

    // ===================== 保存回工程（不提交）：数据落盘、高亮/隐藏保持 =====================
    const catBeforeSave = hashFile(p.catalog);
    await page.click('#btn-save');
    await page.waitForFunction(function () {
      const el = document.getElementById('save-summary');
      return el && el.textContent.includes('已保存') && !window.__configEditor.isDirty();
    }, { timeout: 20000 });
    await sleep(320);
    const saveSum = await evalText('#save-summary');
    check(saveSum.includes('物品 48') && saveSum.includes('星级 4') && saveSum.includes('强化 6') && saveSum.includes('道具 2') && saveSum.includes('本地化 ' + (N + 1) + ' 条') && saveSum.includes('字节'), '浏览器：保存摘要：星级 4 / 本地化总 ' + (N + 1) + ' 条 / 字节 / 时间', saveSum);
    check((await evalText('#dirty-state')).includes('与磁盘一致'), '浏览器：保存后未保存提示清除');
    check(hashFile(p.catalog) !== catBeforeSave, '浏览器：保存改变了 catalog.json');
    const bCat = readJson(p.catalog), bCfg = readJson(p.config), bLoc = readJson(p.localization);
    const bLocMap = {};
    bLoc.entries.forEach(function (e) { bLocMap[e.key] = e; });
    check(bCat.items[0].glyph === 'cat' && bCat.items[0].name === '复古游戏卡带·改' && bCat.items[1].name === '蓝釉招财猫·改', '浏览器写入：catalog i301 name/glyph、i302 name 正确');
    check(bCat.items[2].category === '潮流手办·改' && bCat.items[13].category === '潮流手办·改', '浏览器写入：共享类别 catalog 两行 category 均为 潮流手办·改');
    check(Object.keys(bCat.items[2]).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub' && Object.keys(bCat.items[2]).indexOf('categoryKey') < 0, '浏览器写入：catalog 仍只有 9 字段（无 key / English）');
    check(bCfg.upgrades[0].step === 0.06 && bCfg.upgrades[0].name === '巨型钛金爪·改' && bCfg.consumables[1].baseCost === 28800, '浏览器写入：game-config step 0.06 / 强化新名 / gold_bless 28800');
    check(bCfg.consumables[0].name === '狂热幸运券 ·改' && bCfg.consumables[0].baseCost === 8000 && bCfg.consumables[0].tag === 'FEVER', '浏览器写入：fever 在道具表改名后回写 game-config（狂热幸运券 ·改；原 key 狂热幸运券 ）');
    check(Object.keys(bCfg).join(',') === 'rarities,upgrades,consumables' && bCfg.rarities.length === 4 && bCfg.rarities[0].accent === '#AA11BB' && bCfg.rarities[0].sub === '#3F6F68' && bCfg.rarities[0].baseWeight === 80 && bCfg.rarities[0].priceWeightExponent === 0.5, '浏览器写入：game-config 顶层含 rarities，3★ accent #AA11BB（小写输入→大写）、baseWeight 80、指数 0.5', JSON.stringify(bCfg.rarities && bCfg.rarities[0]));
    check(bCat.items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#AA11BB' && it.sub === '#3F6F68'; }) && bCat.items.filter(function (it) { return it.rarity !== 3; }).every(function (it) { return it.accent === EXPECTED_RARITIES[it.rarity - 3].accent; }), '浏览器写入：改星级表 accent → catalog 全部 12 件 3★ 无遗漏同步 #AA11BB，4★/5★/6★ accent 不变');
    check(bCat.items.every(function (it, i) { var e = EXPECTED_RARITIES[it.rarity - 3]; return it.sub === (it.rarity === 3 ? '#3F6F68' : e.sub); }), '浏览器写入：catalog 物品 sub 全部取星级表派生值');
    check(bLoc.entries.length === N + 1 && bLocMap['custom_1'] && bLocMap['custom_1'].zh === '界面测试词条' && bLocMap['custom_1'].en === 'UI Test Entry', '浏览器写入：localization 含 custom_1（总 ' + (N + 1) + ' 条，仍保留 304 原始词条）');
    check(bLocMap['复古游戏卡带'].zh === '复古游戏卡带·改' && bLocMap['复古游戏卡带'].en === 'Retro Game Cartridge UI', '浏览器写入：key「复古游戏卡带」zh/en 与物品表一致（单一记录）');
    check(bLocMap['蓝釉招财猫'].zh === '蓝釉招财猫·改' && bLocMap['巨型钛金爪'].zh === '巨型钛金爪·改' && bLocMap['巨型钛金爪'].en === 'Giant Titanium Claw Mk II', '浏览器写入：i302 名 / 强化名 key 不变，zh/en 与表一致');
    check(bLocMap['潮流手办'].zh === '潮流手办·改' && bLocMap['潮流手办'].en === 'Designer Toys v2', '浏览器写入：共享 key「潮流手办」zh/en 更新（仍一个 key）');
    check(bLocMap['狂热幸运券 '].zh === '狂热幸运券 ·改' && bLocMap['狂热幸运券 '].en === 'Fever Ticket Deluxe', '浏览器写入：fever key 固定为 狂热幸运券 ，zh/en 随道具表更新');
    check(bLocMap['开始游戏'].zh === '开始游戏！' && bLocMap['开始游戏'].en === 'Start Game Now', '浏览器写入：通用文案 开始游戏 的 zh/en 保存到 localization');
    check(!bLocMap['临时删除词条'] && !bLocMap['custom_2'] && !bLocMap['潮流手办·改'] && !bLocMap['复古游戏卡带·改'], '浏览器写入：无多余 key（临时删除词条/custom_2 未落盘；改中文不产生新 key）');
    const afterSaveInfo = await stateInfo();
    check(afterSaveInfo.count > 6 && afterSaveInfo.count === beforeSaveInfo.count && afterSaveInfo.generic === 146 && afterSaveInfo.bound === 159, '浏览器：保存但不提交 → diff 保留（' + afterSaveInfo.count + '）、通用 146 / 绑定 159');
    check(runGitText(repo, ['rev-parse', 'HEAD']).stdout === initInfo.git.head.value || runGitText(repo, ['rev-parse', 'HEAD']).stdout === initInfo.git.head.hash, '浏览器：保存不产生 HEAD 变更（未提交）');
    // 保存后回到本地化页：仍只渲染 146 条通用（隐藏集合保持）
    await clickTab('localization', G + 1);
    const rkAfterSave = await renderedLocKeys();
    check(rkAfterSave.length === G + 1 && hiddenKeys.every(function (k) { return rkAfterSave.indexOf(k) < 0; }) && rkAfterSave.indexOf('狂热幸运券 ·改') < 0 && rkAfterSave.indexOf('潮流手办') < 0 && rkAfterSave.indexOf('巨型钛金爪·改') < 0, '浏览器：保存后本地化页仍只显示 146 条通用词条；绑定词/共享 key 仍隐藏');
    check((await count('.is-uncommitted')) > 0 && (await page.$eval('tr[data-loc-row="' + N + '"]', (el) => el.classList.contains('is-uncommitted-row'))) === true, '浏览器：保存后未提交高亮仍在（含新增行整行高亮）');
    await snap('browser-after-save.png');

    // ===================== 提交到 Git =====================
    const preHead = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    const msg = '配表更新 2026-12-26 15:30 · 浏览器冒烟提交';
    await setVal('#commit-message', msg, ['input']);
    await page.click('#btn-commit');
    await waitState(function () {
      const d = window.__configEditor.getDiff();
      return d.count === 0 && !window.__configEditor.isDirty() && window.__configEditor.getGit().head !== null;
    }, null);
    await sleep(350);
    check((await evalText('#git-empty')).includes('与 HEAD 一致') && (await page.$eval('#git-empty', (el) => el.hidden)) === false, '浏览器：提交后左侧栏显示「与 HEAD 一致」');
    check((await evalText('#git-change-count')) === '0' && (await count('#git-diff-list li')) === 0 && (await count('.is-uncommitted')) === 0 && (await count('.is-uncommitted-row')) === 0, '浏览器：提交后 diff 计数=0，未提交高亮/整行高亮全部清除');
    const postHead = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    check(postHead !== preHead, '浏览器：提交后 HEAD 前进');
    const gitMsg = runGitText(repo, ['log', '-1', '--format=%s', 'HEAD']).stdout;
    check(gitMsg === msg, '浏览器：git commit message 与输入一致（' + gitMsg + '）');
    check((await evalText('#git-head')).indexOf('@' + postHead.slice(0, 7)) === 0, '浏览器：左侧栏 HEAD 短 hash 刷新为新 HEAD');
    const showFiles = runGitText(repo, ['show', '--name-only', '--format=', 'HEAD']).stdout.split(/\r?\n/).filter(Boolean);
    check(JSON.stringify(showFiles.slice().sort()) === JSON.stringify(DATA_RELS.slice().sort()), '浏览器：提交只包含三份配表数据文件', JSON.stringify(showFiles));
    const stAfter = runGitText(repo, ['status', '--porcelain']).stdout.split(/\r?\n/).filter(Boolean);
    check(stAfter.indexOf('A  unrelated-staged.txt') >= 0 && stAfter.indexOf('?? untracked.txt') >= 0, '浏览器：无关已暂存/未跟踪文件仍保持原状态（未被提交）', JSON.stringify(stAfter));
    check(runGitText(repo, ['diff', '--cached', '--name-only']).stdout === 'unrelated-staged.txt', '浏览器：unrelated-staged.txt 仍在暂存区');
    check(runGitText(repo, ['cat-file', '-e', 'HEAD:unrelated-staged.txt']).code !== 0, '浏览器：unrelated-staged.txt 未进入提交');
    const committedLoc = JSON.parse(execFileSync('git', ['-C', repo, 'show', 'HEAD:' + DATA_RELS[2]]).toString('utf8'));
    const committedCfg = JSON.parse(execFileSync('git', ['-C', repo, 'show', 'HEAD:' + DATA_RELS[1]]).toString('utf8'));
    const committedLocMap = {};
    committedLoc.entries.forEach(function (e) { committedLocMap[e.key] = e; });
    check(committedLoc.entries.length === N + 1 && committedLocMap['custom_1'] && committedLocMap['custom_1'].zh === '界面测试词条' && committedLocMap['潮流手办'].zh === '潮流手办·改' && committedLocMap['潮流手办'].en === 'Designer Toys v2' && committedCfg.upgrades[0].step === 0.06 && committedCfg.consumables[0].name === '狂热幸运券 ·改', '浏览器：提交内容含 custom_1 / 共享类别新 zh+en / step 0.06 / fever 改名');
    check(committedCfg.rarities[0].accent === '#AA11BB' && committedCfg.rarities[0].baseWeight === 80 && committedCfg.rarities[0].priceWeightExponent === 0.5 && Object.keys(committedCfg.rarities[0]).join(',') === RARITY_FIELDS, '浏览器：提交的 game-config 含星级表新值（#AA11BB / 80 / 0.5，rareness 字段顺序正确）');
    const msgAfter = await page.$eval('#commit-message', (el) => el.value);
    check(/^配表更新 \d{4}-\d{2}-\d{2} \d{2}:\d{2}$/.test(msgAfter) && msgAfter !== msg, '浏览器：提交成功后提交说明重置为新的默认「配表更新 …」', msgAfter);
    check((await page.$eval('#btn-commit', (el) => el.disabled)) === true, '浏览器：无变更时「提交到 Git」禁用');
    // 提交后隐藏集合仍保持（仍在本地化页）
    const rkAfterCommit = await renderedLocKeys();
    check(rkAfterCommit.length === G + 1 && hiddenKeys.every(function (k) { return rkAfterCommit.indexOf(k) < 0; }) && (await evalText('#count-localization')) === String(G + 1) && (await evalText('#load-state')).includes('本地化 305（表内 159 / 通用 146）'), '浏览器：提交后本地化页仍只显示 146 条通用词条（隐藏 159 保持）');
    await snap('browser-committed.png');

    // ===================== 校验错误跳转：隐藏绑定词的错误 → owning 表单元格 =====================
    await clickTab('items', 48);
    // 1) 清空物品名：localization 隐藏行的「中文文本不能为空」错误必须映射到 items[0].name
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '', ['change']);
    await sleep(280);
    check((await evalText('#validation-count')).includes('项错误'), '浏览器：清空物品名 → 出现校验错误');
    const errTargets1 = await page.evaluate(function () {
      return Array.from(document.querySelectorAll('.validation-link')).map(function (b) {
        return { table: b.dataset.errTable, index: b.dataset.errIndex, field: b.dataset.errField, text: b.textContent };
      });
    });
    check(errTargets1.some(function (t) { return t.table === 'items' && t.index === '0' && t.field === 'name' && t.text.indexOf('中文名不能为空') >= 0; }), '浏览器：清空物品名 → items 表字段错误可点击（items[0].name）');
    check(errTargets1.some(function (t) { return t.table === 'items' && t.index === '0' && t.field === 'name' && t.text.indexOf('本地化表') >= 0; }), '浏览器：隐藏 loc 行的「中文文本不能为空」错误已映射到 items[0].name（不指向隐藏行）');
    check(!errTargets1.some(function (t) { return t.table === 'localization'; }), '浏览器：清空物品名的全部错误链接均映射到表字段，无 localization 隐藏行死链');
    const clickedErr1 = await page.evaluate(function () {
      const b = Array.from(document.querySelectorAll('.validation-link')).find(function (x) { return x.textContent.indexOf('本地化表') >= 0 && x.textContent.indexOf('中文文本不能为空') >= 0; });
      if (!b) return false;
      b.click(); return true;
    });
    await sleep(300);
    const actErr1 = await activeInfo();
    check(clickedErr1 && actErr1 && actErr1.table === 'items' && actErr1.index === '0' && actErr1.field === 'name' && actErr1.flash === true, '浏览器：点击隐藏 loc 行错误 → 聚焦/闪烁 items[0].name（非死链）', JSON.stringify(actErr1));
    check((await page.$eval('#tab-items', (el) => el.classList.contains('is-active'))) === true, '浏览器：错误跳转后仍在物品表');

    // 2) 中文重复：隐藏行两条 duplicate 错误都映射到 owning 表单元格
    const dupZh = await page.$eval('[data-table="items"][data-index="1"][data-field="name"]', (el) => el.value);
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', dupZh, ['change']);
    await sleep(300);
    const errTargets2 = await page.evaluate(function () {
      return Array.from(document.querySelectorAll('.validation-link')).filter(function (b) { return b.textContent.indexOf('中文文本重复') >= 0; }).map(function (b) {
        return { table: b.dataset.errTable, index: b.dataset.errIndex, field: b.dataset.errField, text: b.textContent };
      });
    });
    // 校验器的“中文文本重复”报在后出现的那一行（这里为蓝釉招财猫）；隐藏行错误必须映射到 owning 表单元格（items[?].name）
    check(errTargets2.length >= 1 && errTargets2.every(function (t) { return t.table === 'items' && t.field === 'name' && (t.index === '0' || t.index === '1'); }) && !errTargets2.some(function (t) { return t.table === 'localization'; }),
      '浏览器：中文重复（隐藏 loc 行）→ 错误映射到 owning items[?].name，无 localization 死链', JSON.stringify(errTargets2.map(function (t) { return t.table + '[' + t.index + '].' + t.field; })));
    const err2Target = errTargets2[0] || { table: '', index: '' };
    const clickedErr2 = await page.evaluate(function (idx) {
      const b = Array.from(document.querySelectorAll('.validation-link')).find(function (x) { return x.textContent.indexOf('中文文本重复') >= 0 && x.dataset.errTable === 'items' && x.dataset.errIndex === idx; });
      if (!b) return false;
      b.click(); return true;
    }, err2Target.index);
    await sleep(300);
    const actErr2 = await activeInfo();
    check(clickedErr2 && actErr2 && actErr2.table === 'items' && actErr2.index === err2Target.index && actErr2.field === 'name' && actErr2.flash === true, '浏览器：点击重复中文的错误 → 聚焦/闪烁 owning items[' + err2Target.index + '].name（非死链）', JSON.stringify(actErr2));
    const dlgAfterErr = await reloadClean();
    check(dlgAfterErr === 1, '浏览器：错误编辑后重新载入弹出确认框');
    check((await evalText('#validation-count')) === '通过', '浏览器：放弃错误编辑重新载入 → 校验恢复通过');

    // 3) 校验通过后：编辑物品名 → 点击侧栏 localization.zh（绑定词）→ 映射到 items[0].name；不跳隐藏行
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '复古游戏卡带·改2', ['change']);
    await sleep(320);
    const boundRefIdx = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '复古游戏卡带'; }); });
    const clickRes = await page.evaluate(function (idx) {
      const sel = '.diff-item[data-diff-table="localization"][data-diff-index="' + idx + '"][data-diff-field="zh"]';
      const el = document.querySelector(sel);
      if (!el) return null;
      const bound = el.getAttribute('data-diff-bound');
      el.click();
      return bound;
    }, boundRefIdx);
    await sleep(350);
    check(clickRes === '1', '浏览器：编辑物品名后侧栏 localization.zh diff 存在并标记「由表同步」');
    const actSide = await activeInfo();
    check(actSide && actSide.table === 'items' && actSide.index === '0' && actSide.field === 'name' && actSide.flash === true, '浏览器：点击绑定词 localization.zh 侧栏项 → 聚焦/闪烁 items[0].name（不跳隐藏行）', JSON.stringify(actSide));
    check((await evalText('#toast')).includes('由物品表管理') && (await evalText('#toast')).includes('items[0].name'), '浏览器：绑定词侧栏跳转 toast 指出由物品表管理 / items[0].name');
    check((await count('#git-diff-list .diff-sync-tag')) >= 1 && (await count('#git-diff-list .diff-item[data-diff-bound="1"]')) >= 1 && (await count('#git-diff-list .diff-sync-tag')) === (await count('#git-diff-list .diff-item[data-diff-bound="1"]')), '浏览器：侧栏绑定 loc diff 标「由表同步」仍可点击（当前 items.name + loc.zh 共 1 条由表同步）');
    const dlgSide = await reloadClean();
    check(dlgSide === 1, '浏览器：侧栏跳转测试后重新载入确认并重置');

    // 4) 价格错误（非隐藏行）+ 重载确认 + 隐藏集合保持
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '99999999', ['input']);
    await sleep(260);
    check((await evalText('#validation-list')).includes('价格带重叠') && (await evalText('#validation-count')).includes('项错误'), '浏览器：非法价格 → 校验错误列表显示价格带重叠');
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="basePrice"]', (el) => el.classList.contains('is-invalid') && el.getAttribute('aria-invalid') === 'true' && el.classList.contains('is-uncommitted'))) === true, '浏览器：非法字段标红（is-invalid / aria-invalid）且可叠加未提交高亮');
    check((await page.$eval('#btn-save', (el) => el.disabled)) === true && (await page.$eval('#btn-commit', (el) => el.disabled)) === true, '浏览器：校验未通过时保存/提交按钮都禁用');
    const dlgBefore2 = dialogMessages.length;
    await page.click('#btn-reload');
    await waitState(function () {
      const s = window.__configEditor.getState();
      return s && String(s.items[0].basePrice) === '4660' && !window.__configEditor.isDirty();
    }, null);
    check(dialogMessages.length === dlgBefore2 + 1 && dialogMessages[dialogMessages.length - 1].includes('未保存'), '浏览器：非法编辑后重新载入弹出确认框');
    check((await evalText('#validation-count')) === '通过' && (await evalText('#dirty-state')).includes('与磁盘一致'), '浏览器：放弃修改重新载入 → 校验恢复通过、与磁盘一致');
    await clickTab('items', 48);
    check((await page.$eval('[data-table="items"][data-index="0"][data-field="basePrice"]', (el) => el.value)) === '4660', '浏览器：重新载入恢复磁盘值 basePrice=4660');
    check((await page.$eval('[data-table="items"][data-index="2"][data-field="category"]', (el) => el.value)) === '潮流手办·改' && (await page.$eval('[data-table="items"][data-index="13"][data-field="category"]', (el) => el.value)) === '潮流手办·改', '浏览器：重新载入后共享类别两行仍为 潮流手办·改（绑定同一 key）');
    check((await page.$eval('[data-table="items"][data-index="2"][data-field="category"]', (el) => el.title)).includes('同 key 共 2 处引用'), '浏览器：重新载入后共享类别 title 仍标注 2 处引用');
    check((await evalText('#git-change-count')) === '0' && (await evalText('#git-empty')).includes('与 HEAD 一致'), '浏览器：重新载入后相对已提交 HEAD 仍为 0 变更');
    const finalRarity = await page.evaluate(function () { const s = window.__configEditor.getState(); return s.rarities[0].accent + '|' + s.rarities[0].baseWeight + '|' + s.rarities[0].priceWeightExponent; });
    check(finalRarity === '#AA11BB|80|0.5', '浏览器：提交后重新载入，星级表 accent/baseWeight/指数从磁盘恢复为 #AA11BB / 80 / 0.5', finalRarity);
    await clickTab('rarities', 4);
    check((await page.$eval('[data-table="rarities"][data-index="0"][data-field="accent"]', (el) => el.value)) === '#AA11BB' && (await page.$eval('[data-table="rarities"][data-index="0"][data-field="baseWeight"]', (el) => el.value)) === '80' && (await evalText('[data-rarity-prob="0"]')) === '68.966%', '浏览器：重新载入后星级表 UI 保留 accent #AA11BB / baseWeight 80 / 基础星级概率 68.966%');
    await clickTab('items', 48);
    check((await evalText('[data-item-prob="0"]')) === probAfterWeight2, '浏览器：重新载入后物品表基础概率列仍按已保存星级表显示 ' + probAfterWeight2);
    // 重新载入后：本地化页仍只显示 146 条通用（隐藏集合保持）
    await clickTab('localization', G + 1);
    const rkFinal = await renderedLocKeys();
    check(rkFinal.length === G + 1 && hiddenKeys.every(function (k) { return rkFinal.indexOf(k) < 0; }) && rkFinal.indexOf('潮流手办') < 0 && rkFinal.indexOf('巨型钛金爪·改') < 0 && rkFinal.indexOf('狂热幸运券 ·改') < 0 && (await evalText('#count-localization')) === String(G + 1), '浏览器：最终重新载入后本地化页仍只显示 146 条通用词条；隐藏 159 / 共享词条保持隐藏');
    const lsFinal = await page.evaluate(function () { const s = window.__configEditor.getState(); const ls = window.ConfigCore.locStats(s); return ls.total + '|' + ls.bound + '|' + ls.generic + '|' + ls.visibleIndexes.length; });
    check(lsFinal === '305|159|146|146', '浏览器：最终 locStats = 总 305 / 绑定 159 / 通用 146 / 可见 146', lsFinal);
    check((await evalText('#loc-filter-count')).includes('146 / 146') && (await evalText('#loc-filter-count')).includes('表内已隐藏 159'), '浏览器：最终筛选计数 146/146 通用 · 隐藏 159');
    await setVal('#loc-filter', '潮流手办', ['input']);
    await sleep(260);
    check((await locRowCount()) === 0 && (await evalText('#table-host .loc-empty-row')).includes('已隐藏'), '浏览器：提交/重载后按共享 key「潮流手办」筛选仍 0 条并提示表内词条已隐藏');
    await setVal('#loc-filter', '', ['input']);
    await sleep(220);
    await clickTab('items', 48);
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 0; el.scrollTop = 0; });
    await sleep(200);
    await snap('browser-items-final.png');

    check(pageErrors.length === 0, '浏览器：无 pageerror / console error / 失败请求', pageErrors.slice(0, 5).join(' | '));
    notes.push('浏览器截图：' + shots.join(', '));
  } catch (e) {
    check(false, '浏览器冒烟流程异常', e && e.stack ? e.stack.split('\n').slice(0, 5).join(' | ') : String(e));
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


// ======================= 5b. 无头浏览器：物品新增 / 删除独立流程 =======================

async function browserItemFlow(tmpBase, ctx) {
  section('5b. 无头浏览器：新增物品（+3 本地化 / 概率 / 保存提交重载 / 删除自定义回 48）/ 强化道具无加行 / 内置不可删');
  if (NO_BROWSER) { skip('无头浏览器物品增删流程', '命令行指定 --no-browser'); return; }
  const puppeteer = loadPuppeteer();
  if (!puppeteer) { skip('无头浏览器物品增删流程', '找不到 puppeteer（可设置 PUPPETEER_MODULE）'); return; }
  const chromePath = findChrome();
  if (!chromePath) { skip('无头浏览器物品增删流程', '找不到 Chrome/Edge（可设置 CHROME_PATH）'); return; }

  const N = ctx.N;
  const repo = makeTempGitRepo(tmpBase, 'browser-items-repo');
  const p = projectPaths(repo);
  let server = null;
  let browser = null;
  try {
    server = await startServer(repo);
    browser = await puppeteer.launch({ executablePath: chromePath, headless: true, args: ['--no-sandbox', '--disable-setuid-sandbox', '--disable-dev-shm-usage', '--window-size=1600,1000'] });
    const page = await browser.newPage();
    await page.setViewport({ width: 1600, height: 1000 });
    const pageErrors = [];
    page.on('pageerror', function (e) { pageErrors.push('pageerror: ' + String(e && e.message ? e.message : e)); });
    page.on('console', function (msg) { if (msg.type() === 'error') pageErrors.push('console: ' + msg.text()); });
    page.on('requestfailed', function (req) { pageErrors.push('requestfailed: ' + req.url() + ' ' + (req.failure() ? req.failure().errorText : '')); });
    page.on('dialog', async function (dialog) { try { await dialog.accept(); } catch (e) { /* ignore */ } });
    const evalText = async function (selector) { return page.$eval(selector, function (el) { return el.textContent.trim(); }); };
    const count = async function (selector) { return page.$$eval(selector, function (els) { return els.length; }); };
    const setVal = async function (selector, value, events) {
      await page.$eval(selector, function (el, v, evs) {
        el.focus(); el.value = v;
        for (const type of evs) el.dispatchEvent(new Event(type, { bubbles: true }));
      }, value, events || ['input']);
      await sleep(180);
    };
    const clickTab = async function (tab, rows) {
      await page.click('#tab-' + tab);
      await page.waitForFunction(function (expected) {
        return document.querySelectorAll('#table-host tbody tr').length === expected;
      }, { timeout: 8000 }, rows);
      await sleep(150);
    };
    const info = async function () {
      return page.evaluate(function () {
        const s = window.__configEditor.getState();
        const ls = window.ConfigCore.locStats(s);
        return {
          items: s.items.length, loc: s.loc.length, total: ls.total, bound: ls.bound, generic: ls.generic,
          last: s.items[s.items.length - 1] ? JSON.parse(JSON.stringify(s.items[s.items.length - 1])) : null,
          keys: s.loc.map(function (e) { return e.key; }),
          valOk: window.__configEditor.getValidation().ok, dirty: window.__configEditor.isDirty()
        };
      });
    };
    let shotsCount = 0;
    const snap = async function (name) {
      fs.mkdirSync(EVIDENCE_DIR, { recursive: true });
      const file = path.join(EVIDENCE_DIR, name);
      await page.screenshot({ path: file });
      browserEvidence.push(path.relative(ROOT, file).replace(/\\/g, '/'));
      shotsCount++;
    };

    await page.goto(server.url, { waitUntil: 'domcontentloaded', timeout: 20000 });
    await page.waitForSelector('body[data-ready="true"]', { timeout: 20000 });
    await sleep(300);
    check((await evalText('#validation-count')) === '通过' && (await evalText('#count-items')) === '48' && (await evalText('#count-rarities')) === '4', '增删流程：初始加载 物品 48 / 星级 4 / 校验通过');
    check((await evalText('#table-footnote')).includes('1–200 条') && (await count('[data-action="delete-item"]')) === 48 && (await page.$$eval('[data-action="delete-item"]', function (els) { return els.every(function (e) { return e.disabled; }); })) === true, '增删流程：初始 48 个删除按钮全部禁用（内置 48 id 不可删）');
    check((await count('#btn-add-item')) === 1, '增删流程：物品表有「＋ 新增物品」按钮');

    // 强化表 / 道具表：无加行按钮，且有固定 id 原因说明
    await clickTab('upgrades', 6);
    check((await count('#btn-add-item')) === 0 && (await page.$eval('#table-tools', function (el) { return el.hidden; })) === true, '增删流程：强化表无「新增」按钮（工具区隐藏）');
    check((await evalText('#table-hint')).includes('固定 id') && (await evalText('#table-hint')).includes('不可新增 / 删除') && (await evalText('#table-hint')).includes('运行时按固定 id'), '增删流程：强化表说明写明固定 id 不可增删、运行时按固定 id / 效果实现');
    check((await evalText('#table-footnote')).includes('不可新增或删除') && (await evalText('#table-footnote')).includes('无加行 / 删除按钮'), '增删流程：强化表脚注写明不可新增或删除（无加行按钮）');
    await clickTab('consumables', 2);
    check((await count('#btn-add-item')) === 0 && (await page.$eval('#table-tools', function (el) { return el.hidden; })) === true, '增删流程：道具表无「新增」按钮（工具区隐藏）');
    check((await evalText('#table-hint')).includes('固定 id') && (await evalText('#table-hint')).includes('不可新增 / 删除') && (await evalText('#table-hint')).includes('运行时按固定 id'), '增删流程：道具表说明写明固定 id 不可增删、运行时按固定 id / 效果实现');
    check((await evalText('#table-footnote')).includes('不可新增或删除') && (await evalText('#table-footnote')).includes('无加行 / 删除按钮'), '增删流程：道具表脚注写明不可新增或删除（无加行按钮）');
    await clickTab('items', 48);

    // 新增物品
    await page.click('#btn-add-item');
    await page.waitForFunction(function () { return document.querySelectorAll('#table-host tbody tr').length === 49; }, { timeout: 8000 });
    await sleep(300);
    let inf = await info();
    check(inf.items === 49 && inf.last && inf.last.id === 'i313' && inf.last.rarity === 3 && inf.last.basePrice === 10205 && inf.last.glyph === 'cassette', '增删流程：点击＋新增物品 → 49 行，新行 i313 / 3★ / basePrice 10205 / glyph cassette', JSON.stringify(inf.last));
    check(inf.last && inf.last.nameKey === 'custom_1' && inf.last.categoryKey === 'custom_2' && inf.last.descKey === 'custom_3' && inf.loc === N + 3 && inf.total === 307 && inf.bound === 162 && inf.generic === 145, '增删流程：自动新增 3 条绑定自定义本地化（custom_1/2/3）→ 307 / 表内 162 / 通用 145');
    check(inf.valOk === true && inf.dirty === true, '增删流程：新增后校验立即通过、状态为未保存修改');
    check((await page.$eval('[data-table="items"][data-index="48"][data-field="name"]', function (el) { return el.value; })) === '新物品 1' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="category"]', function (el) { return el.value; })) === '新类别 1' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="desc"]', function (el) { return el.value; })) === '新物品 1 的占位描述。', '增删流程：新行中文名/类别/描述显示默认值（新物品 1 / 新类别 1 / 占位描述）');
    check((await page.$eval('[data-table="items"][data-index="48"][data-field="nameEn"]', function (el) { return el.value; })) === 'New Item 1' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="categoryEn"]', function (el) { return el.value; })) === 'New Category 1' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="descEn"]', function (el) { return el.value; })) === 'Placeholder description for New Item 1.', '增删流程：新行 English name/category/description 非空默认值正确');
    check((await page.$eval('[data-action="delete-item"][data-index="48"]', function (el) { return el.disabled; })) === false, '增删流程：新增行右侧删除按钮可用');
    const probNew = await page.evaluate(function () {
      const Core = window.ConfigCore; const s = window.__configEditor.getState(); const pm = Core.probabilityModel(s);
      return { text: Core.formatProbability(pm.items[48].probability), count3: pm.rarities[3].count, sum: pm.items.reduce(function (a, x) { return a + x.probability; }, 0) };
    });
    check(probNew.text === (await evalText('[data-item-prob="48"]')) && probNew.text !== '—' && probNew.count3 === 13 && Math.abs(probNew.sum - 1) < 1e-12, '增删流程：新物品显示基础概率 ' + probNew.text + '，3★ 件数 12→13，总概率 = 1');
    await snap('browser-items-added.png');

    // 编辑新增物（名称 / English / basePrice / glyph），概率实时刷新
    await setVal('[data-table="items"][data-index="48"][data-field="name"]', '新物品 1·改', ['change']);
    await sleep(240);
    await setVal('[data-table="items"][data-index="48"][data-field="nameEn"]', 'New Item One Custom', ['input']);
    await setVal('[data-table="items"][data-index="48"][data-field="basePrice"]', '10400', ['input']);
    await sleep(240);
    await setVal('[data-table="items"][data-index="48"][data-field="glyph"]', 'cat', ['input']);
    const afterEdit = await page.evaluate(function () {
      const Core = window.ConfigCore; const s = window.__configEditor.getState(); const pm = Core.probabilityModel(s);
      return { text: Core.formatProbability(pm.items[48].probability), valOk: window.__configEditor.getValidation().ok, dirty: window.__configEditor.isDirty() };
    });
    check((await evalText('[data-item-prob="48"]')) === afterEdit.text && afterEdit.text !== probNew.text && afterEdit.valOk === true, '增删流程：新增物 basePrice 10205→10400 → 基础概率实时刷新 ' + afterEdit.text + '、校验通过', JSON.stringify(afterEdit));
    check((await page.$eval('[data-table="items"][data-index="48"][data-field="name"]', function (el) { return el.value; })) === '新物品 1·改' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="nameEn"]', function (el) { return el.value; })) === 'New Item One Custom' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="glyph"]', function (el) { return el.value; })) === 'cat', '增删流程：新增物可编辑（中文名 / English name / glyph 在表格中更新）');

    // 保存 → catalog 49 / localization 307 / accent-sub 派生
    await page.click('#btn-save');
    await page.waitForFunction(function () {
      const el = document.getElementById('save-summary');
      return el && el.textContent.includes('已保存') && !window.__configEditor.isDirty();
    }, { timeout: 20000 });
    await sleep(320);
    const sumText = await evalText('#save-summary');
    check(sumText.includes('物品 49') && sumText.includes('星级 4') && sumText.includes('本地化 307 条'), '增删流程：保存摘要 物品 49 / 星级 4 / 本地化 307 条', sumText);
    const cat49 = readJson(p.catalog), loc307 = readJson(p.localization), cfgAfterAdd = readJson(p.config);
    check(cat49.items.length === 49 && loc307.entries.length === 307, '增删流程：保存回工程 → catalog 49 条 / localization 307 条');
    const lastDisk = cat49.items[48] || {};
    check(lastDisk.id === 'i313' && lastDisk.rarity === 3 && lastDisk.name === '新物品 1·改' && lastDisk.category === '新类别 1' && lastDisk.desc === '新物品 1 的占位描述。' && lastDisk.basePrice === 10400 && lastDisk.glyph === 'cat', '增删流程：catalog 第 49 条落盘 id/name/category/desc/basePrice/glyph 正确', JSON.stringify(lastDisk));
    check(lastDisk.accent === '#6FA8A0' && lastDisk.sub === '#3F6F68' && Object.keys(lastDisk).join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', '增删流程：catalog 新增项 accent/sub 由星级表派生（#6FA8A0 / #3F6F68）且正好 9 字段');
    check(loc307.entries.filter(function (e) { return ['custom_1', 'custom_2', 'custom_3'].indexOf(e.key) >= 0; }).every(function (e) { return e.en.trim() !== ''; }) &&
      loc307.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '新物品 1·改' && e.en === 'New Item One Custom'; }), '增删流程：localization 307 条含 custom_1/2/3 绑定词条（custom_1 同步新名），英文非空');
    const diskState = Core.hydrateRaw(cat49, cfgAfterAdd, loc307, ctx.man.keys, null, ctx.mem, ctx.itemMan.ids);
    check(Core.locStats(diskState).bound === 162 && Core.locStats(diskState).generic === 145 && Core.validateWorkspace(diskState).ok, '增删流程：落盘状态 表内绑定 162 / 通用 145 / 校验通过');
    // 提交到 Git → 重载仍保留
    await setVal('#commit-message', '配表更新 2026-12-26 16:30 · 新增自定义物品', ['input']);
    await page.click('#btn-commit');
    await page.waitForFunction(function () { const d = window.__configEditor.getDiff(); return d.count === 0 && !window.__configEditor.isDirty(); }, { timeout: 20000 });
    await sleep(300);
    const headAfterAdd = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    const headCat = JSON.parse(execFileSync('git', ['-C', repo, 'show', 'HEAD:' + DATA_RELS[0]]).toString('utf8'));
    check(headCat.items.length === 49 && headCat.items[48].id === 'i313' && headCat.items[48].accent === '#6FA8A0', '增删流程：提交到 Git 的 catalog 含第 49 件 i313（accent 派生 #6FA8A0）');
    await page.click('#btn-reload');
    await page.waitForFunction(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, { timeout: 15000 });
    await sleep(300);
    inf = await info();
    check(inf.items === 49 && inf.loc === 307 && inf.total === 307 && inf.bound === 162 && inf.generic === 145 && inf.valOk === true, '增删流程：提交后重新载入 → 49 / 307 / 绑定 162 / 通用 145 保留');
    check((await evalText('#count-items')) === '49' && (await evalText('#load-state')).includes('物品 49') && (await evalText('#load-state')).includes('本地化 307（表内 162 / 通用 145）'), '增删流程：重载后页签 49 / 载入摘要 物品 49 / 本地化 307（表内 162 / 通用 145）');
    check((await page.$eval('[data-table="items"][data-index="48"][data-field="name"]', function (el) { return el.value; })) === '新物品 1·改' &&
      (await page.$eval('[data-table="items"][data-index="48"][data-field="nameEn"]', function (el) { return el.value; })) === 'New Item One Custom' &&
      (await page.$eval('[data-action="delete-item"][data-index="48"]', function (el) { return el.disabled; })) === false, '增删流程：重载后新增物与编辑值保留，且删除按钮仍可用');

    // 删除自定义物品 → 48 / 304
    await page.click('[data-action="delete-item"][data-index="48"]');
    await page.waitForFunction(function () { return document.querySelectorAll('#table-host tbody tr').length === 48; }, { timeout: 8000 });
    await sleep(300);
    inf = await info();
    check(inf.items === 48 && inf.loc === N && inf.total === 304 && inf.bound === 159 && inf.generic === 145 && inf.valOk === true, '增删流程：点击新增行右侧删除 → 48 件 / localization 307→304 / 绑定 159 / 通用 145，校验通过');
    check(inf.keys.indexOf('custom_1') < 0 && inf.keys.indexOf('custom_3') < 0 && inf.keys.length === 304, '增删流程：删除自定义物品同时清理它独占的 custom_1/2/3（304 条）');
    check((await evalText('#toast')).includes('已删除自定义物品 i313'), '增删流程：删除后 toast 提示已删除自定义物品 i313');
    check((await count('[data-action="delete-item"]')) === 48 && (await page.$$eval('[data-action="delete-item"]', function (els) { return els.every(function (e) { return e.disabled; }); })) === true, '增删流程：删除后只剩 48 个内置物品，删除按钮全部禁用');
    await page.click('#btn-save');
    await page.waitForFunction(function () { const el = document.getElementById('save-summary'); return el && el.textContent.includes('物品 48') && !window.__configEditor.isDirty(); }, { timeout: 20000 });
    await sleep(320);
    const cat48 = readJson(p.catalog), loc304 = readJson(p.localization);
    check(cat48.items.length === 48 && loc304.entries.length === 304 && !loc304.entries.some(function (e) { return ['custom_1', 'custom_2', 'custom_3'].indexOf(e.key) >= 0; }), '增删流程：删除后保存落盘 catalog 48 / localization 304，custom_1/2/3 已清理');
    await page.click('#btn-reload');
    await page.waitForFunction(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, { timeout: 15000 });
    await sleep(300);
    check((await count('#table-host tbody tr')) === 48 && (await evalText('#count-items')) === '48' && (await evalText('#load-state')).includes('本地化 304（表内 159 / 通用 145）'), '增删流程：删除后重新载入 → 48 件 / 本地化 304（表内 159 / 通用 145）');
    check(pageErrors.length === 0, '增删流程：无 pageerror / console error / 失败请求', pageErrors.slice(0, 5).join(' | '));
    notes.push('增删流程浏览器截图：browser-items-added.png（共 ' + shotsCount + ' 张）');
  } catch (e) {
    check(false, '浏览器物品增删流程异常', e && e.stack ? e.stack.split('\n').slice(0, 5).join(' | ') : String(e));
    try {
      if (browser) {
        const pages = await browser.pages();
        if (pages && pages[0]) {
          fs.mkdirSync(EVIDENCE_DIR, { recursive: true });
          await pages[0].screenshot({ path: path.join(EVIDENCE_DIR, 'browser-items-failure.png') });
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
  console.log('亿万娃娃屋 · 配表工坊验证 v0.2.6（' + new Date().toISOString() + '）');
  console.log('工程根目录：' + ROOT);
  console.log('Python：' + PYTHON + '   Node：' + process.version);
  const realBefore = realHashes();
  const realHeadBefore = realGitHead();
  let tmpBase = null;
  let fatal = null;
  try {
    tmpBase = fs.mkdtempSync(path.join(os.tmpdir(), 'catch-doll-config-editor-verify-'));
    console.log('临时目录：' + tmpBase);
    const ctx = await baselineTests(realBefore, realHeadBefore);
    ctx.realHashes = { catalog: realBefore.catalog, config: realBefore.config, localization: realBefore.localization };
    await pureLogicTests(ctx);
    await fixtureTests(tmpBase);
    await httpTests(tmpBase, ctx);
    await browserSmoke(tmpBase, ctx);
    await browserItemFlow(tmpBase, ctx);
  } catch (e) {
    fatal = e;
    failed++;
    records.push({ ok: false, name: '主流程未捕获异常', detail: String(e && e.stack ? e.stack : e) });
    console.error('\n主流程异常：' + (e && e.stack ? e.stack : e));
  } finally {
    const realAfter = realHashes();
    const realHeadAfter = realGitHead();
    section('6. 真实文件未被测试改动 & 真实仓库未被提交 & 清理');
    check(sameHashes(realBefore, realAfter), '真实 catalog.json / game-config.json / localization.json 哈希与验证前一致');
    check(realBefore.manifest === realAfter.manifest && realBefore.memory === realAfter.memory && realBefore.itemManifest === realAfter.itemManifest, '真实 tools/config-editor/builtin-keys.json / builtin-item-ids.json / translation-memory.json 哈希与验证前一致');
    check(realHeadAfter === realHeadBefore, '真实仓库 HEAD 未被验证改动（未代用户提交；真实未提交修改保持原状）', realHeadBefore + ' → ' + realHeadAfter);
    if (tmpBase) {
      if (KEEP_TEMP) { notes.push('临时副本保留：' + tmpBase); console.log('临时副本保留（--keep-temp）：' + tmpBase); }
      else { try { fs.rmSync(tmpBase, { recursive: true, force: true }); console.log('已清理临时副本目录'); } catch (e) { console.log('清理临时目录失败（可忽略）：' + e); } }
    }
  }

  console.log('\n===== 汇总 =====');
  console.log('通过 ' + passed + ' · 失败 ' + failed + ' · 跳过 ' + skipped + ' · 总计 ' + records.length);
  notes.forEach(function (n) { console.log('备注：' + n); });
  browserEvidence.forEach(function (b) { console.log('截图：' + b); });
  const report = {
    generatedAt: new Date().toISOString(),
    root: ROOT,
    node: process.version,
    python: PYTHON,
    version: '0.2.6',
    args: ARGS,
    passed: passed,
    failed: failed,
    skipped: skipped,
    total: records.length,
    fatal: fatal ? String(fatal && fatal.stack ? fatal.stack : fatal) : null,
    notes: notes,
    browserEvidence: browserEvidence,
    realFileHashes: realBefore,
    realGitHeadBefore: realHeadBefore,
    realGitHeadAfter: realGitHead(),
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
