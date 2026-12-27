#!/usr/bin/env node
// 亿万娃娃屋 · 配表工坊 · 验证脚本（v0.2.16）
// 用法：
//   node tools/config-editor/verify.cjs                # 全部验证（含无头浏览器冒烟，若本机可用）
//   node tools/config-editor/verify.cjs --no-browser   # 跳过无头浏览器
//   node tools/config-editor/verify.cjs --keep-temp    # 保留临时目录便于排查
//
// 覆盖：稳定 fixture 基线（evidence/fixtures/base48 的 48 件 c72aa94 快照，自包含不依赖真实数据后续修改）；
//       纯逻辑校验/编辑/同步/diff/glyph 占位/概率/增删物品；迁移与提取脚本夹具；临时 Git 仓库 + 临时 bare remote 上的
//       HTTP 保存/按表提交/自动 push 成功·失败·重试；无 Git 降级；无头浏览器（提交弹窗/推送状态/右键/glyph/AI mock/截图）。
// 所有写入仅发生在系统临时目录副本；绝不向真实工程 POST、绝不提交/推送真实仓库；验证前后比较真实工程文件哈希与真实 HEAD。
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
// 稳定 fixture（base48-categories：由 base48 快照迁移为 v0.2.12 新 schema：48 件 / 50 类别 / 270 本地化）：验证不依赖真实数据/真实 HEAD。
// 旧 schema 快照仍保留在 evidence/fixtures/base48（只作历史兼容回归，不再是主 fixture）。
const FIXTURE_BASE = path.join(HERE, 'evidence', 'fixtures', 'base48-categories');
const ACTUAL = {
  catalog: path.join(ROOT, DATA_RELS[0]),
  config: path.join(ROOT, DATA_RELS[1]),
  localization: path.join(ROOT, DATA_RELS[2])
};
const REAL = {
  catalog: path.join(FIXTURE_BASE, DATA_RELS[0]),
  config: path.join(FIXTURE_BASE, DATA_RELS[1]),
  localization: path.join(FIXTURE_BASE, DATA_RELS[2]),
  manifest: path.join(HERE, 'builtin-keys.json'),
  memory: path.join(HERE, 'translation-memory.json'),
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
  { id: 'gold_bless', name: '神娃点金脉冲', tag: 'GOLD', desc: '升级24只普通娃娃', baseCost: 28000 }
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
  // 稳定 fixture（c72aa94 快照）的对应文件字节；不再是真实仓库 HEAD（用户数据可能继续变化）。
  return fs.readFileSync(path.join(FIXTURE_BASE, rel));
}
function realGitHead() {
  try { return runGitText(ROOT, ['rev-parse', 'HEAD']).stdout; } catch (e) { return ''; }
}
function realHashes() {
  return {
    catalog: hashFile(ACTUAL.catalog), config: hashFile(ACTUAL.config),
    localization: hashFile(ACTUAL.localization), manifest: hashFile(REAL.manifest), memory: hashFile(REAL.memory),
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

// 为临时仓库创建临时 bare remote 并配置 upstream=origin/<branch>（等价 clone 出带 origin 的仓库）。
// 只在系统临时目录内操作，绝不涉及真实 origin。
function attachBareRemote(repo, bareName) {
  const bare = path.join(path.dirname(repo), (bareName || (path.basename(repo) + '-bare')) + '.git');
  if (fs.existsSync(bare)) fs.rmSync(bare, { recursive: true, force: true });
  let r = runGitText(repo, ['clone', '--bare', '-q', repo, bare]);
  if (r.code !== 0) throw new Error('创建临时 bare remote 失败：' + r.stderr);
  r = runGitText(repo, ['remote', 'add', 'origin', bare]);
  if (r.code !== 0) throw new Error('临时仓库 remote add origin 失败：' + r.stderr);
  r = runGitText(repo, ['push', '-q', '-u', 'origin', 'HEAD']);
  if (r.code !== 0) throw new Error('临时仓库配置 upstream 失败：' + r.stderr);
  return bare;
}
function bareOf(repo) { return path.join(path.dirname(repo), path.basename(repo) + '-bare.git'); }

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
  attachBareRemote(repo, name + '-bare');
  return repo;
}
function currentDiskState(repoDir, builtinKeys, memory) {
  const p = projectPaths(repoDir);
  return Core.hydrateRaw(readJson(p.catalog), readJson(p.config), readJson(p.localization), builtinKeys, null, memory);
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

function startServer(projectRoot, extraEnv) {
  return new Promise(function (resolve, reject) {
    const script = path.join(HERE, 'serve.py');
    const child = spawn(PYTHON, [script, '--root', projectRoot, '--port', '0'], {
      cwd: HERE,
      env: Object.assign({}, process.env, { PYTHONIOENCODING: 'utf-8', PYTHONUTF8: '1', CONFIG_EDITOR_AI_MOCK: '1', CONFIG_EDITOR_AI_MOCK_FAIL: '' }, extraEnv || {}),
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
  section('1. 新 schema 稳定 fixture：类别表 / 物品 categoryId / 去类别 loc / 迁移后结构 / 静态');
  const catText = fs.readFileSync(REAL.catalog, 'utf8');
  const cfgText = fs.readFileSync(REAL.config, 'utf8');
  const locText = fs.readFileSync(REAL.localization, 'utf8');
  const memText = fs.readFileSync(REAL.memory, 'utf8');
  const cat = JSON.parse(catText);
  const cfg = JSON.parse(cfgText);
  const loc = JSON.parse(locText);
  const man = readJson(REAL.manifest);
  const mem = JSON.parse(memText);
  const N = loc.entries.length;

  check(cat.items.length === 48 && cfg.upgrades.length === 6 && cfg.consumables.length === 2 && Array.isArray(cfg.categories) && cfg.categories.length === 50, '新 schema fixture 条目数：物品 48 / 类别 50 / 强化 6 / 道具 2');
  check(loc.entries.length === 270, 'localization.json 为 270 条（304 − 47 类别词条）', '实际 ' + loc.entries.length);
  check(loc.entries.every(function (e) { return Object.keys(e).join(',') === 'key,zh,en' && typeof e.key === 'string' && typeof e.zh === 'string' && typeof e.en === 'string'; }), 'localization 每条恰好 key/zh/en 三个字符串字段');
  check(new Set(loc.entries.map(function (e) { return e.key; })).size === 270 && new Set(loc.entries.map(function (e) { return e.zh; })).size === 270, '270 个稳定 key / zh 唯一');
  check(Array.isArray(man.keys) && man.keys.length === 158, 'builtin-keys.json 158 个通用 key 保持不变', '实际 ' + (man.keys || []).length);
  const cats = cfg.categories;
  check(Object.keys(cfg).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && cfg.expectedAmount === 1, 'game-config.json 顶层顺序 expectedAmount,categories,rarities,upgrades,consumables（预期金额 1 亿）', Object.keys(cfg).join(','));
  check(cats[0].id === 'cat_001' && cats[0].zh === '怀旧潮玩' && cats[0].en === 'Retro Toys' && cats[49].id === 'cat_050' && cats[49].zh === '历史遗物' && cats[49].en === 'Historical Relic', 'categories 顺序 cat_001..cat_050（首 怀旧潮玩/Retro Toys，末 历史遗物/Historical Relic）');
  check(cats.every(function (c) { return Object.keys(c).join(',') === 'id,zh,en' && /^cat_\d{3}$/.test(c.id) && c.zh.trim() !== '' && c.en.trim() !== ''; }), 'categories 每行恰好 id,zh,en（非空）');
  check(new Set(cats.map(function (c) { return c.id; })).size === 50 && new Set(cats.map(function (c) { return c.zh; })).size === 50, 'categories id / zh 各 50 唯一');
  check(cat.items.every(function (it) { return Object.keys(it).join(',') === ['id', 'rarity', 'name', 'category', 'basePrice', 'price_unchanged', 'desc', 'glyph', 'accent', 'sub'].join(','); }) && cat.items.every(function (it) { return !Object.prototype.hasOwnProperty.call(it, 'categoryId') && !Object.prototype.hasOwnProperty.call(it, 'categoryKey'); }), 'catalog.json 仍只有 category=zh（无 categoryId / categoryKey），物品 48 件基础 10 字段（含 price_unchanged）');
  check(!fs.readFileSync(REAL.localization, 'utf8').includes('"key":"潮流手办"') && loc.entries.every(function (e) { return !cats.some(function (c) { return c.zh === e.zh || c.en === e.en; }); }), 'localization 已移除全部类别词条（含潮流手办；无类别中文/英文作为通用词残留）');
  check(cat.items.every(function (it) { return cats.some(function (c) { return c.zh === it.category; }); }), 'catalog 每件物品 category 文本都能在类别表 zh 找到（48/48）');
  check(EXPECTED_RARITIES.every(function (exp, i) { return JSON.stringify(cfg.rarities[i]) === JSON.stringify(exp); }) && cfg.upgrades.length === 6 && cfg.consumables.length === 2, 'rarities / upgrades / consumables 仍为 4 / 6 / 2 基线值');

  check(Core.ITEM_FIELDS.indexOf('price_unchanged') === 5 && cat.items.every(function (it) { return it.price_unchanged === false; }), '物品表含 price_unchanged 列；fixture 默认全部 false');
  const stReal = Core.hydrateRaw(cat, cfg, loc, man.keys, null, mem);
  const vReal = Core.validateWorkspace(stReal);
  check(vReal.ok && vReal.errors.length === 0, '新 schema 基线 validateWorkspace 通过（48/50/4/6/2/270）', JSON.stringify(vReal.errors.slice(0, 3)));
  check(stReal.categories.length === 50 && stReal.items[0].categoryId === 'cat_001' && stReal.items[2].categoryId === 'cat_003' && stReal.items[13].categoryId === 'cat_003' && !('categoryKey' in stReal.items[0]) && !('categoryKey' in stReal.items[2]), 'hydrate：items 按 categoryId 引用类别（i301 cat_001；i303/i404 同 cat_003 共享，无旧 categoryKey）');
  const lsReal = Core.locStats(stReal);
  check(lsReal.total === 270 && lsReal.bound === 112 && lsReal.generic === 158 && lsReal.visibleIndexes.length === 158, 'locStats：总 270 / 名称+描述绑定隐藏 112 / 通用可见 158', JSON.stringify({ total: lsReal.total, bound: lsReal.bound, generic: lsReal.generic }));
  check(lsReal.visibleIndexes.indexOf(Core.findLocIndexByKey(stReal, '开始游戏')) >= 0 && Core.findLocIndexByKey(stReal, '潮流手办') < 0 && lsReal.usage['潮流手办'] === undefined, '通用 开始游戏 可见；潮流手办 不再是 localization key');
  check(Object.keys(Core.locRefs(stReal)).every(function (k) { return (Core.locRefs(stReal)[k] || []).length === 1; }), '名称/描述 loc 无共享 key（共享类别迁移到 categoryId 后不再是 loc 共享）');
  const usageReal = Core.categoryUsage(stReal);
  check(usageReal['cat_001'] === 1 && usageReal['cat_003'] === 2 && usageReal['cat_013'] === undefined && usageReal['cat_025'] === undefined && usageReal['cat_050'] === undefined, '类别使用件数：cat_001=1、cat_003=2；cat_013/cat_025/cat_050 未使用（可删）');
  check(catText === Core.serializeCatalog(stReal) && cfgText === Core.serializeConfig(stReal) && locText === Core.serializeLocalization(stReal), '三份 fixture 与 Core 规范序列化逐字一致（catalog/config/localization）');
  check(JSON.parse(Core.serializeConfig(stReal)).categories.length === 50 && JSON.parse(Core.serializeCatalog(stReal)).items.every(function (it) { return it.category && !('categoryId' in it); }), '序列化：config 写 categories；catalog 只写 category 文本');

  // ---- price_unchanged：默认 false；true 时写盘/序列化/diff/回退；新增物品默认 false ----
  const pcGit = { available: true, baseline: { catalog: JSON.parse(catText), config: JSON.parse(cfgText), localization: JSON.parse(locText) } };
  const stPc = Core.hydrateRaw(JSON.parse(catText), JSON.parse(cfgText), JSON.parse(locText), man.keys, null, mem);
  check(stPc.items.every(function (it) { return it.price_unchanged === false; }), 'price_unchanged：缺省/默认全部 false');
  stPc.items[0].price_unchanged = true;
  const pcPl = Core.buildPayload(stPc);
  check(pcPl.catalog.items[0].price_unchanged === true && pcPl.catalog.items[1].price_unchanged === false, 'price_unchanged：payload 输出布尔值 true/false');
  const pcObj = JSON.parse(Core.serializeCatalog(stPc));
  check(pcObj.items[0].price_unchanged === true && pcObj.items[1].price_unchanged === false && Object.keys(pcObj.items[0])[5] === 'price_unchanged' && Object.keys(pcObj.items[0]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub', 'price_unchanged：serializeCatalog 写布尔值且位于 basePrice 后');
  const pcDiff = Core.computeDiff(stPc, pcGit);
  check(pcDiff.count === 1 && pcDiff.items[0].table === 'items' && pcDiff.items[0].field === 'price_unchanged' && pcDiff.items[0].oldValue === 'false' && pcDiff.items[0].newValue === 'true', 'price_unchanged：false→true 产生 items.price_unchanged 单独 1 项 diff');
  const pcInfo = Core.cellRevertInfo(stPc, pcGit, 'items', 0, 'price_unchanged');
  check(pcInfo.ok && pcInfo.changed && pcInfo.oldValue === false && pcInfo.newValue === true && pcInfo.fieldLabel.indexOf('price_unchanged') >= 0, 'price_unchanged：单元格回退信息 oldValue=false / newValue=true', JSON.stringify(pcInfo));
  const pcRev = Core.revertCell(stPc, pcGit, 'items', 0, 'price_unchanged');
  check(pcRev.ok && pcRev.changed && stPc.items[0].price_unchanged === false && Core.computeDiff(stPc, pcGit).count === 0, 'price_unchanged：单元格回退恢复 false，diff 归零');
  const stPcAdd = Core.hydrateRaw(JSON.parse(catText), JSON.parse(cfgText), JSON.parse(locText), man.keys, null, mem); const pcAddIdx = Core.addItem(stPcAdd);
  check(pcAddIdx === 48 && stPcAdd.items[pcAddIdx].price_unchanged === false, 'price_unchanged：新增物品默认 false');
  check(fs.readFileSync(path.join(HERE, 'editor.js'), 'utf8').includes('priceUnchangedSelectHtml') && fs.readFileSync(path.join(HERE, 'editor.js'), 'utf8').includes('data-field="price_unchanged"'), 'editor.js 物品表渲染 price_unchanged true/false 下拉列');

  check(Array.isArray(mem) && mem.length === 318, 'translation-memory.json 共 318 条', '实际 ' + mem.length + ' 条');
  const memMap = {}; mem.forEach(function (e) { memMap[e.zh] = e.en; });
  check(memMap[FEVER_OLD_ZH] === FEVER_OLD_EN && memMap[FEVER_KEY] === FEVER_EN, '翻译记忆保留 fever 旧/新词条');

  const exCheck = await runPython([path.join(HERE, 'extract-localization.py'), '--check', '--root', FIXTURE_BASE,
    '--main-cs', path.join(ROOT, 'Assets/Scripts/UI/GameLocalization.cs'),
    '--content-cs', path.join(ROOT, 'Assets/Scripts/UI/GameLocalization.Content.cs'),
    '--out', REAL.localization, '--manifest', REAL.manifest, '--memory', REAL.memory]);
  check(exCheck.code === 0 && exCheck.stdout.includes('通过'), 'extract-localization.py --check 通过（新 schema：类别 loc 不计入表内词条）', (exCheck.stdout + exCheck.stderr).slice(-400));
  check(exCheck.stdout.includes('内置通用词条 158 条齐全') && exCheck.stdout.includes('表内词条 112 个由表拥有'), 'extract --check：通用内置 158 + 表内 112（无类别 loc）', exCheck.stdout.slice(-260));
  const svcCheck = await runPython([path.join(HERE, 'serve.py'), '--check', '--root', FIXTURE_BASE]);
  check(svcCheck.code === 0 && svcCheck.stdout.includes('校验通过') && svcCheck.stdout.includes('类别 50 条') && svcCheck.stdout.includes('本地化 270 条'), 'serve.py --check 通过（48/50/4/6/2/270）', (svcCheck.stdout + svcCheck.stderr).slice(-300));

  const html = fs.readFileSync(path.join(HERE, 'index.html'), 'utf8');
  const css = fs.readFileSync(path.join(HERE, 'editor.css'), 'utf8');
  const edjs = fs.readFileSync(path.join(HERE, 'editor.js'), 'utf8');
  const reqIds = ['tab-items', 'tab-categories', 'tab-upgrades', 'tab-consumables', 'tab-rarities', 'tab-localization', 'count-categories', 'count-rarities', 'btn-save', 'btn-reload', 'validation-list', 'table-host', 'en-context-menu', 'ctx-sync-en', 'ctx-en-revert', 'cell-revert-menu', 'cell-revert-target', 'ctx-cell-revert', 'git-table-context-menu', 'git-table-revert-target', 'ctx-git-table-revert', 'row-context-menu', 'ctx-row-delete', 'ctx-row-insert-next', 'ctx-row-append'];
  check(reqIds.every(function (id) { return html.includes('id="' + id + '"'); }), 'index.html 含类别页签及原有表/提交/右键菜单等必需控件');
  check(html.indexOf('id="tab-items"') < html.indexOf('id="tab-categories"') && html.indexOf('id="tab-categories"') < html.indexOf('id="tab-upgrades"') && html.indexOf('id="tab-upgrades"') < html.indexOf('id="tab-consumables"') && html.indexOf('id="tab-consumables"') < html.indexOf('id="tab-rarities"') && html.indexOf('id="tab-rarities"') < html.indexOf('id="tab-localization"'), '页签顺序：物品表 / 类别表 / 强化表 / 道具表 / 星级表 / 本地化文本');
  check(edjs.includes('buildCategoriesTable') && edjs.includes('categorySelectHtml') && edjs.includes('handleAddCategory') && edjs.includes('handleDeleteCategory') && edjs.includes('data-field="categoryId"') && edjs.includes('＋ 新增类别') && edjs.includes('仍被 \' + used + \' 件物品使用，不能删除'), 'editor.js 含类别表渲染 / 类别下拉 / 新增类别 / 删除拦截');
  check(edjs.includes('buildItemsTable') && edjs.includes('buildRaritiesTable') && edjs.includes('handleAddItem') && edjs.includes('handleDeleteItem') && edjs.includes('updateProbabilityCells') && edjs.includes('＋ 新增物品') && edjs.includes('提交所选表并推送'), 'editor.js 保留原物品/星级/概率/提交等功能');
  check(edjs.includes('function onHostChange') && edjs.includes('setCategoryZh') && edjs.includes('setTableEn') && !edjs.includes("zhField: 'category'"), 'editor.js 类别 zh/en 走类别表 setter；旧 category loc 绑定不再存在');
  check(edjs.includes('categoryDisplayById') && edjs.includes('field === \'categoryId\'') && edjs.includes('formatDiffValue') && edjs.includes('已回退') && edjs.includes('仍被 '), 'editor.js 含 categoryId diff/菜单显示旧/新类别 zh 与类别回退拦截');
  check(css.includes('.category-select') && css.includes('.grid-categories') && css.includes('.is-uncommitted') && css.includes('.commit-diff-table') && css.includes('.context-menu'), 'editor.css 含类别下拉 / 类别表 / 既有网格/弹窗/右键菜单样式');
  check(!/\b(categoryKey|categoryEn)\b/.test(catText + cfgText + locText), '三份 fixture 无旧 categoryKey/categoryEn 字段');
  check(!html.includes('id="git-diff-list"'), '侧栏没有旧逐格 #git-diff-list');
  for (const f of ['editor.js', 'config-core.js', 'verify.cjs']) {
    const syn = spawnSync(process.execPath, ['--check', path.join(HERE, f)], { encoding: 'utf8' });
    check(syn.status === 0, f + ' 通过 node --check', (syn.stderr || '').slice(0, 200));
  }
  check(realGitHead() === realHeadBefore, '基线阶段真实仓库 HEAD 未变化');
  return { cat: cat, cfg: cfg, loc: loc, man: man, mem: mem, N: N, locKeys: new Set(loc.entries.map(function (e) { return e.key; })), locZh: new Set(loc.entries.map(function (e) { return e.zh; })) };
}

// ======================= 2. 纯逻辑 =======================

async function pureLogicTests(ctx) {
  section('2. 纯逻辑：稳定 key 校验 / 星级表与概率 / 物品增删 / 编辑联动 / 翻译记忆 / glyph / diff');
  const N = ctx.N;
  const realCat = ctx.cat, realCfg = ctx.cfg, realLoc = ctx.loc;
  function approx(a, b, eps) { return isFinite(a) && isFinite(b) && Math.abs(a - b) <= (eps || 1e-12); }
  function fresh() {
    return Core.hydrateRaw(clone(realCat), clone(realCfg), clone(realLoc), ctx.man.keys, null, ctx.mem);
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
  check(Core.validateWorkspace(base).ok, '基线状态 validateWorkspace 通过（v0.2.12 新 schema）');
  check(base.items[0].nameKey === '复古游戏卡带' && base.items[0].categoryId === 'cat_001' && !('categoryKey' in base.items[0]) && base.items[0].descKey === '八位机时代的绝版金卡，外壳磨得发亮，仍能读出像素小人的呼吸。据说这是某间午夜游戏厅最后一盘未开封的存货。', '加载：物品 i301 的 name/desc 绑定 loc、categoryId=cat_001；无 categoryKey');
  check(base.upgrades[0].nameKey === '巨型钛金爪' && base.consumables[0].nameKey === FEVER_KEY && Core.getZhForKey(base, base.consumables[0].nameKey) === FEVER_KEY, '加载：强化/道具按 zh 绑定 key（fever = 狂热幸运券 ）');
  check(base.loc.length === 270 && base.meta.builtinKeys.length === 158 && base.categories.length === 50, '状态条目数：loc 270 / 内置通用 key 158 / 类别 50');
  const lsBase = Core.locStats(base);
  check(lsBase.total === 270 && lsBase.bound === 112 && lsBase.generic === 158 && lsBase.visibleIndexes.length === 158, 'locStats：总 270 / 名称+描述绑定隐藏 112 / 通用可见 158');
  check(lsBase.visibleIndexes.indexOf(keyIdx(base, '开始游戏')) >= 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, '复古游戏卡带')) < 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, '巨型钛金爪')) < 0 && lsBase.visibleIndexes.indexOf(keyIdx(base, FEVER_KEY)) < 0 && keyIdx(base, '潮流手办') < 0,
    '可见索引：通用词可见；名称/描述/fever 绑定词隐藏；潮流手办 已无 loc 行');
  const refsBase = Core.locRefs(base);
  check(Object.keys(refsBase).every(function (k) { return refsBase[k].length === 1; }) && refsBase['复古游戏卡带'][0].table === 'items' && refsBase['复古游戏卡带'][0].field === 'name', 'locRefs：loc 只由名称/描述引用，无共享 key（类别已迁移 categoryId）');
  const stAddStat = fresh();
  const addStatIdx = Core.addLocEntry(stAddStat);
  stAddStat.loc[addStatIdx].zh = '新增通用'; stAddStat.loc[addStatIdx].en = 'New Generic';
  const lsAdd = Core.locStats(stAddStat);
  check(lsAdd.total === 271 && lsAdd.bound === 112 && lsAdd.generic === 159 && lsAdd.visibleIndexes.indexOf(addStatIdx) >= 0 && addStatIdx === 270, '新增自定义行：total 271 / bound 112 / generic 159，新行可见（原始索引 270）');
  const stBindStat = fresh();
  const bindIdx = Core.addLocEntry(stBindStat);
  stBindStat.loc[bindIdx].zh = '新绑定名称'; stBindStat.loc[bindIdx].en = 'New Bound Name';
  stBindStat.items[0].nameKey = stBindStat.loc[bindIdx].key;
  const lsBind = Core.locStats(stBindStat);
  check(lsBind.total === 271 && lsBind.bound === 112 && lsBind.generic === 159 && lsBind.visibleIndexes.indexOf(bindIdx) < 0 && lsBind.usage[stBindStat.loc[bindIdx].key] === 1 && lsBind.usage['复古游戏卡带'] === undefined, '自定义 key 被物品名称引用后：该词条隐藏、旧名称变未使用（bound 112 / generic 159 / total 271）');
  check(!Core.canDeleteLocEntry(stBindStat, bindIdx) && Core.canDeleteLocEntry(stAddStat, addStatIdx), '被表引用的自定义 key 不可删除；未引用可删');
  check(base.glyphMap.glyphs.length === 48 && base.glyphMap.columns === 8 && base.glyphMap.rows === 6 && base.glyphMap.atlasUrl === '/api/atlas.png', '状态含 glyphMap（48 glyph / 8×6 / /api/atlas.png）');
  check(base.translationMemory.length === 318, '状态含 translationMemory（318 条）');
  // 类别与物品显示派生
  check(Core.getCategoryZhForId(base, 'cat_003') === '潮流手办' && Core.getCategoryZhForId(base, 'cat_001') === '怀旧潮玩' && Core.getCategoryById(base, 'cat_003').en === 'Designer Toys', '类别显示：cat_003 潮流手办 / Designer Toys、cat_001 怀旧潮玩');
  check(Core.categoryUsage(base)['cat_003'] === 2 && Core.categoryUsageCount(base, 'cat_013') === 0 && Core.canDeleteCategory(base, 12) && !Core.canDeleteCategory(base, 0), '类别使用件数：cat_003=2；未使用 cat_013 可删；正在用 cat_001 不可删');
  check(Core.buildPayload(base).catalog.items[0].categoryId === 'cat_001' && Core.buildPayload(base).catalog.items[0].category === '怀旧潮玩' && Core.buildPayload(base).config.categories.length === 50 && !('categoryEn' in Core.buildPayload(base).catalog.items[0]), 'buildPayload：物品带 categoryId + 派生 category，config.categories 50 条，无 categoryEn');
  const stCatZh = fresh(); Core.setCategoryZh(stCatZh, 2, '潮流手办·新');
  check(Core.buildPayload(stCatZh).catalog.items[2].category === '潮流手办·新' && Core.buildPayload(stCatZh).catalog.items[13].category === '潮流手办·新' && Core.buildPayload(stCatZh).catalog.items[0].category === '怀旧潮玩', '改类别 zh → 所有引用物品（i303/i404）的 catalog.category 同步变化，其他类别物品不变');
  check(Core.validateWorkspace(stCatZh).ok, '改类别 zh 后校验通过');
  const stCatEn = fresh(); Core.setCategoryEn(stCatEn, 2, 'Trendy Figures');
  check(stCatEn.categories[2].en === 'Trendy Figures' && Core.buildPayload(stCatEn).catalog.items[0].category === '怀旧潮玩', '改类别 en → categories.en 更新，不影响 catalog category zh');
  const stCatSwap = fresh(); Core.setItemCategoryId(stCatSwap, 0, 'cat_002');
  check(stCatSwap.items[0].categoryId === 'cat_002' && Core.buildPayload(stCatSwap).catalog.items[0].category === '工艺摆件' && stCatSwap.loc.length === 270, 'item 改选类别 categoryId → payload category=工艺摆件；loc 仍 270，不产生类别词条');

  // ---- 星级表加载 / 默认值 / 单源派生 ----
  check(base.rarities.length === 4 && base.rarities.map(function (r) { return r.rarity; }).join(',') === '3,4,5,6', '加载：state.rarities 为 4 行（3,4,5,6★）');
  check(base.rarities.every(function (r, i) { var e = EXPECTED_RARITIES[i]; return r.rarity === e.rarity && r.accent === e.accent && r.sub === e.sub && r.baseWeight === e.baseWeight && r.priceWeightExponent === e.priceWeightExponent; }), '加载：rarities 字段值为真实默认值（accent/sub/baseWeight/priceWeightExponent）');
  check(!('builtinItemIds' in base.meta) && Core.canDeleteItem(base, 0) && Core.canDeleteItem(base, 47), '加载：meta 不再有 builtinItemIds；原 48 件物品全部可删');
  check(!Object.prototype.hasOwnProperty.call(base.items[0], 'accent') && !Object.prototype.hasOwnProperty.call(base.items[0], 'sub'), '物品编辑状态不再保存 accent/sub（只由星级表派生）');
  check(Core.itemColors(base, 3).accent === '#6FA8A0' && Core.itemColors(base, 3).sub === '#3F6F68' && Core.itemColors(base, '4').accent === '#9A82B8', 'itemColors：按 rarity 从星级表派生 accent/sub（rarity 字符串也识别）');
  const oldNoRarCfg = clone(realCfg); delete oldNoRarCfg.rarities;
  const stNoRar = Core.hydrateRaw(clone(realCat), oldNoRarCfg, clone(realLoc), ctx.man.keys, null, ctx.mem);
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
  const stIgnoreDisk = Core.hydrateRaw(clone(realCat), clone(realCfg), clone(realLoc), ctx.man.keys, null, ctx.mem);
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
  expectErr('物品：id 重复', function (st) { st.items[1].id = st.items[0].id; }, 'id 重复');
  expectErr('物品：id 为空', function (st) { st.items[0].id = '   '; }, '缺少 id');
  expectErr('物品：rarity 非 3–6（2）', function (st) { st.items[0].rarity = 2; }, '星级必须为 3–6 的整数');
  expectErr('物品：rarity 非整数（3.5）', function (st) { st.items[0].rarity = 3.5; }, '星级必须为 3–6 的整数');
  expectErr('物品：basePrice 为 0', function (st) { st.items[0].basePrice = 0; }, 'basePrice 必须为正整数');
  expectErr('物品：basePrice 非整数', function (st) { st.items[0].basePrice = 1.5; }, 'basePrice 必须为正整数');
  expectErr('物品：basePrice 非数字', function (st) { st.items[0].basePrice = 'abc'; }, 'basePrice 必须为正整数');
  expectErr('物品：glyph 为空', function (st) { st.items[0].glyph = ''; }, 'glyph 不能为空');
  expectErr('物品：中文名为空（改绑定 key 的 zh）', function (st) { Core.setTableZh(st, 'items', 0, 'name', '   '); }, '中文名不能为空');
  expectErr('物品：categoryId 不存在', function (st) { st.items[0].categoryId = 'cat_999'; }, 'categoryId 必须引用类别表中的类别');
  expectErr('物品：categoryId 为空', function (st) { st.items[0].categoryId = ''; }, 'categoryId 必须引用类别表中的类别');
  expectErr('物品：中文描述为空', function (st) { Core.setTableZh(st, 'items', 0, 'desc', ''); }, '中文描述不能为空');
  expectErr('物品：English name 为空', function (st) { Core.setTableEn(st, 'items', 0, 'nameEn', '   '); }, 'English name 不能为空');
  expectErr('物品：某星级没有物品（3★ 全清空）', function (st) { st.items.forEach(function (it) { if (it.rarity === 3) it.rarity = 4; }); }, '3★ 没有任何物品');
  expectErr('物品：相邻星级价格带重叠', function (st) { st.items[0].basePrice = 25250; }, '价格带重叠：3★ 上限 25250 不低于 4★ 下限 25250');
  expectErr('物品：未绑定本地化词条（key 不存在）', function (st) { st.items[0].nameKey = '不存在的key'; }, '未绑定本地化词条');
  expectErr('物品：改 zh 与其它条目冲突 → 中文文本重复', function (st) { Core.setTableZh(st, 'items', 0, 'name', '蓝釉招财猫'); }, '中文文本重复');
  expectOk('物品：数字字符串（rarity "3" / basePrice "4660"）合法', function (st) { st.items[0].rarity = '3'; st.items[0].basePrice = '4660'; });
  expectOk('物品：accent/sub 乱填不再报错（由星级表派生，payload 忽略物品值）', function (st) { st.items[0].accent = 'red'; st.items[0].sub = '#12345'; });

  // ---- v0.2.7：取消内置物品保护，任意物品可删；独占绑定本地化随行清理 ----
  const stDel = fresh();
  check(Core.canDeleteItem(stDel, 0) && Core.canDeleteItem(stDel, 47) && !('builtinItemIds' in stDel.meta), '任意物品都可删除（i301/i612 与新增物品一致；meta 不再有 builtinItemIds）');
  check(Core.deleteItem(stDel, 0) === true && stDel.items.length === 47 && stDel.loc.length === 268 &&
    !stDel.loc.some(function (e) { return e.key === '复古游戏卡带' || e.key === realCat.items[0].desc; }) && stDel.categories.length === 50,
    '删除 i301：48→47、loc 270→268（只清独占名称/描述 2 条绑定词；类别表不动）');
  check(Core.validateWorkspace(stDel).ok && Core.categoryUsageCount(stDel, 'cat_001') === 0, '删除 i301 后校验通过（3★ 仍有 11 件）；cat_001 使用件数 0、类别仍保留');
  const stDelShared = fresh();
  check(Core.deleteItem(stDelShared, 2) === true && stDelShared.items.length === 47 && stDelShared.loc.length === 268 &&
    stDelShared.categories.some(function (c) { return c.id === 'cat_003' && c.zh === '潮流手办'; }) &&
    !stDelShared.loc.some(function (e) { return e.key === '海盐汽水盲盒' || e.key === realCat.items[2].desc; }),
    '删除共享类别行 i303（3★）：类别表 潮流手办(cat_003) 仍保留；只删独占名称/描述（270→268）');
  check(Core.validateWorkspace(stDelShared).ok && Core.categoryUsageCount(stDelShared, 'cat_003') === 1, '删 i303 后校验通过；潮流手办仍被 i402 引用（usage=1）');
  const stDelSharedThenOwner = fresh();
  Core.deleteItem(stDelSharedThenOwner, 2);
  check(Core.deleteItem(stDelSharedThenOwner, 12) === true && stDelSharedThenOwner.items.length === 46 && stDelSharedThenOwner.loc.length === 266 &&
    stDelSharedThenOwner.categories.some(function (c) { return c.id === 'cat_003'; }) && Core.categoryUsageCount(stDelSharedThenOwner, 'cat_003') === 0,
    '再删 i402：类别表 潮流手办 仍保留（使用件数 0，可手动删除）；loc 268→266（只清自身名称/描述）');
  check(Core.validateWorkspace(stDelSharedThenOwner).ok, '共享类别双方都删除后校验通过（4★ 仍 11 件）');
  const stZeroStar = fresh();
  for (let dz = 0; dz < 12; dz++) Core.deleteItem(stZeroStar, 0);
  const zsVal = Core.validateWorkspace(stZeroStar);
  check(stZeroStar.items.length === 36 && !zsVal.ok && zsVal.errors.some(function (e) { return e.message.includes('3★ 没有任何物品'); }),
    '删光 3★ 的 12 件物品 → 校验报「3★ 没有任何物品」错误（不可保存），直到加回或改星',
    JSON.stringify(zsVal.errors.slice(0, 2)));

  // ---- 新增 / 删除物品（只新增 2 条 loc：名称/描述；类别走 categoryId） ----
  const stItem = fresh();
  const newIdx1 = Core.addItem(stItem);
  const newRow1 = stItem.items[newIdx1] || {};
  check(newIdx1 === 48 && newRow1.id === 'i313' && newRow1.rarity === 3 && newRow1.basePrice === 10205 && newRow1.glyph === 'custom_icon_1' && newRow1.categoryId === 'cat_001' && !('categoryKey' in newRow1), '新增物品：追加第 49 行，i313 / 3★ / 10205 / glyph=custom_icon_1 / 默认类别 cat_001（不生成类别词条）', JSON.stringify(newRow1));
  check(newRow1.nameKey === 'custom_1' && newRow1.descKey === 'custom_2' && stItem.loc.length === 272, '新增物品：只追加 2 条绑定的自定义本地化词条（custom_1 名称 / custom_2 描述），loc 270→272', JSON.stringify(newRow1));
  const newNameLoc = stItem.loc[Core.findLocIndexByKey(stItem, 'custom_1')] || {};
  const newDescLoc = stItem.loc[Core.findLocIndexByKey(stItem, 'custom_2')] || {};
  check(newNameLoc.zh === '新物品 1' && newNameLoc.en === 'New Item 1' && newDescLoc.zh === '新物品 1 的占位描述。' && newDescLoc.en === 'Placeholder description for New Item 1.', '新增物品：名称/描述的中英文默认值正确；类别不在 loc', JSON.stringify([newNameLoc, newDescLoc]));
  check(new Set(stItem.loc.map(function (e) { return e.zh; })).size === stItem.loc.length && new Set(stItem.loc.map(function (e) { return e.key; })).size === stItem.loc.length, '新增物品：localization zh 全局唯一、key 唯一（272 条）');
  check(Core.validateWorkspace(stItem).ok, '新增物品后校验立即通过', JSON.stringify(Core.validateWorkspace(stItem).errors.slice(0, 3)));
  check(Core.locStats(stItem).total === 272 && Core.locStats(stItem).bound === 114 && Core.locStats(stItem).generic === 158, '新增物品后：localization 272 / 表内绑定 114 / 通用仍 158');
  check(Core.canDeleteItem(stItem, 48) === true && Core.canDeleteItem(stItem, 0) === true, '新增物（第 49 行）可删除；原 48 件也同样可删');
  const mAdd = Core.probabilityModel(stItem);
  const add3 = stItem.items.filter(function (it) { return it.rarity === 3; });
  const sumAdd3 = add3.reduce(function (a, it) { return a + Math.pow(10205 / it.basePrice, 0.5); }, 0);
  check(mAdd.rarities[3].count === 13 && mAdd.rarities[4].count === 12 && approx(mAdd.items[48].probability, mAdd.rarities[3].probability * (1 / sumAdd3), 1e-12) && approx(mAdd.items.reduce(function (a, x) { return a + x.probability; }, 0), 1, 1e-12), '新增物品后：3★ 件数 12→13，新物品概率按价格权重 × 64% 计算，总概率仍 = 1');
  const newIdx2 = Core.addItem(stItem);
  check(newIdx2 === 49 && stItem.items[49].id === 'i314' && stItem.items[49].basePrice === 10206 && stItem.items[49].nameKey === 'custom_3' && stItem.items[49].descKey === 'custom_4' && stItem.loc.length === 274, '再次新增：id=i314、basePrice=10206、custom_3/4、localization 274');
  check(stItem.loc[Core.findLocIndexByKey(stItem, 'custom_3')].zh === '新物品 2' && stItem.loc[Core.findLocIndexByKey(stItem, 'custom_4')].zh === '新物品 2 的占位描述。', '再次新增：中文「新物品 2」/描述正确');
  check(Core.validateWorkspace(stItem).ok && Core.probabilityModel(stItem).rarities[3].count === 14, '再次新增后校验通过、3★ 件数 14、概率总和 = 1');
  check(Core.deleteItem(stItem, 49) === true && stItem.items.length === 49 && stItem.loc.length === 272 && !stItem.loc.some(function (e) { return ['custom_3', 'custom_4'].indexOf(e.key) >= 0; }), '删除第 2 件自定义物品：只清理它独占的 custom_3/4 → localization 274→272');
  check(Core.deleteItem(stItem, 48) === true && stItem.items.length === 48 && stItem.loc.length === 270 && !stItem.loc.some(function (e) { return ['custom_1', 'custom_2'].indexOf(e.key) >= 0; }), '删除第 1 件自定义物品：localization 272→270，恢复 48 件');
  check(Core.validateWorkspace(stItem).ok, '删除两件自定义物品后校验通过（回 48 / 270）');
  // 删除只清理独占 key：共享自定义 key 不删
  const stSharedDel = fresh();
  const sharedDelIdx = Core.addItem(stSharedDel);
  stSharedDel.items[0].nameKey = stSharedDel.items[sharedDelIdx].nameKey;
  check(Core.deleteItem(stSharedDel, sharedDelIdx) === true && stSharedDel.items.length === 48 && stSharedDel.loc.length === 271 &&
    stSharedDel.loc.some(function (e) { return e.key === 'custom_1' && e.zh === '新物品 1'; }) && !stSharedDel.loc.some(function (e) { return e.key === 'custom_2'; }),
    '删除自定义物品：名称 key custom_1 仍被 i301 引用则保留，只删独占的 custom_2 描述（272→271）');
  check(Core.validateWorkspace(stSharedDel).ok, '共享自定义 key 的场景删除后校验通过');
  // 删除只清理独占 key：仍被其它行引用的绑定 key（此处 复古游戏卡带 仍被 i301 引用）不删
  const stBuiltinShared = fresh();
  const builtinShareIdx = Core.addItem(stBuiltinShared);
  stBuiltinShared.items[builtinShareIdx].nameKey = '复古游戏卡带';
  check(Core.deleteItem(stBuiltinShared, builtinShareIdx) === true && stBuiltinShared.loc.length === 271 &&
    stBuiltinShared.loc.some(function (e) { return e.key === '复古游戏卡带' && e.zh === '复古游戏卡带'; }),
    '删除新增物品：名称绑定的 复古游戏卡带 仍被 i301 引用不误删；只清独占描述（272→271）');
  check(Core.validateWorkspace(stBuiltinShared).ok, '绑定 key 共享场景删除后校验通过');
  // 200 上限：addItem 返回 -1 不改状态
  const stFull = fresh();
  let pad = 0;
  while (stFull.items.length < 200) {
    pad++;
    const k = 'padKey' + pad, z = '填充词' + pad;
    stFull.loc.push({ key: k, zh: z, en: 'Pad ' + pad });
    stFull.items.push({ id: 'pad' + pad, rarity: 3, basePrice: 1, glyph: 'cassette', nameKey: k, descKey: k, categoryId: 'cat_001' });
  }
  const fullAddRet = Core.addItem(stFull);
  check(stFull.items.length === 200 && fullAddRet === -1 && stFull.loc.length === 270 + (200 - 48), '物品达到 200 条上限：addItem 返回 -1，不追加物品 / 本地化（1–200 条）', JSON.stringify({ items: stFull.items.length, loc: stFull.loc.length, ret: fullAddRet, pad: pad }));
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
  expectNewItemErr('新增物品：categoryId 不存在 → categoryId 校验', function (st) { st.items[48].categoryId = 'cat_999'; }, 'categoryId 必须引用类别表中的类别');
  expectNewItemErr('新增物品：新物品中文名为空 → 中文名不能为空', function (st) { Core.setLocZh(st, Core.findLocIndexByKey(st, 'custom_1'), '   '); }, '中文名不能为空');
  expectNewItemErr('新增物品：新物品 English name 为空 → English name 不能为空', function (st) { Core.setLocEn(st, Core.findLocIndexByKey(st, 'custom_1'), '   '); }, 'English name 不能为空');
  expectNewItemErr('新增物品：新物品中文描述为空 → 中文描述不能为空', function (st) { Core.setLocZh(st, Core.findLocIndexByKey(st, 'custom_2'), ''); }, '中文描述不能为空');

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
  expectErr('本地化：内置通用 key 不可删除（开始游戏）', function (st) { st.loc.splice(keyIdx(st, '开始游戏'), 1); }, '内置词条不可删除');
  expectErr('本地化：表内绑定词（复古游戏卡带）不再受内置保护；直接删只报未绑定（应由 owning 表随行删除）', function (st) { st.loc.splice(keyIdx(st, '复古游戏卡带'), 1); }, '未绑定本地化词条');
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
  // 共享类别：i303/i402 共用 categoryId cat_003 → 改类别表 zh 一次两行同步，diff 归类别表
  const stShared = fresh();
  Core.setCategoryZh(stShared, 2, '潮流手办·改');
  pp = Core.buildPayload(stShared);
  check(pp.catalog.items[2].category === '潮流手办·改' && pp.catalog.items[13].category === '潮流手办·改' && pp.config.categories[2].zh === '潮流手办·改' && pp.config.categories[2].id === 'cat_003', '共享类别：改类别表 cat_003 zh → i303/i402 两行 catalog category 同步「潮流手办·改」，id cat_003 稳定');
  check(Core.validateWorkspace(stShared).ok, '共享类别改中文后校验通过（zh 仍唯一）');

  // 内置 key 不能直接改 key / 删 key；zh 可改
  const stBuiltinEdit = fresh();
  Core.setLocZh(stBuiltinEdit, keyIdx(stBuiltinEdit, '开始游戏'), '开始游戏！');
  check(Core.validateWorkspace(stBuiltinEdit).ok, '内置 key 的中文可编辑（开始游戏 → 开始游戏！）');
  check(stBuiltinEdit.loc[keyIdx(stBuiltinEdit, '开始游戏')].key === '开始游戏', '内置 key 不随中文改变');

  // payload 形状
  const pl = Core.buildPayload(fresh());
  check(Object.keys(pl.config).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && pl.config.expectedAmount === 1, 'payload config 顶层顺序 = expectedAmount, categories, rarities, upgrades, consumables（1 亿）');
  check(pl.config.categories.length === 50 && JSON.stringify(pl.config.categories[0]) === JSON.stringify({ id: 'cat_001', zh: '怀旧潮玩', en: 'Retro Toys' }), 'payload config.categories = 50 条基线类别 id/zh/en');
  check(pl.config.rarities.length === 4 && Object.keys(pl.config.rarities[0]).join(',') === RARITY_FIELDS, 'payload config.rarities = 4 行、字段顺序 rarity,accent,sub,baseWeight,priceWeightExponent');
  check(pl.config.rarities[0].accent === '#6FA8A0' && pl.config.rarities[0].sub === '#3F6F68' && pl.config.rarities[0].baseWeight === 64 && pl.config.rarities[0].priceWeightExponent === 0.5, 'payload rarities[0] 值正确（64 / 0.5 / #6FA8A0 / #3F6F68）');
  check(Object.keys(pl.catalog.items[0]).join(',') === 'id,rarity,name,categoryId,category,basePrice,price_unchanged,desc,glyph,accent,sub,nameKey,descKey,nameEn,descEn', 'payload 物品行 = categoryId + 派生 category + 2 key + 2 English（无 categoryKey/categoryEn）');
  check(Object.keys(pl.config.upgrades[0]).join(',') === 'id,name,tag,desc,maxLevel,baseCost,costScale,step,nameKey,descKey,nameEn,descEn', 'payload 强化行 = 8 基础 + 2 key + 2 English');
  check(Object.keys(pl.config.consumables[0]).join(',') === 'id,name,tag,desc,baseCost,nameKey,descKey,nameEn,descEn', 'payload 道具行 = 5 基础 + 2 key + 2 English');
  check(pl.localization.entries.length === N && Object.keys(pl.localization.entries[0]).join(',') === 'key,zh,en', 'payload localization 为 key/zh/en 并保留全部条目');
  check(pl.catalog.items[0].nameEn === 'Retro Game Cartridge' && pl.catalog.items[0].category === '怀旧潮玩' && pl.catalog.items[0].categoryId === 'cat_001', 'payload：名称 English 由绑定 key 派生；类别 category 由类别表 zh 派生');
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
  Core.setCategoryEn(stShareEn, 2, 'Designer Toys v2');
  pp = Core.buildPayload(stShareEn);
  check(pp.config.categories[2].en === 'Designer Toys v2' && pp.catalog.items[2].categoryId === pp.catalog.items[13].categoryId && pp.catalog.items[2].categoryId === 'cat_003' && pp.catalog.items[2].category === '潮流手办' && pp.catalog.items[13].category === '潮流手办', '共享类别 English：改类别表 cat_003 en 一次，两份物品 categoryId 仍同 cat_003；catalog category 仍取 zh 潮流手办');

  // ---- v0.2.13：类别表 English 同步（翻译记忆 / 目标解析；不写 localization） ----
  const stCatSync = fresh();
  const catLocBefore = JSON.stringify(stCatSync.loc);
  const catRow0 = stCatSync.categories[0];
  const ct = Core.resolveEnTarget(stCatSync, 'categories', 0, 'en');
  check(ct.ok && ct.kind === 'category' && ct.source === 'categories' && ct.key === 'cat:cat_001' && ct.id === 'cat_001' && ct.enField === 'en' && ct.zh === '怀旧潮玩' && ct.entry === catRow0 && ct.index === 0,
    'resolveEnTarget(categories.en)：返回当前类别目标 zh=怀旧潮玩 / enField=en / kind=category / source=categories / key=cat:cat_001 / entry=当前类别行', JSON.stringify(ct));
  catRow0.en = 'Not The Memory EN';
  const catSyncDiffBefore = Core.computeDiff(stCatSync, { available: true, baseline: { catalog: realCat, config: realCfg, localization: realLoc } });
  let csr = Core.syncEnFromMemory(stCatSync, 'categories', 0, 'en');
  check(csr.ok && csr.en === 'Retro Toys' && csr.zh === '怀旧潮玩' && csr.key === 'cat:cat_001' && csr.kind === 'category' && csr.source === 'categories' && csr.id === 'cat_001' && stCatSync.categories[0].en === 'Retro Toys' && JSON.stringify(stCatSync.loc) === catLocBefore,
    'syncEnFromMemory(categories)：怀旧潮玩 → Retro Toys 写当前类别 row.en；state.loc 逐字不变（不改 loc、不新增词条）', JSON.stringify(csr));
  check(catSyncDiffBefore.count === 1 && catSyncDiffBefore.items[0].table === 'categories' && catSyncDiffBefore.items[0].field === 'en' && Core.computeDiff(stCatSync, { available: true, baseline: { catalog: realCat, config: realCfg, localization: realLoc } }).count === 0,
    '类别英文记忆同步：同步前仅 categories.en 1 项 diff；同步回记忆值 Retro Toys 后 diff 0（不碰 items/loc）');
  const stCatMiss = fresh();
  stCatMiss.categories[0].zh = '未记忆类别X';
  stCatMiss.categories[0].en = 'Keep My EN';
  const catLocMissBefore = JSON.stringify(stCatMiss.loc);
  csr = Core.syncEnFromMemory(stCatMiss, 'categories', 0, 'en');
  check(!csr.ok && csr.reason === 'not-found' && csr.zh === '未记忆类别X' && csr.key === 'cat:cat_001' && stCatMiss.categories[0].en === 'Keep My EN' && JSON.stringify(stCatMiss.loc) === catLocMissBefore,
    '类别记忆未命中：返回 not-found，不清空/不修改 row.en，不改 loc（供 UI 调 deepseek-flash 回写）');
  const stCatEmptyZh = fresh();
  stCatEmptyZh.categories[1].zh = '   ';
  const catEmptyEnBefore = stCatEmptyZh.categories[1].en;
  csr = Core.syncEnFromMemory(stCatEmptyZh, 'categories', 1, 'en');
  check(!csr.ok && csr.reason === 'empty-zh' && csr.key === 'cat:cat_002' && stCatEmptyZh.categories[1].en === catEmptyEnBefore && JSON.stringify(stCatEmptyZh.loc) === JSON.stringify(base.loc),
    '类别中文为空：返回 empty-zh，不修改 row.en / 不写 loc');
  check(!Core.resolveEnTarget(base, 'categories', 0, 'zh').ok && Core.resolveEnTarget(base, 'categories', 999, 'en').reason === 'no-entry' && Core.syncEnFromMemory(base, 'categories', 999, 'en').reason === 'no-entry' && !Core.syncEnFromMemory(base, 'categories', 0, 'zh').ok,
    'resolveEnTarget/syncEnFromMemory(categories)：只接受 field=en 的现有行；zh 字段或不存在行返回明确错误');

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
  // ---- v0.2.15：全局配置 settings / 预期金额 expectedAmount（单位亿，正整数 1–1000000） ----
  check(base.settings && base.settings.length === 1 && base.settings[0].expectedAmount === 1 && Core.expectedAmountValue(base) === 1 && Core.expectedAmountInt(base) === 1, '基线状态含 settings[0].expectedAmount=1（全局配置 1 行 / 预期金额 1 亿）');
  const oldCfgRawForSettings = JSON.parse(fs.readFileSync(path.join(HERE, 'evidence', 'fixtures', 'base48', 'Assets', 'Resources', 'Config', 'game-config.json'), 'utf8'));
  const legacyCfgForSettings = clone(realCfg); delete legacyCfgForSettings.expectedAmount;
  const stLegacySettings = Core.hydrateRaw(clone(realCat), legacyCfgForSettings, clone(realLoc), ctx.man.keys, null, ctx.mem);
  const drLegacySettings = Core.diffRows(stLegacySettings, { available: true, baseline: { catalog: realCat, config: legacyCfgForSettings, localization: realLoc } });
  check(!Object.prototype.hasOwnProperty.call(oldCfgRawForSettings, 'expectedAmount') && stLegacySettings.settings.length === 1 && stLegacySettings.settings[0].expectedAmount === 1 && Core.validateWorkspace(stLegacySettings).ok && Core.computeDiff(stLegacySettings, { available: true, baseline: { catalog: realCat, config: legacyCfgForSettings, localization: realLoc } }).count === 0 && drLegacySettings.groups.filter(function (g) { return g.id === 'settings'; })[0].count === 0,
    '旧 fixture / 旧 baseline 无 expectedAmount → 缺省读为 1（不报错、diff0；旧 base48 config 实测无此字段）');
  expectErr('全局配置：预期金额 0 → settings.expectedAmount 校验失败', function (st) { st.settings[0].expectedAmount = 0; }, '预期金额 expectedAmount 必须为 1–1000000 的正整数');
  expectErr('全局配置：预期金额 -1 → 校验失败', function (st) { st.settings[0].expectedAmount = -1; }, '预期金额 expectedAmount 必须为 1–1000000 的正整数');
  expectErr('全局配置：预期金额 1.5 → 校验失败', function (st) { st.settings[0].expectedAmount = 1.5; }, '预期金额 expectedAmount 必须为 1–1000000 的正整数');
  expectErr('全局配置：预期金额 abc → 校验失败', function (st) { st.settings[0].expectedAmount = 'abc'; }, '预期金额 expectedAmount 必须为 1–1000000 的正整数');
  expectErr('全局配置：预期金额空值 → 校验失败', function (st) { st.settings[0].expectedAmount = ''; }, '预期金额 expectedAmount 必须为 1–1000000 的正整数');
  expectErr('全局配置：预期金额 1000001 → 超上限校验失败', function (st) { st.settings[0].expectedAmount = 1000001; }, '预期金额 expectedAmount 必须为 1–1000000 的正整数');
  const stSettingsBad = fresh(); stSettingsBad.settings[0].expectedAmount = 0; const vSettingsBad = Core.validateWorkspace(stSettingsBad);
  check(vSettingsBad.bad.settings && vSettingsBad.bad.settings[0] && vSettingsBad.bad.settings[0].expectedAmount === true && vSettingsBad.errors.some(function (e) { return e.table === 'settings' && e.index === 0 && e.field === 'expectedAmount'; }),
    '全局配置错误定位：bad.settings[0].expectedAmount=true / errors table=settings index=0 field=expectedAmount（可聚焦输入框）');
  expectOk('全局配置：预期金额 5（number）合法', function (st) { st.settings[0].expectedAmount = 5; });
  expectOk('全局配置：预期金额 "5"（数字字符串）合法 → toInt=5', function (st) { st.settings[0].expectedAmount = '5'; });
  expectOk('全局配置：预期金额边界 1000000 合法', function (st) { st.settings[0].expectedAmount = 1000000; });
  expectErr('全局配置：settings 行数被破坏（2 行）→ 校验失败', function (st) { st.settings.push({ expectedAmount: 2 }); }, '全局配置必须恰好 1 行');
  const stSetting5 = fresh(); stSetting5.settings[0].expectedAmount = 5;
  const setting5Payload = Core.buildPayload(stSetting5); const setting5Disk = JSON.parse(Core.serializeConfig(stSetting5));
  check(setting5Payload.config.expectedAmount === 5 && Object.keys(setting5Payload.config).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && Object.keys(setting5Disk).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && setting5Disk.expectedAmount === 5 && typeof setting5Disk.expectedAmount === 'number',
    '预期金额 5：buildPayload config.expectedAmount=5；serializeConfig 顶层第一项 expectedAmount(number)=5，顺序正确（写盘必须 int）');
  const stSettingStr = fresh(); stSettingStr.settings[0].expectedAmount = '5'; const settingStrDisk = JSON.parse(Core.serializeConfig(stSettingStr));
  check(settingStrDisk.expectedAmount === 5 && typeof settingStrDisk.expectedAmount === 'number' && settingStrDisk.categories.length === 50, '预期金额输入 "5" 保存规范化为 number 5（int），其余 config 原样');
  const diffSetting = Core.computeDiff(stSetting5, { available: true, baseline: baseObj });
  check(diffSetting.count === 1 && diffSetting.items.length === 1 && diffSetting.items[0].table === 'settings' && diffSetting.items[0].field === 'expectedAmount' && diffSetting.items[0].index === 0 && diffSetting.items[0].kind === 'changed' && diffSetting.items[0].rowLabel === '预期金额' && diffSetting.items[0].oldValue === 1 && diffSetting.items[0].newValue === 5 && diffSetting.marks.settings[0].expectedAmount === true,
    '改预期金额 1→5：diff.count=1（table=settings / field=expectedAmount / index0 / old 1 → new 5 / rowLabel 预期金额 / mark）', JSON.stringify(diffSetting.items));
  const groupSetting = Core.groupDiff(stSetting5, { available: true, baseline: baseObj });
  const drSetting = Core.diffRows(stSetting5, { available: true, baseline: baseObj });
  const drSettingGroup = drGroup(drSetting, 'settings');
  check(groupSetting.groups.filter(function (g) { return g.id === 'settings'; })[0].count === 1 && groupSetting.groups.filter(function (g) { return g.id === 'settings'; })[0].label === '全局配置' &&
    drSettingGroup.rows.length === 1 && drSettingGroup.columns.length === 1 && drSettingGroup.columns[0].field === 'expectedAmount' && drSettingGroup.columns[0].label === '预期金额（亿）' && drSettingGroup.rows[0].rowLabel === '预期金额' && drSettingGroup.rows[0].cells.length === 1 && drSettingGroup.rows[0].cells[0].oldValue === 1 && drSettingGroup.rows[0].cells[0].newValue === 5 && drSettingGroup.nativeCount === 1 && drSettingGroup.boundCount === 0 && drSettingGroup.count === 1,
    '全局配置分组/DT：groupDiff 全局配置 count=1；diffRows settings 1 行 · 1 列（field expectedAmount / label 预期金额（亿）/ old 1 → new 5 / native 1 / bound 0）', JSON.stringify(drSettingGroup));
  const stSettingRev = fresh(); stSettingRev.settings[0].expectedAmount = 5; stSettingRev.items[0].basePrice = 4671;
  const scSetting = Core.cellRevertInfo(stSettingRev, { available: true, baseline: baseObj }, 'settings', 0, 'expectedAmount');
  check(scSetting.ok && scSetting.changed === true && scSetting.addedRow === false && scSetting.fieldLabel === '预期金额（亿）' && scSetting.rowLabel === '预期金额' && scSetting.oldValue === 1 && scSetting.newValue === 5 && Core.cellRevertInfo(stSettingRev, { available: true, baseline: baseObj }, 'settings', 0, 'targetAmount').ok === false,
    'cellRevertInfo(settings.expectedAmount)：已改可回退（old 1 / new 5 / fieldLabel 预期金额（亿）/ rowLabel 预期金额）；只读 targetAmount 非可编辑字段');
  const revSettingCell = Core.revertCell(stSettingRev, { available: true, baseline: baseObj }, 'settings', 0, 'expectedAmount');
  check(revSettingCell.ok && revSettingCell.changed === true && stSettingRev.settings[0].expectedAmount === 1 && stSettingRev.items[0].basePrice === 4671 && Core.computeDiff(stSettingRev, { available: true, baseline: baseObj }).count === 1,
    'revertCell(settings.expectedAmount)：单格回退 1；其他表 items.basePrice 4671 修改保留');
  const stSettingTable = fresh(); stSettingTable.settings[0].expectedAmount = 5; stSettingTable.items[0].basePrice = 4671;
  const revSettingTable = Core.revertTable(stSettingTable, { available: true, baseline: baseObj }, 'settings');
  check(revSettingTable.ok && revSettingTable.changed === true && revSettingTable.table === 'settings' && revSettingTable.label === '全局配置' && revSettingTable.revertedCount === 1 && revSettingTable.remainingCount === 0 && stSettingTable.settings[0].expectedAmount === 1 && stSettingTable.items[0].basePrice === 4671 && Core.cellRevertInfo(fresh(), { available: true, baseline: baseObj }, 'settings', 0, 'expectedAmount').changed === false,
    'revertTable(settings)：预期金额回 baseline 1（revertedCount 1 / remaining 0 / label 全局配置），其他表修改保留；未改时 cellRevertInfo.changed=false');
  const stSettingOther = fresh(); stSettingOther.settings[0].expectedAmount = 5; stSettingOther.items[0].basePrice = 4671;
  const revItemsKeepSetting = Core.revertTable(stSettingOther, { available: true, baseline: baseObj }, 'items');
  check(revItemsKeepSetting.ok && stSettingOther.items[0].basePrice === 4660 && stSettingOther.settings[0].expectedAmount === 5, 'revertTable(items) 保留 settings 修改（预期金额 5）');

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

  // ---- v0.2.7：插入位置（右键「插入下一行」/「插入到最后一行」） ----
  const stIns = fresh();
  const insIdx = Core.addItem(stIns, 1);
  check(insIdx === 1 && stIns.items.length === 49 && stIns.items[1].id === 'i313' && stIns.items[1].rarity === 3 &&
    stIns.items[1].basePrice === 10205 && stIns.items[1].glyph === 'custom_icon_1' && stIns.items[1].nameKey === 'custom_1' && stIns.items[1].descKey === 'custom_2' &&
    stIns.items[2].id === 'i302' && stIns.items[2].nameKey === '蓝釉招财猫' && stIns.loc.length === 272,
    'addItem(state, 1) 插入下一行：新行在 index=1（原 i302 顺延到 index=2），i313 / 3★ / 10205 / glyph=custom_icon_1 / custom_1-2；loc 270→272');
  check(Core.validateWorkspace(stIns).ok, '插入下一行后校验通过');
  const appendIdx = Core.addItem(stIns, stIns.items.length);
  check(appendIdx === 49 && stIns.items[49].id === 'i314' && stIns.items[49].nameKey === 'custom_3' && stIns.loc.length === 274, 'addItem(state, length) 追加到最后一行：i314 / custom_3-4；loc 274');
  check(stIns.items[1].glyph === 'custom_icon_1' && stIns.items[49].glyph === 'custom_icon_2',
    '新增 / 右键插入共用 addItem：glyph 占位依次递增 custom_icon_1 → custom_icon_2（同批新增不重复）');
  const stGlyph = fresh();
  check(Core.nextPlaceholderGlyph(stGlyph) === 'custom_icon_1' && Core.nextPlaceholderGlyph(Core.hydrateRaw(clone(realCat), clone(realCfg), clone(realLoc), ctx.man.keys, null, ctx.mem)) === 'custom_icon_1',
    'nextPlaceholderGlyph 初始：custom_icon_1（避开现有 cassette / fan 等全部已有 glyph 与 48 图集键）');
  stGlyph.items[0].glyph = 'fan';
  stGlyph.items[1].glyph = 'custom_icon_1';
  check(Core.nextPlaceholderGlyph(stGlyph) === 'custom_icon_2' && Core.validateWorkspace(stGlyph).ok,
    'nextPlaceholderGlyph：避开已有 glyph=fan 与 custom_icon_1 → custom_icon_2；非图集 glyph（fan / custom_icon_N）仍通过 validateWorkspace（只校验非空，不限 48 图集键）');
  const stGlyphAdd = fresh();
  stGlyphAdd.items[0].glyph = 'fan';
  const gi = Core.addItem(stGlyphAdd);
  check(gi === 48 && stGlyphAdd.items[48].glyph === 'custom_icon_1' && stGlyphAdd.items[0].glyph === 'fan' && Core.validateWorkspace(stGlyphAdd).ok,
    'addItem 不改已有行 glyph（fan 保留）；新行取 custom_icon_1；非图集 glyph 校验通过');

  // ---- v0.2.7：可选 icon 字段（data:image/png;base64,...） ----
  const iconB64 = fs.readFileSync(path.join(HERE, 'evidence', 'fixtures', 'ds-icon-sample.png')).toString('base64');
  const iconDataUrl = 'data:image/png;base64,' + iconB64;
  check(Core.validateIconDataUrl(iconDataUrl).ok && Core.validateIconDataUrl('').ok && Core.validateIconDataUrl(null).ok, 'validateIconDataUrl：合法 PNG dataUrl / 空串 / null 通过（空 = 无 icon）');
  check(!Core.validateIconDataUrl('data:image/png;base64,AAAA').ok && !Core.validateIconDataUrl('data:image/jpeg;base64,AAAA').ok &&
    !Core.validateIconDataUrl('data:image/png;base64,' + Buffer.alloc(400 * 1024, 1).toString('base64')).ok,
    'validateIconDataUrl：非法 base64 / 非 PNG 签名 / 超 512KB 均拒绝');
  const stIcon = fresh();
  stIcon.items[0].icon = iconDataUrl;
  const vi = Core.validateWorkspace(stIcon);
  check(vi.ok, '带合法 icon 的 state.validateWorkspace 通过', JSON.stringify(vi.errors.slice(0, 2)));
  const pi = Core.buildPayload(stIcon);
  check(pi.catalog.items[0].icon === iconDataUrl && !Object.prototype.hasOwnProperty.call(pi.catalog.items[1], 'icon'), 'buildPayload：仅带 icon 的物品行输出 icon（其余行不带）');
  const serCat = Core.serializeCatalog(stIcon);
  const serObj = JSON.parse(serCat);
  check(Object.keys(serObj.items[0]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub,icon' && Object.keys(serObj.items[1]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub' && serCat.indexOf('"icon": "data:image/png;base64,') > 0,
    'serializeCatalog：有 icon 时字段顺序 = 10 基础字段后追加 icon；无 icon 的 47 件仍恰好 10 字段');
  const di = Core.computeDiff(stIcon, { available: true, baseline: baseObj });
  check(di.count === 1 && di.items[0].table === 'items' && di.items[0].field === 'icon' && di.items[0].kind === 'changed' && di.items[0].oldValue === '' && di.items[0].newValue === iconDataUrl && di.marks.items[0].icon === true,
    'diff：设置 icon 产生 items.icon 变更与未提交标记（oldValue 空 → 新 dataUrl）');
  check(Core.stateSnapshot(stIcon) !== Core.stateSnapshot(fresh()), 'stateSnapshot 包含 icon（设置 icon 标未保存）');
  const stBadIcon = fresh(); stBadIcon.items[0].icon = 'data:image/gif;base64,R0lGODlh';
  check(!Core.validateWorkspace(stBadIcon).ok && Core.validateWorkspace(stBadIcon).errors.some(function (e) { return e.field === 'icon'; }), 'validateWorkspace：非法 icon 报条目的 icon 字段错误');
  check(JSON.parse(Core.serializeCatalog(fresh())).items.every(function (it) { return it.icon === undefined && Object.keys(it).length === 10; }), '无 icon 时 serializeCatalog 默认 48 件仍 10 字段（格式不变）');

  // ---- v0.2.7：逻辑表分组（绑定 loc 归 owning 表；本地化文本只留通用词条） ----
  const stGroup = fresh();
  stGroup.items[0].icon = iconDataUrl;
  Core.setTableZh(stGroup, 'items', 0, 'name', '复古游戏卡带·分组');
  Core.setTableEn(stGroup, 'upgrades', 0, 'nameEn', 'Giant Titanium Claw Grouped');
  stGroup.rarities[0].accent = '#112233';
  Core.setLocEn(stGroup, Core.findLocIndexByKey(stGroup, '开始游戏'), 'Start Grouped Game');
  const gd = Core.groupDiff(stGroup, { available: true, baseline: baseObj });
  const gById = {};
  gd.groups.forEach(function (g) { gById[g.id] = g; });
  check(gd.groups.map(function (g) { return g.id; }).join(',') === 'items,categories,upgrades,consumables,rarities,settings,localization' &&
    gd.groups.map(function (g) { return g.label; }).join(',') === '物品表,类别表,强化表,道具表,星级表,全局配置,本地化文本' && gById.categories.count === 0 && gById.settings.count === 0,
    'groupDiff：逻辑表顺序 物品表/类别表/强化表/道具表/星级表/全局配置/本地化文本（无类别/预期金额改动时各 0）');
  check(gd.count === gd.groups.reduce(function (a, g) { return a + g.count; }, 0) && gd.count === gd.groups.reduce(function (a, g) { return a + g.items.length; }, 0),
    'groupDiff：各逻辑表 count 之和 == diff.count（每格恰好归一组，自洽）');
  check(gById.items.count === 3 && gById.items.items.some(function (x) { return x.table === 'items' && x.field === 'icon'; }) &&
    gById.items.items.some(function (x) { return x.table === 'items' && x.field === 'name'; }) &&
    gById.items.items.some(function (x) { return x.table === 'localization' && x.field === 'zh' && x.key === '复古游戏卡带'; }),
    'groupDiff：物品表组含 items.name / items.icon / 被 items 引用的 loc.zh（复古游戏卡带）');
  check(gById.upgrades.count === 2 && gById.upgrades.items.some(function (x) { return x.table === 'upgrades' && x.field === 'nameEn'; }) &&
    gById.upgrades.items.some(function (x) { return x.table === 'localization' && x.field === 'en' && x.key === '巨型钛金爪'; }),
    'groupDiff：强化表组含 upgrades.nameEn + 它绑定的 loc.en（巨型钛金爪），不重复出现在本地化文本组');
  check(gById.rarities.count === 1 && gById.rarities.items[0].field === 'accent' && gById.consumables.count === 0, 'groupDiff：星级表组 1 项 accent；道具有 0 项不显示');
  check(gById.localization.count === 1 && gById.localization.items[0].table === 'localization' && gById.localization.items[0].key === '开始游戏',
    'groupDiff：本地化文本组只含未绑定通用词条（开始游戏），不含绑定的 loc 变更');
  check(gById.rarities.note.indexOf('catalog') >= 0 && gById.rarities.note.indexOf('accent') >= 0 && gById.rarities.note.indexOf('sub') >= 0, 'groupDiff：星级表组注明同步 catalog 同星 accent / sub');
  const stGroupDel = fresh(); Core.deleteItem(stGroupDel, 0);
  const gdd = Core.groupDiff(stGroupDel, { available: true, baseline: baseObj });
  const gddItems = gdd.groups.filter(function (g) { return g.id === 'items'; })[0];
  check(gddItems.items.some(function (x) { return x.table === 'items' && x.field === 'id' && x.kind === 'deleted'; }) &&
    gddItems.items.some(function (x) { return x.table === 'localization' && x.kind === 'deleted' && x.key === '复古游戏卡带'; }) &&
    gdd.groups.filter(function (g) { return g.id === 'localization'; })[0].count === 0,
    'groupDiff（删除物品）：items 的 deleted 变更 + 其独占 loc 删除都归物品表组，本地化文本组不重复显示');

  // ---- v0.2.9：diffRows —— DT 风格按行聚合（原生字段；绑定本地化不重复进 cells） ----
  function drGroup(rd, id) { return rd.groups.filter(function (g) { return g.id === id; })[0]; }
  function drCell(row, field) { return (row.cells || []).filter(function (c) { return c.field === field; })[0] || null; }
  const drBase = Core.diffRows(base, { available: true, baseline: baseObj });
  check(drBase.available && drBase.groups.length === 7 && drBase.groups.every(function (g) { return g.rows.length === 0 && g.columns.length === 0 && g.nativeCount === 0 && g.boundCount === 0 && g.rowCount === 0 && g.colCount === 0; }),
    'diffRows：与基线一致时 7 个逻辑表（含 categories / settings）均 0 行 / 0 列 / 0 原生 / 0 绑定');

  // ① 新增 1 行物品：左栏「1 行 · 10 列」，右栏恰好 1 条数据行 + 10 个原生列（不是 16 条）
  const stDrNew1 = fresh(); const drNewIdx = Core.addItem(stDrNew1);
  const drNew1 = Core.diffRows(stDrNew1, { available: true, baseline: baseObj });
  const drItems1 = drGroup(drNew1, 'items'), drItemsRow1 = drItems1.rows[0] || {};
  const ITEM_DIFF9 = 'id,rarity,name,nameEn,categoryId,basePrice,price_unchanged,desc,descEn,glyph';
  check(drNewIdx === 48 && drNew1.count === 14 && drItems1.count === 14 && drItems1.rows.length === 1 && drItems1.columns.length === 10 &&
    drItems1.nativeCount === 10 && drItems1.boundCount === 4 && drItems1.rowCount === 1 && drItems1.colCount === 10,
    'diffRows ① 新增 1 行物品：物品表 1 行 · 10 列（原生 10 列；总 14 格 = 10 原生 + 4 绑定本地化随表；不是 14 行）',
    JSON.stringify({ rows: drItems1.rows.length, cols: drItems1.columns.length, nativeCount: drItems1.nativeCount, boundCount: drItems1.boundCount }));
  check(drItemsRow1.kind === 'added' && drItemsRow1.rowLabel === 'i313 · 新物品 1' && drItemsRow1.cells.length === 10 &&
    drItemsRow1.cells.map(function (c) { return c.field; }).join(',') === ITEM_DIFF9 &&
    drItemsRow1.cells.every(function (c) { return c.kind === 'added' && c.oldValue === null && c.newValue !== null; }) &&
    drCell(drItemsRow1, 'id').newValue === 'i313' && drCell(drItemsRow1, 'name').newValue === '新物品 1' &&
    drCell(drItemsRow1, 'categoryId').newValue === 'cat_001' && drCell(drItemsRow1, 'basePrice').newValue === '10205' && drCell(drItemsRow1, 'glyph').newValue === 'custom_icon_1',
    'diffRows ①：1 条新增行 = i313 · 新物品 1，10 个新增列（id/rarity/中文名/English name/类别 categoryId/…/basePrice/price_unchanged/desc/descEn/glyph），全为新增且 oldValue=null');
  check(drItems1.columns.map(function (c) { return c.field; }).join(',') === ITEM_DIFF9 &&
    !drItems1.columns.some(function (c) { return c.field === 'zh' || c.field === 'en' || c.field === 'icon'; }) &&
    !drItems1.rows.some(function (r) { return r.cells.some(function (c) { return c.field === 'zh' || c.field === 'en'; }); }),
    'diffRows ①：绑定本地化 zh/en 不作为物品表列或重复单元格；旧 category/categoryEn 列不存在；列顺序为 DIFF_FIELDS');

  // ② 新增 2 行 → 2 条数据行
  const stDrNew2 = fresh(); Core.addItem(stDrNew2); Core.addItem(stDrNew2);
  const drItems2 = drGroup(Core.diffRows(stDrNew2, { available: true, baseline: baseObj }), 'items');
  check(drItems2.rows.length === 2 && drItems2.columns.length === 10 && drItems2.nativeCount === 20 && drItems2.boundCount === 8 && drItems2.count === 28 &&
    drItems2.rows.map(function (r) { return r.kind + '|' + r.rowLabel; }).join(' ; ') === 'added|i313 · 新物品 1 ; added|i314 · 新物品 2' &&
    drItems2.rows.every(function (r) { return r.cells.length === 10; }),
    'diffRows ② 新增 2 行物品：2 条数据行（i313→i314）、10 列不变（原生 20 格 / 绑定 8 格 / 总 28 格），每行 10 个新增格',
    JSON.stringify({ rows: drItems2.rows.length, cols: drItems2.columns.length, native: drItems2.nativeCount, bound: drItems2.boundCount }));

  // ③ 强化 name + nameEn + step（含绑定 loc）：1 行 3 列，不出现 key= 重复行
  const stDrUp = fresh();
  Core.setTableZh(stDrUp, 'upgrades', 0, 'name', '巨型钛金爪·DT');
  Core.setTableEn(stDrUp, 'upgrades', 0, 'nameEn', 'Giant Titanium Claw DT');
  stDrUp.upgrades[0].step = 0.07;
  const drUp = Core.diffRows(stDrUp, { available: true, baseline: baseObj });
  const drUpG = drGroup(drUp, 'upgrades'), drUpRow = drUpG.rows[0] || {};
  check(drUpG.rows.length === 1 && drUpG.columns.map(function (c) { return c.field; }).join(',') === 'name,nameEn,step' &&
    drUpG.nativeCount === 3 && drUpG.boundCount === 2 && drUpG.count === 5 && drGroup(drUp, 'localization').count === 0,
    'diffRows ③ 强化表改 name+nameEn+step：1 行 · 3 个原生列（中文名 / English name / 每级数值 step）；另有 2 个绑定本地化格随表；本地化文本组 0 行', JSON.stringify({ rows: drUpG.rows, cols: drUpG.columns }));
  check(drUpRow.kind === 'changed' && drUpRow.rowLabel === 'clawSize · 巨型钛金爪·DT' && drUpRow.cells.length === 3 &&
    drCell(drUpRow, 'name').oldValue === '巨型钛金爪' && drCell(drUpRow, 'name').newValue === '巨型钛金爪·DT' &&
    drCell(drUpRow, 'nameEn').newValue === 'Giant Titanium Claw DT' && drCell(drUpRow, 'step').oldValue === '0.05' && drCell(drUpRow, 'step').newValue === '0.07' &&
    !drUpG.rows.some(function (r) { return r.rowLabel.indexOf('key=') >= 0; }),
    'diffRows ③：强化行 rowLabel=clawSize · 巨型钛金爪·DT，3 个 changed 格旧值→新值正确；没有 key= 的绑定本地化重复行');

  // ④ 星级表 accent + baseWeight → 1 行 2 列（同一 3★ 行聚合，不拆成两行）
  const stDrRar = fresh(); stDrRar.rarities[0].accent = '#112233'; stDrRar.rarities[0].baseWeight = 80;
  const drRarG = drGroup(Core.diffRows(stDrRar, { available: true, baseline: baseObj }), 'rarities'), drRarRow = drRarG.rows[0] || {};
  check(drRarG.rows.length === 1 && drRarG.columns.map(function (c) { return c.field; }).join(',') === 'accent,baseWeight' &&
    drRarG.nativeCount === 2 && drRarG.boundCount === 0 && drRarRow.kind === 'changed' && drRarRow.rowLabel === 'rarity=3 · 3★' && drRarRow.cells.length === 2 &&
    drCell(drRarRow, 'accent').oldValue === '#6FA8A0' && drCell(drRarRow, 'accent').newValue === '#112233' &&
    drCell(drRarRow, 'baseWeight').oldValue === '64' && drCell(drRarRow, 'baseWeight').newValue === '80',
    'diffRows ④ 星级表改 accent + baseWeight：同一 rarity=3 · 3★ 行 2 列（accent #6FA8A0→#112233 / baseWeight 64→80）');

  // ⑤ 通用本地化 zh+en → 1 行 2 列（key=custom_1 / key=开始游戏）
  const stDrLoc = fresh(); const drLocIdx = Core.findLocIndexByKey(stDrLoc, '开始游戏');
  Core.setLocZh(stDrLoc, drLocIdx, '开始游戏DT'); Core.setLocEn(stDrLoc, drLocIdx, 'Start Game DT');
  const drLocG = drGroup(Core.diffRows(stDrLoc, { available: true, baseline: baseObj }), 'localization'), drLocRow = drLocG.rows[0] || {};
  check(drLocG.rows.length === 1 && drLocG.columns.map(function (c) { return c.field; }).join(',') === 'zh,en' && drLocG.nativeCount === 2 && drLocG.boundCount === 0 &&
    drLocRow.kind === 'changed' && drLocRow.rowLabel === 'key=开始游戏' && drLocRow.cells.length === 2 &&
    drCell(drLocRow, 'zh').oldValue === '开始游戏' && drCell(drLocRow, 'zh').newValue === '开始游戏DT' &&
    drCell(drLocRow, 'en').oldValue === 'Start Game' && drCell(drLocRow, 'en').newValue === 'Start Game DT',
    'diffRows ⑤ 通用本地化 zh+en：1 行（key=开始游戏）2 列（中文文本 zh / English en）旧值→新值正确');

  // ⑥ 混合：修改行（部分列）+ 新增行 + 删除行 → 3 行；列并集 10；修改行缺的列以 cells 缺省表示（UI 渲染 —）
  const stDrMix = fresh();
  stDrMix.items[0].basePrice = 4670; stDrMix.items[0].glyph = 'cat';
  Core.addItem(stDrMix); Core.deleteItem(stDrMix, 1);
  const drMixG = drGroup(Core.diffRows(stDrMix, { available: true, baseline: baseObj }), 'items');
  const dmChanged = drMixG.rows.filter(function (r) { return r.kind === 'changed'; })[0] || {};
  const dmAdded = drMixG.rows.filter(function (r) { return r.kind === 'added'; })[0] || {};
  const dmDeleted = drMixG.rows.filter(function (r) { return r.kind === 'deleted'; })[0] || {};
  check(drMixG.rows.map(function (r) { return r.kind; }).join(',') === 'changed,added,deleted' && drMixG.rows.length === 3 &&
    drMixG.columns.map(function (c) { return c.field; }).join(',') === ITEM_DIFF9 &&
    drMixG.nativeCount === 22 && drMixG.boundCount === 8 && drMixG.count === 30,
    'diffRows ⑥ 混合修改+新增+删除：恰好 3 条数据行（modified i301 / added i313 / deleted i302）；列并集 10 个原生列；原生 22 格 / 绑定 8 格 / 总 30 格', JSON.stringify({ rows: drMixG.rows.map(function (r) { return r.kind + ':' + r.rowLabel; }), n: drMixG.nativeCount, b: drMixG.boundCount }));
  check(dmChanged.rowLabel === 'i301 · 复古游戏卡带' && dmChanged.cells.length === 2 && drCell(dmChanged, 'basePrice').oldValue === '4660' && drCell(dmChanged, 'basePrice').newValue === '4670' &&
    drCell(dmChanged, 'glyph').oldValue === 'cassette' && drCell(dmChanged, 'glyph').newValue === 'cat' && !drCell(dmChanged, 'name') && !drCell(dmChanged, 'rarity'),
    'diffRows ⑥ 修改行：只带改过的 basePrice / glyph 两格旧→新；其余原生列不在 cells（供 UI 显示 —）');
  check(dmAdded.cells.length === 10 && dmAdded.cells.every(function (c) { return c.kind === 'added' && c.oldValue === null; }) && drCell(dmAdded, 'id').newValue === 'i313' &&
    dmDeleted.rowLabel === 'i302 · 蓝釉招财猫' && dmDeleted.cells.length === 10 && dmDeleted.cells.every(function (c) { return c.kind === 'deleted' && c.newValue === null; }) &&
    drCell(dmDeleted, 'id').oldValue === 'i302' && drCell(dmDeleted, 'name').oldValue === '蓝釉招财猫' && drCell(dmDeleted, 'categoryId').oldValue === 'cat_002',
    'diffRows ⑥ 新增行只有新值（oldValue=null）；删除行按 rowLabel 聚合成 1 行 10 格旧值（newValue=null，含旧 id i302 / 旧名 蓝釉招财猫 / 旧类别 cat_002）');

  // ---- v0.2.10：按表 / 按单元格一键回退（HEAD 基线；共享 loc / 新增行 / 保留其他表） ----
  function rvCounts(st) {
    var out = {};
    Core.groupDiff(st, { available: true, baseline: baseObj }).groups.forEach(function (g) { out[g.id] = g.count; });
    return out;
  }
  function rvKey(st, key) { return Core.getEntryByKey(st, key); }
  const rvGit = { available: true, baseline: baseObj };
  // 表级组合矩阵：改物品 name+basePrice、强化 name+step（含绑定 loc）、星级 accent+baseWeight、通用 loc zh+en、新增物品 1 行。
  const rv = fresh();
  Core.setTableZh(rv, 'items', 0, 'name', '复古游戏卡带·回退矩阵'); rv.items[0].basePrice = 4670;
  Core.setTableZh(rv, 'upgrades', 0, 'name', '巨型钛金爪·回退矩阵'); Core.setTableEn(rv, 'upgrades', 0, 'nameEn', 'Giant Titanium Claw Revert Matrix'); rv.upgrades[0].step = 0.07;
  rv.rarities[0].accent = '#AA11BB'; rv.rarities[0].baseWeight = 80;
  const rvLocIdx = Core.findLocIndexByKey(rv, '开始游戏'); Core.setLocZh(rv, rvLocIdx, '开始游戏·回退矩阵'); Core.setLocEn(rv, rvLocIdx, 'Start Game Revert Matrix');
  Core.addItem(rv);
  check(rvCounts(rv).items === 17 && rvCounts(rv).categories === 0 && rvCounts(rv).upgrades === 5 && rvCounts(rv).consumables === 0 && rvCounts(rv).rarities === 2 && rvCounts(rv).localization === 2 && rv.items.length === 49 && rv.loc.length === 272,
    'v0.2.12 回退矩阵前置：items 17（新增行 14 = 10 原生 + 4 绑定 loc + i301 name/basePrice 3）/ upgrades 5 / rarities 2 / localization 2 / categories 0；49 件 / 272 loc 实际 ' + JSON.stringify(rvCounts(rv)));
  // 先回退强化表：仅 upgrades 及它拥有的绑定 loc 回 baseline；其他全保留
  const rvUp = Core.revertTable(rv, rvGit, 'upgrades');
  check(rvUp.ok && rvUp.changed && rvUp.table === 'upgrades' && rvUp.label === '强化表' && rvUp.revertedCount === 5 && rvUp.remainingCount === 0 && rvCounts(rv).upgrades === 0,
    'revertTable(upgrades)：回退 5 项到 HEAD（upgrades 归零）', JSON.stringify(rvUp));
  check(Core.getZhForKey(rv, '巨型钛金爪') === '巨型钛金爪' && Core.getEnForKey(rv, '巨型钛金爪') === 'Giant Titanium Claw' && String(rv.upgrades[0].step) === '0.05',
    'revertTable(upgrades)：强化 name/nameEn 绑定的 loc zh/en 回 baseline，step 回 0.05');
  check(rv.items.length === 49 && rv.items[0].basePrice === 4670 && Core.getZhForKey(rv, '复古游戏卡带') === '复古游戏卡带·回退矩阵' && Core.getZhForKey(rv, '开始游戏') === '开始游戏·回退矩阵' &&
    rv.rarities[0].accent === '#AA11BB' && rv.rarities[0].baseWeight === 80 && rvCounts(rv).items === 17 && rvCounts(rv).rarities === 2 && rvCounts(rv).localization === 2 && rvCounts(rv).consumables === 0,
    'revertTable(upgrades)：其他表 / 通用 loc / 新增物品 / 星级修改全部保留（items 17 / rarities 2 / localization 2）');
  // 再回退物品表：items 含新增行与绑定 loc 归零；accent 派生自当前（未回退的）星级；星级/通用 loc 保留
  const rvItems = Core.revertTable(rv, rvGit, 'items');
  check(rvItems.ok && rvItems.changed && rvItems.table === 'items' && rvItems.revertedCount === 17 && rvItems.remainingCount === 0 &&
    rv.items.length === 48 && rv.loc.length === 270 && !rvKey(rv, 'custom_1') && !rvKey(rv, 'custom_2') && rv.items[0].basePrice === 4660 && Core.getZhForKey(rv, '复古游戏卡带') === '复古游戏卡带' && Core.getEnForKey(rv, '复古游戏卡带') === 'Retro Game Cartridge',
    'revertTable(items)：恢复 HEAD 48 件（新增物品移除 + custom_1/2 loc 清理）、basePrice/name 及绑定 loc 回 baseline；items 17→0', JSON.stringify(rvItems));
  check(rv.rarities[0].accent === '#AA11BB' && rv.rarities[0].baseWeight === 80 && Core.itemColors(rv, 3).accent === '#AA11BB' && Core.getZhForKey(rv, '开始游戏') === '开始游戏·回退矩阵' &&
    rvCounts(rv).rarities === 2 && rvCounts(rv).localization === 2,
    'revertTable(items)：当前星级未提交改动保留（#AA11BB / 80）且物品派生色取当前星级；通用 loc 修改保留；items 回退后剩 rarities 2 + localization 2');
  // 再回退星级表 → 只影响 rarities
  const rvRar = Core.revertTable(rv, rvGit, 'rarities');
  check(rvRar.ok && rvRar.changed && rvRar.revertedCount === 2 && rvCounts(rv).rarities === 0 && rv.rarities[0].accent === '#6FA8A0' && rv.rarities[0].baseWeight === 64 &&
    Core.itemColors(rv, 3).accent === '#6FA8A0' && rvCounts(rv).localization === 2 && rvCounts(rv).items === 0,
    'revertTable(rarities)：恢复 HEAD 4 行（accent #6FA8A0 / baseWeight 64）→ 派生色同步回 baseline；通用 loc 修改仍保留（localization 2）');
  // 最后回退通用本地化
  const rvLoc = Core.revertTable(rv, rvGit, 'localization');
  check(rvLoc.ok && rvLoc.changed && rvLoc.revertedCount === 2 && rvCounts(rv).localization === 0 && Core.getZhForKey(rv, '开始游戏') === '开始游戏' && Core.getEnForKey(rv, '开始游戏') === 'Start Game' &&
    Core.computeDiff(rv, rvGit).count === 0,
    'revertTable(localization)：只还原未绑定通用词条 zh/en → 开始游戏 回 baseline；全部回退后 diff=0');
  check(Core.revertTable(rv, rvGit, 'upgrades').ok && Core.revertTable(rv, rvGit, 'upgrades').revertedCount === 0, 'revertTable：已无 diff 的表再回退 → ok:true changed:false 安全无操作');
  check(!Core.revertTable(rv, { available: false }, 'items').ok && !Core.revertTable(rv, rvGit, 'no_such').ok, 'revertTable：无 Git/baseline 或未知表 → ok:false 明确拒绝');

  // 删除行 / 共享 key 的表级回退
  const rvDel = fresh(); Core.deleteItem(rvDel, 0);
  check(Core.revertTable(rvDel, rvGit, 'items').ok && rvDel.items.length === 48 && rvDel.loc.length === 270 && Core.getZhForKey(rvDel, '复古游戏卡带') === '复古游戏卡带' && rvCounts(rvDel).items === 0,
    'revertTable(items) 恢复被删行：deleteItem(i301) 后回退 → 48 件 / 270 loc / 旧名与独占名称/描述绑定词恢复 / diff 0');
  const rvShared = fresh(); Core.setCategoryZh(rvShared, 2, '潮流手办·回退');
  check(rvCounts(rvShared).categories === 1 && rvCounts(rvShared).items === 0, '前置：改共享类别 cat_003 zh → diff 只在 categories 1 项（不重复计入 items，两行物品共享派生）', JSON.stringify(rvCounts(rvShared)));
  const rvCatRes = Core.revertTable(rvShared, rvGit, 'categories');
  check(rvCatRes.ok && rvCatRes.revertedCount === 1 && rvCatRes.label === '类别表' && rvShared.categories[2].zh === '潮流手办' && rvShared.items[2].categoryId === 'cat_003' && rvShared.items[13].categoryId === 'cat_003' && Core.buildPayload(rvShared).catalog.items[2].category === '潮流手办' && rvCounts(rvShared).categories === 0,
    'revertTable(categories)：恢复类别基线（cat_003 zh 潮流手办），物品 categoryId 不变并同步显示；diff 0');
  // localization 回退不能动绑定 loc
  const rvGeneric = fresh(); const rvBoundKey = rvGeneric.items[0].nameKey;
  Core.setTableZh(rvGeneric, 'items', 0, 'name', '复古游戏卡带·绑定保留'); Core.setLocZh(rvGeneric, Core.findLocIndexByKey(rvGeneric, '开始游戏'), '开始游戏·通用改');
  const rvl = Core.revertTable(rvGeneric, rvGit, 'localization');
  check(rvl.ok && rvl.revertedCount === 1 && Core.getZhForKey(rvGeneric, '开始游戏') === '开始游戏' && Core.getZhForKey(rvGeneric, rvBoundKey) === '复古游戏卡带·绑定保留' &&
    rvGeneric.items[0].nameKey === rvBoundKey && rvCounts(rvGeneric).items === 2,
    'revertTable(localization)：只还原通用词条（开始游戏 zh）；绑定 items 的 loc 及其物品 name 仍为当前未提交值（items 2 保留）');
  // 星级表回退保留 items 其他修改
  const rvItemKeep = fresh(); rvItemKeep.items[0].basePrice = 4671; rvItemKeep.rarities[0].accent = '#334455';
  check(Core.revertTable(rvItemKeep, rvGit, 'rarities').ok && rvItemKeep.items[0].basePrice === 4671 && rvItemKeep.rarities[0].accent === '#6FA8A0' && rvCounts(rvItemKeep).items === 1 && rvCounts(rvItemKeep).rarities === 0,
    'revertTable(rarities)：只还原星级 4 行（accent baseline）；保留 item basePrice 4671 修改（items 1）');
  // 道具表回退：仅 consumables 及其绑定 loc 回 baseline，保留 items 修改
  const rvCons = fresh(); const rvConsNameKey = rvCons.consumables[0].nameKey;
  Core.setTableZh(rvCons, 'consumables', 0, 'name', '狂热幸运券·回退'); Core.setTableEn(rvCons, 'consumables', 0, 'nameEn', 'Fever Ticket Revert'); rvCons.consumables[0].baseCost = 9000; rvCons.items[0].basePrice = 4672;
  const rvConsRes = Core.revertTable(rvCons, rvGit, 'consumables');
  check(rvConsRes.ok && rvConsRes.changed && rvConsRes.table === 'consumables' && rvConsRes.label === '道具表' && rvConsRes.revertedCount === 5 && rvConsRes.remainingCount === 0 &&
    rvCounts(rvCons).consumables === 0 && rvCounts(rvCons).items === 1 && String(rvCons.consumables[0].baseCost) === '8000' &&
    Core.getZhForKey(rvCons, rvConsNameKey) === '狂热幸运券 ' && Core.getEnForKey(rvCons, rvConsNameKey) === 'Fever Ticket' && rvCons.items[0].basePrice === 4672,
    'revertTable(consumables)：道具表 name/nameEn/baseCost 及绑定 loc 共 5 项回 baseline（狂热幸运券 / Fever Ticket / baseCost 8000）；items 修改 4672 保留（items 1）', JSON.stringify(rvConsRes));
  // 旧 schema 无 rarities 的基线：回退按现有默认 4 行语义
  const rvOldBase = makeOldSchemaBaseline(realCat, realCfg, realLoc);
  const rvOld = fresh(); rvOld.rarities[0].accent = '#123456';
  const rvOldRes = Core.revertTable(rvOld, { available: true, baseline: rvOldBase }, 'rarities');
  check(rvOldRes.ok && rvOld.rarities.length === 4 && rvOld.rarities[0].accent === '#6FA8A0' && rvOld.rarities[0].baseWeight === 64,
    'revertTable(rarities) 旧 schema 无 rarities 基线：回退为默认 4 行（#6FA8A0 / 64；按现有 baseline 语义）');

  // ---- 单元格级回退 ----
  // 物品：basePrice 与 nameEn 独立；只回退被右键的一格
  const rc1 = fresh(); rc1.items[0].basePrice = 4680; Core.setTableEn(rc1, 'items', 0, 'nameEn', 'Changed EN Cell');
  const rcBaseInfo = Core.cellRevertInfo(rc1, rvGit, 'items', 0, 'basePrice');
  check(rcBaseInfo.ok && rcBaseInfo.changed && !rcBaseInfo.addedRow && rcBaseInfo.fieldLabel.indexOf('basePrice') >= 0 && String(rcBaseInfo.oldValue) === '4660' && String(rcBaseInfo.newValue) === '4680',
    'cellRevertInfo(items.basePrice)：changed / oldValue 4660 / newValue 4680 / fieldLabel');
  const rcBaseRes = Core.revertCell(rc1, rvGit, 'items', 0, 'basePrice');
  check(rcBaseRes.ok && rcBaseRes.changed && !rcBaseRes.addedRow && rc1.items[0].basePrice === 4660 && Core.getEnForKey(rc1, '复古游戏卡带') === 'Changed EN Cell' && rvCounts(rc1).items === 2,
    'revertCell(basePrice)：只还原 basePrice 4660；同格行的 nameEn 改动保留（items 仍有 nameEn+绑定 loc.en 2 项）');
  check(Core.revertCell(rc1, rvGit, 'items', 0, 'nameEn').ok && Core.getEnForKey(rc1, '复古游戏卡带') === 'Retro Game Cartridge' && Core.computeDiff(rc1, rvGit).count === 0,
    'revertCell(nameEn)：还原绑定 loc.en 到 baseline → 该行彻底回退，diff 0');
  // 未改格 / 只读派生字段
  const rcUnchanged = Core.cellRevertInfo(rc1, rvGit, 'items', 0, 'basePrice');
  check(rcUnchanged.ok && rcUnchanged.changed === false, 'cellRevertInfo：已与 HEAD 一致格 → ok:true changed:false（UI 不弹回退菜单、不劫持原生右键）');
  check(Core.cellRevertInfo(fresh(), rvGit, 'upgrades', 0, 'id').ok === false && Core.cellRevertInfo(fresh(), rvGit, 'rarities', 0, 'rarity').ok === false && Core.cellRevertInfo(fresh(), rvGit, 'items', 0, 'accent').ok === false,
    'cellRevertInfo：只读 / 非可编辑字段（upgrades.id、rarities.rarity、items.accent）→ ok:false');
  // 类别表单格 zh / en + 物品 categoryId 下拉单格回退
  const rcShared = fresh(); Core.setCategoryZh(rcShared, 2, '潮流手办·单格'); Core.setCategoryEn(rcShared, 2, 'Trendy Custom');
  const rcCZ = Core.cellRevertInfo(rcShared, rvGit, 'categories', 2, 'zh');
  check(rcCZ.ok && rcCZ.changed && !rcCZ.addedRow && rcCZ.oldValue === '潮流手办' && rcCZ.newValue === '潮流手办·单格' && rcCZ.rowLabel === 'cat_003 · 潮流手办·单格' && rvCounts(rcShared).categories === 2,
    'cellRevertInfo(categories.zh)：只改类别表一格 → categories 2 项（zh+en），items 0（不重复计物品）');
  check(Core.revertCell(rcShared, rvGit, 'categories', 2, 'zh').ok && rcShared.categories[2].zh === '潮流手办' && rcShared.categories[2].en === 'Trendy Custom' && Core.buildPayload(rcShared).catalog.items[2].category === '潮流手办' && Core.buildPayload(rcShared).catalog.items[13].category === '潮流手办' && rcShared.categories[2].en === 'Trendy Custom' && rvCounts(rcShared).categories === 1,
    'revertCell(categories.zh)：只还原类别 zh → 潮流手办，两引用物品 catalog category 同步；类别 en 仍 Trendy Custom');
  check(Core.revertCell(rcShared, rvGit, 'categories', 2, 'en').ok && rcShared.categories[2].en === 'Designer Toys' && Core.computeDiff(rcShared, rvGit).count === 0,
    'revertCell(categories.en)：回退 en → Designer Toys；类别单格回退 diff=0');
  const rcCatSel = fresh(); Core.setItemCategoryId(rcCatSel, 0, 'cat_002');
  const rcCatSelInfo = Core.cellRevertInfo(rcCatSel, rvGit, 'items', 0, 'categoryId');
  check(rcCatSelInfo.ok && rcCatSelInfo.changed && rcCatSelInfo.fieldLabel === '类别' && rcCatSelInfo.oldValue === 'cat_001' && rcCatSelInfo.newValue === 'cat_002' && rvCounts(rcCatSel).items === 1 && rvCounts(rcCatSel).categories === 0,
    'cellRevertInfo(items.categoryId)：换类别只产生 items 1 项（field categoryId，old cat_001 → new cat_002；UI 显示 怀旧潮玩→工艺摆件）');
  check(Core.revertCell(rcCatSel, rvGit, 'items', 0, 'categoryId').ok && rcCatSel.items[0].categoryId === 'cat_001' && Core.buildPayload(rcCatSel).catalog.items[0].category === '怀旧潮玩' && Core.computeDiff(rcCatSel, rvGit).count === 0,
    'revertCell(items.categoryId)：回退下拉选中类别 → cat_001，catalog category 同步回 怀旧潮玩；diff0');
  const rcAddCat = fresh(); const rcAddCatIdx = Core.addCategory(rcAddCat);
  check(rcAddCatIdx === 50 && rcAddCat.categories[50].id === 'cat_051' && rcAddCat.categories[50].zh === '新类别 1' && rcAddCat.categories[50].en === 'New Category 1' && rcAddCat.loc.length === 270, 'addCategory：自动 cat_051 / 新类别 1 / New Category 1，不增加 loc 词条');
  check(Core.cellRevertInfo(rcAddCat, rvGit, 'categories', 50, 'zh').addedRow === true, 'cellRevertInfo(新增类别 zh)：addedRow=true（任意格回退移除整行）');
  check(Core.revertCell(rcAddCat, rvGit, 'categories', 50, 'zh').ok && rcAddCat.categories.length === 50 && Core.computeDiff(rcAddCat, rvGit).count === 0, 'revertCell(新增类别任意格)：未使用则移除整行；categories 恢复 50、diff0');
  const rcAddCatUsed = fresh(); const rcAddCatUsedIdx = Core.addCategory(rcAddCatUsed); const rcNewCatId = rcAddCatUsed.categories[rcAddCatUsedIdx].id; rcAddCatUsed.items[0].categoryId = rcNewCatId;
  const rcAddCatUsedInfo = Core.cellRevertInfo(rcAddCatUsed, rvGit, 'categories', rcAddCatUsedIdx, 'en');
  const rcAddCatUsedRes = Core.revertCell(rcAddCatUsed, rvGit, 'categories', rcAddCatUsedIdx, 'en');
  check(rcAddCatUsedInfo.addedRow === true && rcAddCatUsedRes.ok === false && rcAddCatUsedRes.reason === 'category-in-use' && rcAddCatUsedRes.error.includes('仍被 1 件物品使用，不能删除') && rcAddCatUsed.categories.length === 51 && rcAddCatUsed.items[0].categoryId === rcNewCatId && Core.validateWorkspace(rcAddCatUsed).ok,
    'revertCell(新增类别任意格，被引用)：阻止移除整行（ok:false, category-in-use「仍被 1 件物品使用，不能删除」），类别仍在、不崩溃');
  Core.revertCell(rcAddCatUsed, rvGit, 'items', 0, 'categoryId');
  check(rcAddCatUsed.items[0].categoryId === 'cat_001' && Core.revertCell(rcAddCatUsed, rvGit, 'categories', rcAddCatUsedIdx, 'en').ok && rcAddCatUsed.categories.length === 50, '把引用该新增类别的物品 categoryId 先回退到 cat_001 → 新增类别使用件数 0，可再右键任意格回退移除整行');
  const rcCatTable = fresh(); Core.setCategoryZh(rcCatTable, 2, '潮流手办·表回退'); rcCatTable.items[0].basePrice = 4682;
  const rcCatTableRes = Core.revertTable(rcCatTable, rvGit, 'categories');
  check(rcCatTableRes.ok && rcCatTableRes.revertedCount === 1 && rcCatTable.categories[2].zh === '潮流手办' && rcCatTable.items[0].basePrice === 4682 && rvCounts(rcCatTable).items === 1 && rvCounts(rcCatTable).categories === 0,
    'revertTable(categories)：只还原类别表 1 项，items 的 basePrice 4682 修改保留（items 1 / categories 0）');
  const rcCatNewRef = fresh(); const rcNewCatIdx2 = Core.addCategory(rcCatNewRef); rcCatNewRef.items[0].categoryId = rcCatNewRef.categories[50].id;
  const rcCatNewRefUsages = Core.categoryUsage(rcCatNewRef);
  check(rcCatNewRefUsages['cat_051'] === 1 && Core.validateWorkspace(rcCatNewRef).ok, '新增类别 cat_051 被 i301 引用后校验通过（使用件数 1，分类仍有效）');
  const rcCatNewBack = Core.revertTable(rcCatNewRef, rvGit, 'categories');
  const rcCatNewVal = Core.validateWorkspace(rcCatNewRef);
  check(rcCatNewBack.ok && rcCatNewBack.changed && rcCatNewRef.categories.length === 50 && rcCatNewRef.items[0].categoryId === 'cat_051' && !rcCatNewVal.ok && rcCatNewVal.errors.some(function (e) { return e.table === 'items' && e.field === 'categoryId'; }) && rcCatNewRef.items[0].basePrice === 4660,
    '表级 revertTable(categories) 回退掉被引用的新增 cat_051：不崩溃；保留物品引用 → 校验报 items.categoryId 无效（提示先改物品类别）');
  // 星级 accent / baseWeight 单格
  const rcRar = fresh(); rcRar.rarities[0].accent = '#aa11bb'; rcRar.rarities[0].baseWeight = 81;
  check(Core.cellRevertInfo(rcRar, rvGit, 'rarities', 0, 'accent').changed && Core.cellRevertInfo(rcRar, rvGit, 'rarities', 0, 'accent').oldValue === '#6FA8A0' &&
    Core.revertCell(rcRar, rvGit, 'rarities', 0, 'accent').ok && rcRar.rarities[0].accent === '#6FA8A0' && rcRar.rarities[0].baseWeight === 81 && Core.itemColors(rcRar, 3).accent === '#6FA8A0' && rvCounts(rcRar).rarities === 1,
    'revertCell(rarities.accent)：只还原 accent（#aa11bb→#6FA8A0），baseWeight 81 保留；派生色同步回 baseline；rarities 仍有 1 项');
  check(Core.revertCell(rcRar, rvGit, 'rarities', 0, 'baseWeight').ok && rcRar.rarities[0].baseWeight === 64 && Core.computeDiff(rcRar, rvGit).count === 0,
    'revertCell(rarities.baseWeight)：还原 64 → 星级表 diff 0');
  // 通用 loc zh / en 单格
  const rcLoc = fresh(); const rcLocI = Core.findLocIndexByKey(rcLoc, '开始游戏'); Core.setLocZh(rcLoc, rcLocI, '开始游戏·单格'); Core.setLocEn(rcLoc, rcLocI, 'Start Game Cell');
  check(Core.revertCell(rcLoc, rvGit, 'localization', rcLocI, 'en').ok && Core.getZhForKey(rcLoc, '开始游戏') === '开始游戏·单格' && Core.getEnForKey(rcLoc, '开始游戏') === 'Start Game' && rvCounts(rcLoc).localization === 1,
    'revertCell(localization.en)：只回退 en 到 Start Game；zh 仍为修改值（localization 1）');
  check(Core.revertCell(rcLoc, rvGit, 'localization', rcLocI, 'zh').ok && Core.computeDiff(rcLoc, rvGit).count === 0, 'revertCell(localization.zh)：回退 zh → 通用词条 diff 0');
  // 新增物品：任意格回退 → 整行 + 独占 loc 移除；其他修改保留
  const rcAdd = fresh(); rcAdd.items[0].basePrice = 4681; const rcAddIdx = Core.addItem(rcAdd); Core.setTableEn(rcAdd, 'items', rcAddIdx, 'nameEn', 'Basket Ball');
  const rcAddInfo = Core.cellRevertInfo(rcAdd, rvGit, 'items', rcAddIdx, 'glyph');
  check(rcAddInfo.ok && rcAddInfo.changed && rcAddInfo.addedRow && rcAddInfo.fieldLabel === 'glyph' && rcAddInfo.rowLabel === 'i313 · 新物品 1', 'cellRevertInfo(新增物品 glyph)：addedRow=true，菜单文案提示整行移除', JSON.stringify(rcAddInfo));
  const rcAddRes = Core.revertCell(rcAdd, rvGit, 'items', rcAddIdx, 'glyph');
  check(rcAddRes.ok && rcAddRes.changed && rcAddRes.addedRow && rcAddRes.removedRow && rcAdd.items.length === 48 && rcAdd.loc.length === 270 && !rvKey(rcAdd, 'custom_1') && !rvKey(rcAdd, 'custom_2') && rcAdd.items[0].basePrice === 4681 && rvCounts(rcAdd).items === 1 && rvCounts(rcAdd).localization === 0,
    'revertCell(新增物品任意格 glyph)：移除整条新增行 + 独占 custom_1/2（名称/描述）loc（49→48 / 272→270）；其他行 basePrice 4681 仍保留（items 1）');
  // 新增通用 loc：任意格回退 → 移除整条；已有通用 loc 修改保留
  const rcAddLoc = fresh(); Core.setLocEn(rcAddLoc, Core.findLocIndexByKey(rcAddLoc, '开始游戏'), 'Start Game Keep'); const rcNewLocI = Core.addLocEntry(rcAddLoc); rcAddLoc.loc[rcNewLocI].zh = '新增词条'; rcAddLoc.loc[rcNewLocI].en = 'New Entry';
  const rcAddLocInfo = Core.cellRevertInfo(rcAddLoc, rvGit, 'localization', rcNewLocI, 'en');
  check(rcAddLocInfo.ok && rcAddLocInfo.addedRow && rcAddLocInfo.rowLabel === 'key=custom_1', 'cellRevertInfo(新增通用词条 en)：addedRow=true / key=custom_1');
  check(Core.revertCell(rcAddLoc, rvGit, 'localization', rcNewLocI, 'en').ok && rcAddLoc.loc.length === 270 && !rvKey(rcAddLoc, 'custom_1') && Core.getEnForKey(rcAddLoc, '开始游戏') === 'Start Game Keep' && rvCounts(rcAddLoc).localization === 1,
    'revertCell(新增通用词条任意格 en)：移除整条自定义词条（271→270），已有通用词条 en 修改保留（localization 1）');
  // 改 items id 后按 nameKey 识别旧行 → 回退 id 一格而非移除整行
  const rcId = fresh(); rcId.items[0].id = 'i999';
  const rcIdInfo = Core.cellRevertInfo(rcId, rvGit, 'items', 0, 'id');
  check(rcIdInfo.ok && rcIdInfo.changed && !rcIdInfo.addedRow && String(rcIdInfo.oldValue) === 'i301', 'cellRevertInfo(改 id 的旧行)：按 nameKey 识别为旧行（不是 addedRow），oldValue=i301');
  check(Core.revertCell(rcId, rvGit, 'items', 0, 'id').ok && rcId.items.length === 48 && rcId.items[0].id === 'i301' && Core.computeDiff(rcId, rvGit).count === 0, 'revertCell(id)：恢复 i301（保留整行），diff 0');

  // ---- v0.2.7：英文同步目标解析（表/本地化共用） ----
  const rt1 = Core.resolveEnTarget(base, 'items', 0, 'nameEn');
  const rt2 = Core.resolveEnTarget(base, 'localization', keyIdx(base, '开始游戏'), 'en');
  check(rt1.ok && rt1.key === '复古游戏卡带' && rt1.zh === '复古游戏卡带' && rt1.entry === Core.getEntryByKey(base, '复古游戏卡带') &&
    rt2.ok && rt2.key === '开始游戏' && rt2.zh === '开始游戏' && !Core.resolveEnTarget(base, 'items', 0, 'badField').ok,
    'resolveEnTarget：items.nameEn → key 复古游戏卡带；localization.en → key 开始游戏；非法目标返回 ok=false');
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
  check(repMo2.added.length === 1 && readJson(manPath).keys.includes('新增代码词条') && readJson(manPath).keys.length === 11,
    '新代码词条：--missing-only 后 builtin-keys = 10 条通用代码词条 + 新代码词条 = 11 条（非代码的用户改名 词条不算内置）');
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
    check(data.server && data.server.appVersion === '0.2.21' && Array.isArray(data.server.features) && data.server.features.indexOf('price_unchanged') >= 0 && typeof data.server.pid === 'number',
      'GET /api/data 带 server 能力标记（appVersion 0.2.21 / features 含 price_unchanged / pid）', JSON.stringify(data.server));
    check(data.catalog.items.length === 48 && data.config.upgrades.length === 6 && data.config.consumables.length === 2 && data.localization.entries.length === N, 'GET 条目数：48 / 6 / 2 / ' + N);
    check(Array.isArray(data.config.rarities) && data.config.rarities.length === 4 && data.config.rarities.map(function (r) { return r.rarity; }).join(',') === '3,4,5,6', 'GET config.rarities：4 行（3,4,5,6★）');
    check(data.config.rarities.every(function (r, i) { return Object.keys(r).join(',') === RARITY_FIELDS && r.accent === EXPECTED_RARITIES[i].accent && r.sub === EXPECTED_RARITIES[i].sub && r.baseWeight === EXPECTED_RARITIES[i].baseWeight && r.priceWeightExponent === EXPECTED_RARITIES[i].priceWeightExponent; }), 'GET config.rarities：字段顺序/默认值正确');
    check(!('builtinItemIds' in data.meta) && Object.keys(data.meta).sort().join(',') === 'builtinKeys,loadedAt,paths', 'GET meta 不再有 builtinItemIds（仅 builtinKeys / paths / loadedAt；原 48 件物品可删）');
    check(data.catalog.items[0].accent === '#6FA8A0' && data.catalog.items[0].sub === '#3F6F68' && data.catalog.items[12].accent === '#9A82B8' && data.catalog.items[24].accent === '#D8B25C' && data.catalog.items[36].accent === '#C24C58', 'GET 物品 accent/sub 由星级表派生（3/4/5/6★ 主色）');
    check(data.localization.entries.every(function (e) { return Object.keys(e).join(',') === 'key,zh,en'; }), 'GET localization 为 key/zh/en 结构');
    check(data.catalog.items[0].nameKey === '复古游戏卡带' && data.catalog.items[0].categoryId === 'cat_001' && data.catalog.items[0].category === '怀旧潮玩' && data.catalog.items[0].descKey === '八位机时代的绝版金卡，外壳磨得发亮，仍能读出像素小人的呼吸。据说这是某间午夜游戏厅最后一盘未开封的存货。' && !('categoryKey' in data.catalog.items[0]) && !('categoryEn' in data.catalog.items[0]), 'GET 物品：name/desc 绑定 key、categoryId=cat_001、category=怀旧潮玩；无 categoryKey/categoryEn');
    check(data.catalog.items[0].nameEn === 'Retro Game Cartridge' && data.config.categories.length === 50 && data.config.categories[0].id === 'cat_001' && data.catalog.items[2].categoryId === data.catalog.items[13].categoryId && data.catalog.items[2].category === '潮流手办', 'GET：name English 由 key 派生；config.categories 50 条；i303/i404 共享 cat_003 潮流手办');
    check(data.config.upgrades[0].nameKey === '巨型钛金爪' && data.config.upgrades[0].nameEn === 'Giant Titanium Claw', 'GET 强化 nameKey/nameEn 正确（clawSize）');
    check(data.config.consumables[0].nameKey === FEVER_KEY && data.config.consumables[0].name === FEVER_KEY && data.config.consumables[0].nameEn === FEVER_EN, 'GET 道具 fever：key=「狂热幸运券 」/ zh=「狂热幸运券 」/ en=Fever Ticket（用户数据保留）');
    check(Array.isArray(data.glyphMap.glyphs) && data.glyphMap.glyphs.length === 48 && data.glyphMap.columns === 8 && data.glyphMap.rows === 6 && data.glyphMap.tile === 384 && data.glyphMap.atlasUrl === '/api/atlas.png', 'GET glyphMap：48 glyph / 8×6 / tile 384 / atlasUrl');
    check(Array.isArray(data.translationMemory) && data.translationMemory.length === 318, 'GET translationMemory 318 条');
    check(Array.isArray(data.meta.builtinKeys) && data.meta.builtinKeys.length === manifestKeys.length && data.meta.builtinKeys.length === 158 && data.meta.builtinKeys.includes('开始游戏') && !data.meta.builtinKeys.includes(FEVER_KEY) && !data.meta.builtinKeys.includes('复古游戏卡带'),
      'GET meta.builtinKeys = 158 条通用内置 key（含 开始游戏；不含表内绑定词 狂热幸运券 / 复古游戏卡带）');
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
    check(tm.status === 200 && tm.body.entries.length === 318, '/api/translation-memory 返回 318 条');
    const gm = await httpJson(server.url + 'api/glyph-map');
    check(gm.status === 200 && gm.body.glyphs.length === 48 && gm.body.columns === 8, '/api/glyph-map 返回 48 glyph 映射');
    const health = await httpJson(server.url + 'api/health');
    check(health.status === 200 && health.body.version === 2 && health.body.appVersion === '0.2.21' && Array.isArray(health.body.features) && health.body.features.indexOf('price_unchanged') >= 0 && health.body.atlasAvailable === true && health.body.memoryCount === 318 && health.body.builtinCount === 158 && !('builtinItemCount' in health.body) && health.body.aiModel === 'deepseek-flash' && health.body.aiMock === true,
      '/api/health：version 2 / appVersion 0.2.21 / features 含 price_unchanged / atlasAvailable / memoryCount 318 / builtinCount 158 / aiModel deepseek-flash / aiMock');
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
    const jsText = await jsRes.text();
    check(jsRes.status === 200 && jsText.includes('syncEnFromMemory'), 'GET /editor.js 可访问新交互');
    check(jsText.includes('serverSupportsPriceUnchanged') && jsText.includes('STALE_SERVER_PRICE_MSG') && jsText.includes('当前页面已禁止保存/提交'),
      'editor.js 带旧 serve.py 能力检测：旧进程时提示重启并禁止保存/提交（防止 price_unchanged 被丢）');
    check((await httpJson(server.url + 'api/nope')).status === 404, '未知 /api/* 返回 404 JSON');

    // ---- 基线保存（GET → POST）：幂等 ----
    let before = projectHashes(repo);
    let payload = { catalog: { items: data.catalog.items }, config: data.config, localization: data.localization };
    let r = await postPayload(server.url, payload);
    let after = projectHashes(repo);
    check(r.status === 200 && r.body && r.body.ok === true, '基线 POST /api/save 成功', 'status=' + r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(sameHashes(before, after), '无修改回存：三份文件字节不变（幂等）');
  check(JSON.stringify(after) === JSON.stringify({ catalog: hashFile(REAL.catalog), config: hashFile(REAL.config), localization: hashFile(REAL.localization) }), '临时仓库保存后的三文件与稳定 fixture（c72aa94 快照）逐字节一致（含 CRLF 换行风格）');
    const sum0 = r.body.summary || {};
    check(sum0.items === 48 && sum0.rarities === 4 && sum0.upgrades === 6 && sum0.consumables === 2 && sum0.localizationEntries === N, '保存摘要：48 / 4 / 6 / 2 / ' + N);
    check(sum0.bytes && sum0.totalBytes === sum0.bytes.catalog + sum0.bytes.config + sum0.bytes.localization && sum0.totalBytes > 0, '保存摘要：bytes / totalBytes 正确');
    check(typeof sum0.savedAt === 'string' && !isNaN(new Date(sum0.savedAt).getTime()) && typeof sum0.elapsedMs === 'number', '保存摘要：savedAt 合法时间 + elapsedMs');
    check(r.body.catalog.items[0].nameKey === '复古游戏卡带' && r.body.git && r.body.git.head.hash === head0, '保存响应回读数据 + git 信息（HEAD 未动）');
    check(head() === head0, '单纯保存不产生 Git 提交');

    // ---- price_unchanged：false→true→保存→响应/磁盘/GET 回读→恢复 false（旧 serve.py 曾静默丢该列） ----
    const pcBaselineHash = hashFile(p.catalog);
    let stPc = await freshState();
    check(stPc.items[0].price_unchanged === false, 'price_unchanged：基线 false');
    stPc.items[0].price_unchanged = true;
    check(Core.validateWorkspace(stPc).ok, 'price_unchanged：改 true 后校验通过');
    r = await postPayload(server.url, Core.buildPayload(stPc));
    let pcCatDisk = readJson(p.catalog);
    check(r.status === 200 && r.body && r.body.ok === true && r.body.catalog.items[0].price_unchanged === true && pcCatDisk.items[0].price_unchanged === true && Object.keys(pcCatDisk.items[0])[5] === 'price_unchanged',
      'price_unchanged=true 保存：响应 true / 磁盘 true / 字段位于 basePrice 后', 'status=' + r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    let gPc = await getData(server.url);
    check(gPc.body.catalog.items[0].price_unchanged === true && gPc.body.server && gPc.body.server.features.indexOf('price_unchanged') >= 0,
      'price_unchanged=true 保存后 GET 回读仍为 true（不再变 false），且响应仍带 server 能力标记', JSON.stringify(gPc.body.catalog.items[0].price_unchanged));
    let stPcBack = Core.hydrateWorkspace(gPc.body);
    stPcBack.items[0].price_unchanged = false;
    r = await postPayload(server.url, Core.buildPayload(stPcBack));
    check(r.status === 200 && r.body && r.body.ok === true && readJson(p.catalog).items[0].price_unchanged === false && hashFile(p.catalog) === pcBaselineHash,
      'price_unchanged 恢复 false 保存成功，catalog 字节回到基线（后续用例从原基线开始）');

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
    check(Object.keys(catDisk.items[0]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub', 'A. catalog.json 只有 10 个字段（无 key / English 字段）');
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
    check(shot.body.meta.builtinKeys.length === 158 && !shot.body.meta.builtinKeys.includes('custom_1'), 'D2. 自定义 key 不进入 builtinKeys（仍 158 条通用内置）');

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
    check(c.message === commitMessage && c.pushed === true && !c.pushError && JSON.stringify(c.files.slice().sort()) === JSON.stringify(DATA_RELS.slice().sort()), 'G4. commit.message 正确、files=三份数据、pushed=true（自动 push 成功）');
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
    const apiBare = bareOf(repo);
    const branchNow = runGitText(repo, ['rev-parse', '--abbrev-ref', 'HEAD']).stdout;
    check(runGitText(apiBare, ['rev-parse', 'HEAD']).stdout === newHead && runGitText(repo, ['ls-remote', 'origin', 'refs/heads/' + branchNow]).stdout.indexOf(newHead) >= 0,
      'G4b. 自动 push 成功：临时 bare remote HEAD 与 git ls-remote 均前进到新 HEAD');
    check(commitBody.git.ahead === 0 && commitBody.git.hasUpstream === true && !!commitBody.git.upstream, 'G4c. 响应 git：ahead=0 / hasUpstream / upstream（' + commitBody.git.upstream + '）');
    check(commitBody.git.baseline && commitBody.git.baseline.localization.entries[0].key === '亿万娃娃屋', 'G4. 响应基线刷新为新 schema HEAD（含 key）');
    check(commitBody.summary && commitBody.summary.items === 48 && commitBody.summary.localizationEntries === N, 'G4. 响应 summary 含条目数/字节/时间');
    shot = await getData(server.url);
    check(shot.body.git.head.hash === newHead && shot.body.git.baseline.catalog.items[0].name === '复古游戏卡带·改', 'G4. 提交后重新 GET：git 基线/HEAD 为新提交内容');
    check(shot.body.git.ahead === 0 && shot.body.git.hasUpstream === true, 'G4. 提交后重新 GET：git.ahead=0 / hasUpstream=true（已同步）');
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
    check(rc.body.commit && rc.body.commit.pushed === true && runGitText(apiBare, ['rev-parse', 'HEAD']).stdout === rc.body.commit.hash, 'G6. 无 workspace 提交后同样自动 push 到临时 bare remote');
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
    await expect400('H21. 删除通用内置 key（开始游戏）→ 400', function (pl) {
      const i = pl.localization.entries.findIndex(function (e) { return e.key === '开始游戏'; });
      pl.localization.entries.splice(i, 1);
    }, '内置通用词条不可删除');
    await expect400('H22. 删除被表引用的绑定 key（不再受内置保护）→ 400 未绑定本地化词条', function (pl) {
      const i = pl.localization.entries.findIndex(function (e) { return e.key === pl.catalog.items[2].nameKey; });
      pl.localization.entries.splice(i, 1);
    }, '未绑定本地化词条');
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
    check(Object.keys(cfgDisk).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && cfgDisk.expectedAmount === 1 && cfgDisk.rarities.length === 4 && cfgDisk.categories.length === 50, 'R. game-config 落盘顶层顺序 expectedAmount,categories,rarities,upgrades,consumables（1 亿 / 50 类别）');
    check(cfgDisk.rarities[0].accent === '#AA11BB' && cfgDisk.rarities[0].sub === '#3F6F68' && cfgDisk.rarities[0].baseWeight === 80 && cfgDisk.rarities[0].priceWeightExponent === 0.7, 'R. game-config.rarities[0] 落盘：accent 大写 #AA11BB / sub 不变 / baseWeight 80 / 指数 0.7', JSON.stringify(cfgDisk.rarities[0]));
    check(catDisk.items.filter(function (it) { return it.rarity === 3; }).length === 12 && catDisk.items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#AA11BB' && it.sub === '#3F6F68'; }), 'R. catalog.json：全部 12 件 3★ accent=#AA11BB / sub=#3F6F68（随星级表同步）');
    check(catDisk.items.filter(function (it) { return it.rarity !== 3; }).every(function (it) { var e = EXPECTED_RARITIES[it.rarity - 3]; return it.accent === e.accent && it.sub === e.sub; }), 'R. catalog.json：4★/5★/6★ accent/sub 不变');
    check(after.localization === before.localization && after.config !== before.config && after.catalog !== before.catalog, 'R. 改星级表只写 config + catalog，localization 字节不变');
    check(Object.keys(catDisk.items[0]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub', 'R. 派生 accent/sub 写回后 catalog 仍 10 字段');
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

    // ============ I. 物品新增 / 保存 / 重载 / 删除 / icon 落盘 / 任意物品可删 ============
    st = await freshState();
    check(Core.canDeleteItem(st, 0) === true && Core.canDeleteItem(st, 47) === true, 'I. HTTP 状态中任意物品都可删（含原 48 件）');
    const addIdx = Core.addItem(st);
    check(addIdx === 48 && st.items[48].id === 'i313' && st.items[48].basePrice === 10205, 'I. 新增物品：第 49 行 i313 / 3★ / basePrice 10205');
    check(st.loc.length === N + 2 && Core.locStats(st).total === 272 && Core.locStats(st).bound === 114 && Core.locStats(st).generic === 158, 'I. 新增后 localization 272 / 表内绑定 114 / 通用 158');
    check(Core.validateWorkspace(st).ok, 'I. 新增物品后 validateWorkspace 通过（1–200 条）');
    before = projectHashes(repo);
    r = await postPayload(server.url, Core.buildPayload(st));
    after = projectHashes(repo);
    check(r.status === 200 && r.body.ok === true && r.body.summary.items === 49 && r.body.summary.localizationEntries === 272 && r.body.summary.rarities === 4 && r.body.summary.categories === 50, 'I. 新增物品 POST 保存成功：摘要 物品 49 / 本地化 272 / 星级 4 / 类别 50', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(after.config === before.config && after.catalog !== before.catalog && after.localization !== before.localization, 'I. 新增物品只写 catalog + localization，game-config 字节不变');
    catDisk = readJson(p.catalog); locDisk = readJson(p.localization);
    const newDisk = catDisk.items[48] || {};
    check(catDisk.items.length === 49 && newDisk.id === 'i313' && newDisk.rarity === 3 && newDisk.basePrice === 10205 && newDisk.glyph === 'custom_icon_1', 'I. catalog.json 落盘 49 条：新增项 i313 / 3★ / basePrice 10205 / glyph=custom_icon_1（唯一占位名）');
    check(newDisk.name === '新物品 1' && newDisk.category === '怀旧潮玩' && newDisk.desc === '新物品 1 的占位描述。', 'I. catalog.json 新增项：名称/描述绑定默认值，category=所属类别表第一项 zh「怀旧潮玩」');
    check(newDisk.accent === '#6FA8A0' && newDisk.sub === '#3F6F68' && Object.keys(newDisk).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub', 'I. catalog.json 新增项 accent/sub 由星级表派生（大写）且仍为 10 字段', JSON.stringify(newDisk));
    check(locDisk.entries.length === 272 && locDisk.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '新物品 1' && e.en === 'New Item 1'; }) &&
      locDisk.entries.some(function (e) { return e.key === 'custom_2' && e.zh === '新物品 1 的占位描述。' && e.en === 'Placeholder description for New Item 1.'; }) && !locDisk.entries.some(function (e) { return e.key === 'custom_3' || e.zh === '新类别 1'; }), 'I. localization.json 落盘 272 条：仅新增 custom_1 名称 / custom_2 描述（无类别词条）');
    check(new Set(locDisk.entries.map(function (e) { return e.zh; })).size === 272 && new Set(locDisk.entries.map(function (e) { return e.key; })).size === 272, 'I. 落盘 localization 272 条 key / zh 均唯一');
    shot = await getData(server.url);
    let stNew = Core.hydrateWorkspace(shot.body);
    check(shot.body.catalog.items.length === 49 && shot.body.localization.entries.length === 272 && Core.validateWorkspace(stNew).ok, 'I. 重新 GET：49 件 / 272 词条 / 校验通过');
    check(Core.canDeleteItem(stNew, 48) === true && Core.canDeleteItem(stNew, 0) === true && Core.locStats(stNew).bound === 114 && Core.locStats(stNew).generic === 158, 'I. 重新 GET 后新增物可删、原 48 件同样可删；绑定 114 / 通用 158');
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
    // 可选 icon：非法 dataUrl → 400 不写盘；合法 PNG dataUrl → 保存为第 10 字段并回读；清空 → 省略 icon 回 9 字段
    before = projectHashes(repo);
    let plBadIcon = Core.buildPayload(stNew);
    plBadIcon.catalog.items[48].icon = 'data:image/png;base64,AAAA';
    r = await postPayload(server.url, plBadIcon);
    check(r.status === 400 && Array.isArray(r.body.errors) && r.body.errors.some(function (e) { return e.field === 'icon'; }) && sameHashes(before, projectHashes(repo)), 'I. 非法 icon（非 PNG 签名）→ 400 错误 field=icon，不写盘', r.status + ' ' + JSON.stringify(r.body && r.body.errors && r.body.errors.slice(0, 2)));
    const pngBytes = fs.readFileSync(path.join(HERE, 'evidence', 'fixtures', 'ds-icon-sample.png'));
    const pngDataUrl = 'data:image/png;base64,' + pngBytes.toString('base64');
    let plGoodIcon = Core.buildPayload(stNew);
    plGoodIcon.catalog.items[48].icon = pngDataUrl;
    r = await postPayload(server.url, plGoodIcon);
    catDisk = readJson(p.catalog);
    check(r.status === 200 && r.body.ok === true && catDisk.items[48].icon === pngDataUrl && Object.keys(catDisk.items[48]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub,icon',
      'I. 合法 icon 保存成功：catalog 写入 icon（第 11 字段，data:image/png;base64,...）', r.status + ' ' + JSON.stringify(r.body && r.body.error));
    shot = await getData(server.url);
    check(shot.body.catalog.items[48].icon === pngDataUrl && shot.body.catalog.items[0].icon === '', 'I. GET /api/data 返回 items[].icon（带 icon 行返回 dataUrl，无 icon 行返回空串）');
    let stIconLoaded = Core.hydrateWorkspace(shot.body);
    check(stIconLoaded.items[48].icon === pngDataUrl && Core.validateWorkspace(stIconLoaded).ok, 'I. 重新载入后 icon 保留且校验通过');
    stIconLoaded.items[48].icon = '';
    r = await postPayload(server.url, Core.buildPayload(stIconLoaded));
    catDisk = readJson(p.catalog);
    check(r.status === 200 && catDisk.items[48].icon === undefined && Object.keys(catDisk.items[48]).length === 10, 'I. 清除 icon 保存 → catalog 新增项回到 10 字段（icon 省略）；恢复图集等价操作');
    // 重载 → 删除自定义 → 回 48 / 304
    shot = await getData(server.url);
    stNew = Core.hydrateWorkspace(shot.body);
    check(stNew.items.length === 49 && Core.canDeleteItem(stNew, 48) === true && Core.deleteItem(stNew, 48) === true, 'I. 重载后新增物仍可删除（deleteItem 成功）');
    check(stNew.items.length === 48 && stNew.loc.length === 270 && !stNew.loc.some(function (e) { return e.key === 'custom_1' || e.key === 'custom_2' || e.key === 'custom_3'; }), 'I. 删除自定义物品：物品 49→48，localization 272→270（清理独占 2 条名称/描述）');
    check(Core.validateWorkspace(stNew).ok && Core.locStats(stNew).bound === 112 && Core.locStats(stNew).generic === 158, 'I. 删除自定义物品后校验通过、绑定 112 / 通用 158');
    r = await postPayload(server.url, Core.buildPayload(stNew));
    shot = await getData(server.url);
    catDisk = readJson(p.catalog); locDisk = readJson(p.localization);
    check(r.status === 200 && r.body.ok === true && catDisk.items.length === 48 && locDisk.entries.length === 270 && shot.body.catalog.items.length === 48 && shot.body.localization.entries.length === 270, 'I. 删除后保存成功：catalog 回 48 条 / localization 回 270 条，GET 回读一致');
    check(!locDisk.entries.some(function (e) { return e.key === 'custom_1' || e.key === 'custom_2' || e.key === 'custom_3'; }), 'I. 删除自定义物品后其独占 2 条自定义本地化词条已从落盘 localization 清理');

    // ---- I2. 删除原 48 件之一（i301）→ 47 / 301，保存 / 重载通过 ----
    shot = await getData(server.url);
    stNew = Core.hydrateWorkspace(shot.body);
    check(Core.canDeleteItem(stNew, 0) && Core.deleteItem(stNew, 0) === true && stNew.items.length === 47 && stNew.loc.length === 268 &&
      stNew.items[0].id === 'i302' && !stNew.loc.some(function (e) { return e.key === '复古游戏卡带' || e.key === ctx.cat.items[0].desc; }) && stNew.categories.some(function (c) { return c.id === 'cat_001'; }),
      'I2. 删除原 48 件之一 i301：47 件 / localization 268 条（清理独占名称/描述 2 条绑定词），下一行 i302 顺延为 index 0');
    check(Core.validateWorkspace(stNew).ok, 'I2. 删除 i301 后校验通过');
    r = await postPayload(server.url, Core.buildPayload(stNew));
    shot = await getData(server.url);
    check(r.status === 200 && r.body.ok === true && r.body.summary.items === 47 && r.body.summary.localizationEntries === 268 &&
      shot.body.catalog.items.length === 47 && shot.body.localization.entries.length === 268 && !shot.body.localization.entries.some(function (e) { return e.key === '复古游戏卡带'; }),
      'I2. 删除 i301 后 POST 保存成功 → GET 回读 47 件 / 268 条，绑定词 复古游戏卡带 不再在 localization');
    // ---- I3. 删除共享类别行 i303（现 index 1）→ 类别表 cat_003 潮流手办 保留 ----
    const stSharedHttp = Core.hydrateWorkspace(shot.body);
    const row303 = stSharedHttp.items.findIndex(function (it) { return it.id === 'i303'; });
    check(row303 === 1 && Core.deleteItem(stSharedHttp, row303) === true && stSharedHttp.items.length === 46 && stSharedHttp.loc.length === 266 &&
      stSharedHttp.categories.some(function (c) { return c.id === 'cat_003' && c.zh === '潮流手办'; }) && Core.categoryUsageCount(stSharedHttp, 'cat_003') === 1 &&
      !stSharedHttp.loc.some(function (e) { return e.key === '海盐汽水盲盒' || e.key === ctx.cat.items[2].desc; }),
      'I3. 删除共享类别行 i303：只删独占名称/描述（268→266）；类别表 cat_003 潮流手办 保留且仍被 i402 引用（usage=1）');
    check(Core.validateWorkspace(stSharedHttp).ok, 'I3. 删除共享类别行后校验通过');
    r = await postPayload(server.url, Core.buildPayload(stSharedHttp));
    shot = await getData(server.url);
    const row402 = shot.body.catalog.items.filter(function (it) { return it.id === 'i402'; })[0] || {};
    check(r.status === 200 && shot.body.catalog.items.length === 46 && row402.category === '潮流手办' && row402.categoryId === 'cat_003' &&
      shot.body.config.categories.some(function (c) { return c.id === 'cat_003' && c.zh === '潮流手办'; }) && !shot.body.localization.entries.some(function (e) { return e.key === '潮流手办'; }),
      'I3. 保存后 GET：46 件，i402 categoryId=cat_003 / category=潮流手办；类别仍在 config，loc 无类别词条');
  } finally {
    await stopServer(server);
  }

  // ---- 无 Git 降级（非仓库临时目录） ----
  const plain = makeTempProject(tmpBase, 'no-git-project');
  let s2 = null;
  try {
    s2 = await startServer(plain);
    const g1 = await getData(s2.url);
    check(g1.status === 200 && g1.body.ok === true && g1.body.catalog.items.length === 48 && g1.body.config.rarities.length === 4 && g1.body.meta.builtinKeys.length === 158 && !('builtinItemIds' in g1.body.meta), '无 Git 目录：GET /api/data 仍正常（48 件 / rarities 4 / 通用内置 key 158）');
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

// ======================= 4b. deepseek-flash AI 接口（全程 mock） =======================

async function aiHttpTests(tmpBase, ctx) {
  section('4b. AI 接口（CONFIG_EDITOR_AI_MOCK=1，不触真实网关、不调用其它模型）：翻译 / 图标 / 失败路径 / SVG 安全与本地渲染');
  const repo = makeTempProject(tmpBase, 'ai-mock-repo');
  let server = null;
  const memHash = hashFile(path.join(HERE, 'translation-memory.json'));
  const fixture = fs.readFileSync(path.join(HERE, 'evidence', 'fixtures', 'ds-icon-sample.png'));
  const post = function (pathName, body) {
    return httpJson(server.url + pathName, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  };
  try {
    server = await startServer(repo);
    let r = await post('api/ai/translate', { text: '新物品 1' });
    check(r.status === 200 && r.body.ok === true && r.body.en === 'New Item 1' && r.body.model === 'deepseek-flash' && r.body.mock === true,
      'AI mock：/api/ai/translate「新物品 1」→ New Item 1（deepseek-flash 名义、确定性、mock 标记）', JSON.stringify(r.body));
    r = await post('api/ai/translate', { text: '新物品 12 的占位描述。' });
    check(r.status === 200 && r.body.en === 'Placeholder description for New Item 12.', 'AI mock：占位描述确定性翻译（新物品 12 的占位描述。 → Placeholder description for New Item 12.）');
    r = await post('api/ai/translate', { text: '没有记忆的中文' });
    check(r.status === 200 && r.body.en === '[EN] 没有记忆的中文', 'AI mock：未在占位映射中的中文 → 确定性 [EN] 前缀');
    r = await post('api/ai/translate', { text: '   ' });
    check(r.status === 400 && r.body.ok === false && /中文不能为空/.test(r.body.error || ''), 'AI：空中文 translate → 400（前端会先提示先填中文）');
    r = await post('api/ai/translate', { text: '__AI_FAIL__ 测试失败' });
    check(r.status === 502 && r.body.ok === false && !!r.body.error && r.body.en === undefined, 'AI mock：失败标记 __AI_FAIL__ → 502 明确错误且不返回译文');
    check(hashFile(path.join(HERE, 'translation-memory.json')) === memHash, 'AI：/api/ai/translate 不写 translation-memory.json（哈希不变）');

    const iconReq = { name: '草莓星云水晶球', category: '梦幻摆件', desc: '一颗盛着草莓星云的玻璃水晶球，轻轻摇晃会落下粉色星屑。', rarity: 6, glyph: 'orb', accent: '#C24C58', sub: '#7E2A34' };
    r = await post('api/ai/icon', iconReq);
    const iconBody = r.body || {};
    const b64 = typeof iconBody.dataUrl === 'string' ? iconBody.dataUrl.slice('data:image/png;base64,'.length) : '';
    let iconBuf = null;
    try { iconBuf = Buffer.from(b64, 'base64'); } catch (e) { /* ignore */ }
    check(r.status === 200 && iconBody.ok === true && iconBody.model === 'deepseek-flash' && iconBody.kind === 'svg' && iconBody.width === 384 && iconBody.height === 384 && iconBody.mock === true,
      'AI mock：/api/ai/icon 返回 {ok, model: deepseek-flash, kind: svg, width/height 384, bytes}', JSON.stringify(Object.assign({}, iconBody, { dataUrl: iconBody.dataUrl ? iconBody.dataUrl.slice(0, 30) : '' })));
    check(typeof iconBody.dataUrl === 'string' && iconBody.dataUrl.indexOf('data:image/png;base64,') === 0 && iconBuf && iconBuf.equals(fixture) && iconBuf.slice(0, 8).toString('hex') === '89504e470d0a1a0a' &&
      iconBuf.readUInt32BE(16) === 384 && iconBuf.readUInt32BE(20) === 384 && iconBody.bytes === fixture.length,
      'AI mock：icon dataUrl 为确定性 fixture → 合法 384×384 PNG（PNG 签名 / IHDR 宽高 / bytes=' + fixture.length + '）');
    r = await post('api/ai/icon', Object.assign({}, iconReq, { name: '__AI_FAIL__ 测试失败' }));
    check(r.status === 502 && r.body.ok === false && /deepseek-flash/.test(r.body.error || '') && r.body.dataUrl === undefined, 'AI mock：图标失败标记 → 502 明确错误（deepseek-flash 图标生成失败）且无 dataUrl');
    r = await post('api/ai/icon', { name: '缺字段' });
    check(r.status === 400 && r.body.ok === false && /缺少必要字段/.test(r.body.error || ''), 'AI：/api/ai/icon 缺字段 → 400');
    r = await post('api/ai/icon', { name: '缺字段', category: '类别', desc: '描述', rarity: 3, glyph: 'cat', accent: '#6FA8A0', sub: '#3F6F68', mockFail: true });
    check(r.status === 200 && r.body.ok === true, 'AI mock：未知额外字段被忽略（仍成功）');
    check(hashFile(path.join(HERE, 'translation-memory.json')) === memHash, 'AI：/api/ai/icon 不写 translation-memory.json（哈希不变）');
    const all = JSON.stringify(server.getOut()) + JSON.stringify(server.getErr());
    check(all.indexOf('sk-') < 0, 'AI：服务端 stdout/stderr 未打印 API key 片段（mock 无 key 读取）');
  } finally {
    await stopServer(server);
  }

  // 关闭 mock + 指向坏地址：验证翻译/图标都能给出明确失败（不触真实网关：dummy key + 127.0.0.1 未监听端口）
  const dead = await new Promise(function (resolve) {
    const net = require('net');
    const s = net.createServer();
    s.listen(0, '127.0.0.1', function () { const port = s.address().port; s.close(function () { resolve(port); }); });
  });
  let badServer = null;
  try {
    badServer = await startServer(repo, { CONFIG_EDITOR_AI_MOCK: '', DEEPSEEK_API_KEY: 'dummy-not-a-real-key', DS_GATEWAY_URL: 'http://127.0.0.1:' + dead });
    const tr = await httpJson(badServer.url + 'api/ai/translate', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ text: '坏地址翻译测试' }) });
    check(tr.status >= 500 && tr.body && tr.body.ok === false && /翻译|网关|超时|连接/.test(tr.body.error || '') && tr.body.en === undefined,
      'AI 失败路径：关闭 mock + DS_GATEWAY_URL 指向坏地址 → translate 返回 5xx 明确错误，不返回译文', 'status=' + tr.status + ' ' + JSON.stringify(tr.body));
    const ic = await httpJson(badServer.url + 'api/ai/icon', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ name: '坏地址图标测试', category: '测试', desc: '测试', rarity: 3, glyph: 'cat', accent: '#6FA8A0', sub: '#3F6F68' }) });
    check(ic.status >= 500 && ic.body && ic.body.ok === false && /deepseek-flash|网关|连接|超时/.test(ic.body.error || '') && ic.body.dataUrl === undefined,
      'AI 失败路径：关闭 mock + 坏地址 → icon 返回 5xx 明确错误，无 dataUrl', 'status=' + ic.status + ' ' + JSON.stringify(ic.body));
  } finally {
    await stopServer(badServer);
  }

  // SVG 安全清理 / viewBox 归一 / 本地 Chrome 透明渲染（v0.2.14 起必须保留 alpha；直接 import serve.py 纯函数，不调用模型）
  const pyCode = [
    'import importlib.util, io',
    'spec = importlib.util.spec_from_file_location("config_editor_serve", r"' + path.join(HERE, 'serve.py') + '")',
    'm = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)',
    // 透明底主体 SVG：只用 circle 作主体（渐变只填主体内部），不铺全幅背景 rect。
    'good = \'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"><defs><linearGradient id="g"><stop stop-color="#ffd9e2"/><stop offset="1" stop-color="#fff3b0"/></linearGradient></defs><circle cx="256" cy="256" r="140" fill="url(#g)" stroke="#7a5140" stroke-width="8"/></svg>\'',
    'out = m.extract_svg("说明文字 ```svg\\n" + good + "\\n``` 后记")',
    'assert out.startswith("<svg") and \'viewBox="0 0 512 512"\' in out',
    'out2 = m.extract_svg(good.replace("0 0 512 512", "0 0 256 256"))',
    'assert \'viewBox="0 0 512 512"\' in out2',
    'bad_list = [good.replace("</svg>", "<script>alert(1)</script></svg>"), good.replace("</svg>", "<foreignObject></foreignObject></svg>"), good.replace("</svg>", "<image href=\\"https://x\\"/></svg>"), good.replace("</svg>", "<g onload=\\"x()\\"></g></svg>"), good.replace("</svg>", "<a href=\\"javascript:x\\">x</a></svg>"), good.replace("</svg>", "<a href=\\"https://x\\">x</a></svg>"), good.replace("url(#g)", "url(http://x)")]',
    'for bad in bad_list:',
    '    try:',
    '        m.extract_svg(bad); raise AssertionError("security check missed: " + bad[:80])',
    '    except m.AiError: pass',
    'try:',
    '    m.extract_svg("no svg here"); raise AssertionError("missing svg accepted")',
    'except m.AiError: pass',
    // v0.2.14 提示词：透明底硬性要求；不再要求旧奶油/粉彩全幅背景。
    'sys = m.AI_ICON_SYSTEM',
    'assert "透明背景是硬性要求" in sys and "只画物品主体" in sys and "禁止铺任何整幅背景色" in sys',
    'assert "背景必须用奶油" not in sys and "粉彩渐变" not in sys and "背景必须用奶油/粉彩渐变" not in sys',
    'print("AI_ICON_PROMPT_OK")',
    // 透明底主体 → RGBA PNG，四角 alpha=0，透明/不透明面积显著。
    'png = m.render_svg_to_png(out)',
    'assert png[:8] == b"\\x89PNG\\r\\n\\x1a\\n"',
    'assert int.from_bytes(png[16:20], "big") == 384 and int.from_bytes(png[20:24], "big") == 384',
    'from PIL import Image',
    'im = Image.open(io.BytesIO(png))',
    'assert im.size == (384, 384) and im.mode == "RGBA", (im.size, im.mode)',
    'alpha = im.getchannel("A")',
    'w, h = im.size',
    'corners = [alpha.getpixel((0, 0)), alpha.getpixel((w - 1, 0)), alpha.getpixel((0, h - 1)), alpha.getpixel((w - 1, h - 1))]',
    'hist = alpha.histogram()',
    'clear = sum(hist[:16]) / float(w * h)',
    'opaque = sum(hist[240:]) / float(w * h)',
    'extrema = alpha.getextrema()',
    'assert corners == [0, 0, 0, 0], corners',
    'assert extrema[0] == 0 and extrema[1] >= 240, extrema',
    'assert clear >= 0.30 and 0.05 <= opaque <= 0.80, (clear, opaque)',
    'assert len(png) <= m.MAX_ICON_BYTES, len(png)',
    'print("AI_SVG_ALPHA", im.mode, im.size[0], im.size[1], len(png), round(clear, 4), round(opaque, 4), extrema, corners)',
    // 不透明全幅背景：必须被透明校验拒绝（AiError 含透明/背景），不能静默量化成 RGB。
    'opaque_svg = \'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"><rect width="512" height="512" fill="#fff3b0"/><circle cx="256" cy="256" r="140" fill="#f7a8b8"/></svg>\'',
    'try:',
    '    m.render_svg_to_png(opaque_svg); raise AssertionError("opaque full-background SVG was accepted")',
    'except m.AiError as e:',
    '    msg = str(e)',
    '    assert ("透明" in msg or "背景" in msg), msg',
    '    print("AI_SVG_BG_REJECT", msg)',
    // 全透明 → AiError（不是有效图标）。
    'blank_svg = \'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"></svg>\'',
    'try:',
    '    m.render_svg_to_png(blank_svg); raise AssertionError("fully transparent SVG was accepted")',
    'except m.AiError as e:',
    '    assert "透明" in str(e), str(e)',
    '    print("AI_SVG_BLANK_REJECT", str(e))',
    'print("AI_SVG_OK", len(png), len(out))',
  ].join('\n');
  const svgPy = await runPython(['-X', 'utf8', '-c', pyCode], { cwd: HERE });
  check(svgPy.code === 0 && svgPy.stdout.includes('AI_SVG_OK'), 'SVG：extract_svg 解析 ```svg 包裹 / 0 0 512 512 或可归一；script / foreignObject / image / on* / javascript: / 外链 href / url(http 均拒绝；无 svg 报错',
    (svgPy.stdout + svgPy.stderr).slice(-900));
  check(svgPy.code === 0 && svgPy.stdout.includes('AI_ICON_PROMPT_OK'), 'AI_ICON_SYSTEM：透明背景是硬性要求 / 只画物品主体 / 禁止铺整幅背景；不再含旧「背景必须用奶油/粉彩渐变」要求', (svgPy.stdout + svgPy.stderr).slice(-500));
  check(svgPy.code === 0 && /AI_SVG_OK \d+ \d+/.test(svgPy.stdout) && /AI_SVG_ALPHA RGBA 384 384 \d+/.test(svgPy.stdout), 'SVG：render_svg_to_png（透明底主体，本地无头 Chrome/Edge）→ 384×384 RGBA PNG（非 PyMuPDF，不再 quantize RGB）', (svgPy.stdout + svgPy.stderr).slice(-400));
  check(svgPy.code === 0 && svgPy.stdout.includes('AI_SVG_BG_REJECT'), 'SVG：不透明全幅背景（rect 盖满画布）→ render_svg_to_png 抛 AiError（含「透明」/「背景」），拒绝不透明图标请重试', (svgPy.stdout + svgPy.stderr).slice(-600));
  check(svgPy.code === 0 && svgPy.stdout.includes('AI_SVG_BLANK_REJECT'), 'SVG：全透明空白 → render_svg_to_png 抛 AiError（含「透明」）拒绝无效图标', (svgPy.stdout + svgPy.stderr).slice(-400));
}

// ======================= 4c. 按逻辑表部分提交 =======================

function makeCurrentSchemaGitRepo(parentDir, name, noRemote) {
  const repo = path.join(parentDir, name);
  fs.mkdirSync(repo, { recursive: true });
  const keys = ['catalog', 'config', 'localization'];
  for (let i = 0; i < DATA_RELS.length; i++) {
    const dst = path.join(repo, DATA_RELS[i]);
    fs.mkdirSync(path.dirname(dst), { recursive: true });
    fs.copyFileSync(REAL[keys[i]], dst);
  }
  fs.writeFileSync(path.join(repo, 'notes.txt'), 'baseline notes\n', 'utf8');
  runGitText(repo, ['init', '-q']);
  runGitText(repo, ['config', 'user.name', 'Config Editor Verify']);
  runGitText(repo, ['config', 'user.email', 'verify@example.invalid']);
  runGitText(repo, ['config', 'core.autocrlf', 'false']);
  runGitText(repo, ['add', '-A']);
  const c = runGitText(repo, ['commit', '-qm', 'baseline']);
  if (c.code !== 0) throw new Error('新 schema 临时仓库初始提交失败：' + c.stderr);
  fs.writeFileSync(path.join(repo, 'unrelated-staged.txt'), 'should stay staged and never be committed\n', 'utf8');
  runGitText(repo, ['add', 'unrelated-staged.txt']);
  fs.writeFileSync(path.join(repo, 'untracked.txt'), 'untracked file, leave me alone\n', 'utf8');
  if (!noRemote) attachBareRemote(repo, name + '-bare');
  return repo;
}
function gitShowJson(repo, rel) { return JSON.parse(runGitText(repo, ['show', 'HEAD:' + rel]).stdout); }
function locEntryOf(loc, key) { return loc.entries.filter(function (e) { return e.key === key; })[0] || null; }

async function partialCommitTests(tmpBase, ctx) {
  section('4c. 按逻辑表部分提交（HEAD=fixture 新 schema 数据，临时 bare remote）：只提交所选表 / 其余保留 / 不经 git add / 失败恢复 / 自动 push');
  const iconDataUrl = 'data:image/png;base64,' + fs.readFileSync(path.join(HERE, 'evidence', 'fixtures', 'ds-icon-sample.png')).toString('base64');
  const baseCat = readJson(REAL.catalog), baseCfg = readJson(REAL.config), baseLoc = readJson(REAL.localization);

  // ---------- A. 只选 items + rarities → upgrades / 通用 loc 保留为未提交，再提交剩余 ----------
  let repoA = makeCurrentSchemaGitRepo(tmpBase, 'partial-a');
  let srv = null;
  try {
    srv = await startServer(repoA);
    const headA0 = runGitText(repoA, ['rev-parse', 'HEAD']).stdout;
    let g = await getData(srv.url);
    let st = Core.hydrateWorkspace(g.body);
    check(g.body.git.available === true && g.body.git.head.hash === headA0 && g.body.git.hasUpstream === true && g.body.git.ahead === 0, 'P-A0. 新 schema 临时仓库 HEAD 可用（稳定 fixture 48/304 数据）+ 临时 bare remote upstream / ahead=0');
    Core.setTableZh(st, 'items', 0, 'name', '复古游戏卡带·部分提交');
    Core.setTableEn(st, 'items', 0, 'nameEn', 'Retro Partial');
    st.items[0].icon = iconDataUrl;
    Core.setTableZh(st, 'upgrades', 0, 'name', '巨型钛金爪·未选');
    Core.setTableEn(st, 'upgrades', 0, 'nameEn', 'Giant Claw Unselected');
    st.rarities[0].accent = '#112233';
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Start Game Unsubmitted');
    check(Core.validateWorkspace(st).ok, 'P-A1. 同时改 物品表 / 强化表 / 星级表 / 本地化通用词条 后完整工作区校验通过');
    let rc = await postCommit(srv.url, { message: '配表更新 · 部分提交 A（物品+星级）', tables: ['items', 'rarities'], workspace: Core.buildPayload(st) });
    const cA = (rc.body && rc.body.commit) || {};
    const headA1 = runGitText(repoA, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && cA.hash === headA1 && cA.hash !== headA0 && cA.short === headA1.slice(0, 7) && cA.message === '配表更新 · 部分提交 A（物品+星级）' && cA.pushed === true,
      'P-A2. 只选 items+rarities 部分提交成功：HEAD 前进、commit.hash/short/message 正确、pushed=true（自动推送）', rc.status + ' ' + JSON.stringify(rc.body && (rc.body.error || rc.body.errors || '')).slice(0, 400));
    check(JSON.stringify(cA.tables) === JSON.stringify(['items', 'rarities']) && JSON.stringify(cA.files.slice().sort()) === JSON.stringify(DATA_RELS.slice().sort()),
      'P-A3. commit.tables = [items, rarities]；本次实际变化三文件（catalog/config/localization）都在 commit.files', JSON.stringify({ tables: cA.tables, files: cA.files }));
    check(runGitText(bareOf(repoA), ['rev-parse', 'HEAD']).stdout === headA1 &&
      runGitText(bareOf(repoA), ['show', '--name-only', '--format=', 'HEAD']).stdout.split(/\r?\n/).filter(Boolean).sort().join(',') === DATA_RELS.slice().sort().join(','),
      'P-A3b. 自动 push 成功：临时 bare remote HEAD = 新 HEAD（提交只含三数据文件，内容与局部 commit 一致）');
    const hCatA = gitShowJson(repoA, DATA_RELS[0]), hCfgA = gitShowJson(repoA, DATA_RELS[1]), hLocA = gitShowJson(repoA, DATA_RELS[2]);
    check(hCatA.items.length === 48 && hCatA.items[0].name === '复古游戏卡带·部分提交' && hCatA.items[0].icon === iconDataUrl &&
      hCatA.items.filter(function (it) { return it.rarity === 3; }).every(function (it) { return it.accent === '#112233'; }) &&
      hCatA.items.filter(function (it) { return it.rarity !== 3; })[0].accent === '#9A82B8',
      'P-A4. git show HEAD catalog：选中物品的新 name / icon 已提交；全部 3★ accent 随星级变 #112233，异星不变');
    check(hCfgA.rarities[0].accent === '#112233' && hCfgA.upgrades[0].name === baseCfg.upgrades[0].name && hCfgA.upgrades[0].step === baseCfg.upgrades[0].step &&
      JSON.stringify(hCfgA.consumables) === JSON.stringify(baseCfg.consumables),
      'P-A5. git show HEAD config：rarities 新 accent 已提交；未选强化表（巨型钛金爪·未选）与道具表保持基线', JSON.stringify(hCfgA.upgrades[0]));
    check(hLocA.entries.length === 270 && locEntryOf(hLocA, '复古游戏卡带').zh === '复古游戏卡带·部分提交' && locEntryOf(hLocA, '复古游戏卡带').en === 'Retro Partial' &&
      locEntryOf(hLocA, '巨型钛金爪').zh === baseLoc.entries.filter(function (e) { return e.key === '巨型钛金爪'; })[0].zh &&
      locEntryOf(hLocA, '巨型钛金爪').en === 'Giant Titanium Claw' && locEntryOf(hLocA, '开始游戏').en === 'Start Game',
      'P-A6. git show HEAD localization：items 独占绑定词随 items 提交新 zh/en；未选强化绑定词与通用词条保持基线');
    const statusAfterA = runGitText(repoA, ['status', '--porcelain']).stdout.split(/\r?\n/).filter(Boolean);
    check(statusAfterA.some(function (l) { return l.trim() === 'M ' + DATA_RELS[1]; }) && statusAfterA.some(function (l) { return l.trim() === 'M ' + DATA_RELS[2]; }) &&
      !statusAfterA.some(function (l) { return l.indexOf('catalog.json') >= 0; }),
      'P-A7. 提交后 git status：只余未选表涉及的 game-config.json / localization.json 未提交修改；catalog.json 干净', JSON.stringify(statusAfterA));
    check(statusAfterA.indexOf('A  unrelated-staged.txt') >= 0 && statusAfterA.indexOf('?? untracked.txt') >= 0 &&
      runGitText(repoA, ['diff', '--cached', '--name-only']).stdout === 'unrelated-staged.txt' &&
      runGitText(repoA, ['cat-file', '-e', 'HEAD:unrelated-staged.txt']).code !== 0,
      'P-A8. 无关 staged / untracked 文件保持原样且未进入提交（未使用 git add 把未选内容入库）');
    const diskA = { catalog: readJson(projectPaths(repoA).catalog), config: readJson(projectPaths(repoA).config), localization: readJson(projectPaths(repoA).localization) };
    check(diskA.config.upgrades[0].name === '巨型钛金爪·未选' && locEntryOf(diskA.localization, '巨型钛金爪').en === 'Giant Claw Unselected' &&
      locEntryOf(diskA.localization, '开始游戏').en === 'Start Game Unsubmitted' && diskA.catalog.items[0].name === '复古游戏卡带·部分提交' && diskA.catalog.items[0].icon === iconDataUrl,
      'P-A9. 提交后磁盘恢复为完整的当前工作区（选中的物品新值 + 未选的强化 / 通用 loc 修改都还在，不丢用户编辑）');
    let g2 = await getData(srv.url);
    let st2 = Core.hydrateWorkspace(g2.body);
    let d2 = Core.computeDiff(st2, g2.body.git);
    let gr2 = Core.groupDiff(st2, g2.body.git, d2);
    const cnt2 = {}; gr2.groups.forEach(function (x) { cnt2[x.id] = x.count; });
    check(d2.count === 5 && cnt2.upgrades === 4 && cnt2.localization === 1 && cnt2.items === 0 && cnt2.rarities === 0 && cnt2.consumables === 0,
      'P-A10. /api/data 的 diff 基于新 HEAD：只剩未选表（强化表 4 格 + 本地化文本通用 1 格 = 5），选中表 diff 归零', JSON.stringify(cnt2));
    const payloadRemain = Core.buildPayload(st2);
    rc = await postCommit(srv.url, { message: '配表更新 · 提交剩余强化与通用词条', tables: ['upgrades', 'localization'], workspace: payloadRemain });
    const cA2 = (rc.body && rc.body.commit) || {};
    check(rc.status === 200 && rc.body.ok === true && cA2.pushed === true && cA2.hash !== headA1 && JSON.stringify(cA2.tables) === JSON.stringify(['upgrades', 'localization']) &&
      JSON.stringify(cA2.files) === JSON.stringify([DATA_RELS[1], DATA_RELS[2]]),
      'P-A11. 再提交剩余 upgrades + localization 成功：只含 config / localization 两文件（catalog 与新 HEAD 一致不再带上）', JSON.stringify(cA2.files));
    const hCatA2 = gitShowJson(repoA, DATA_RELS[0]), hCfgA2 = gitShowJson(repoA, DATA_RELS[1]), hLocA2 = gitShowJson(repoA, DATA_RELS[2]);
    check(hCfgA2.upgrades[0].name === '巨型钛金爪·未选' && hLocA2.entries.some(function (e) { return e.key === '巨型钛金爪' && e.en === 'Giant Claw Unselected'; }) &&
      locEntryOf(hLocA2, '开始游戏').en === 'Start Game Unsubmitted' && hCatA2.items[0].name === '复古游戏卡带·部分提交' && hCatA2.items[0].icon === iconDataUrl,
      'P-A12. 第二次提交后 HEAD：强化 / 通用词条 / 物品新值 / icon 全部落库，值一致');
    const g3 = await getData(srv.url); const st3 = Core.hydrateWorkspace(g3.body);
    check(Core.computeDiff(st3, g3.body.git).count === 0 && runGitText(repoA, ['status', '--porcelain']).stdout.split(/\r?\n/).filter(Boolean).filter(function (l) { return l.indexOf('unrelated-staged.txt') < 0 && l.indexOf('untracked.txt') < 0; }).length === 0 &&
      runGitText(bareOf(repoA), ['rev-parse', 'HEAD']).stdout === cA2.hash && g3.body.git.ahead === 0,
      'P-A13. 全部提交后：diff=0，配表工作区干净；无关 staged / untracked 仍保留');
  } finally { await stopServer(srv); }

  // ---------- B. 只选 rarities（不改 items）：catalog 仅 accent/sub 随星级变，不把 items 名字带进 commit ----------
  const repoB = makeCurrentSchemaGitRepo(tmpBase, 'partial-b');
  srv = null;
  try {
    srv = await startServer(repoB);
    let g = await getData(srv.url); let st = Core.hydrateWorkspace(g.body);
    st.rarities[0].accent = '#445566';
    Core.setTableZh(st, 'items', 0, 'name', '未选物品改名');
    st.items[0].basePrice = 4670;
    check(Core.validateWorkspace(st).ok, 'P-B1. 改星级 accent + 未选物品名称/价格 后校验通过');
    const rc = await postCommit(srv.url, { message: '配表更新 · 只提交星级表', tables: ['rarities'], workspace: Core.buildPayload(st) });
    const cB = (rc.body && rc.body.commit) || {};
    check(rc.status === 200 && rc.body.ok === true && cB.pushed === true && JSON.stringify(cB.tables) === JSON.stringify(['rarities']) &&
      JSON.stringify(cB.files.slice().sort()) === JSON.stringify([DATA_RELS[0], DATA_RELS[1]].sort()),
      'P-B2. 只选 rarities 提交成功：commit.files 仅 catalog + config（localization 与基线一致不带）', JSON.stringify(cB.files));
    check(runGitText(bareOf(repoB), ['rev-parse', 'HEAD']).stdout === cB.hash, 'P-B2b. 只选 rarities 的提交也已 push 到临时 bare remote（HEAD 前进到所选表提交）');
    const hCatB = gitShowJson(repoB, DATA_RELS[0]), hCfgB = gitShowJson(repoB, DATA_RELS[1]), hLocB = gitShowJson(repoB, DATA_RELS[2]);
    check(hCatB.items.length === 48 && hCatB.items[0].name === '复古游戏卡带' && hCatB.items[0].basePrice === 4660 && !('icon' in hCatB.items[0]),
      'P-B3. 未选 items：HEAD catalog 中物品名字 / 价格仍为基线（未把「未选物品改名」带进 commit）');
    let onlyColorDiff = true;
    hCatB.items.forEach(function (it, i) {
      Object.keys(baseCat.items[i]).forEach(function (k) {
        if (k === 'accent' || k === 'sub') return;
        if (it[k] !== baseCat.items[i][k]) onlyColorDiff = false;
      });
      if (it.rarity === 3) { if (it.accent !== '#445566' || it.sub !== baseCat.items[i].sub) onlyColorDiff = false; }
      else if (it.accent !== baseCat.items[i].accent || it.sub !== baseCat.items[i].sub) onlyColorDiff = false;
    });
    check(onlyColorDiff, 'P-B4. 未选 items 时 catalog 只有 3★ 物品 accent 随星级变 #445566，其余字段（名字/价格/glyph/desc）与基线和异星完全一致');
    check(hCfgB.rarities[0].accent === '#445566' && hCfgB.rarities[0].sub === baseCfg.rarities[0].sub && JSON.stringify(hCfgB.upgrades) === JSON.stringify(baseCfg.upgrades) &&
      JSON.stringify(hCfgB.consumables) === JSON.stringify(baseCfg.consumables), 'P-B5. HEAD config：rarities 新 accent 提交，其余星级字段 / 强化 / 道具同基线');
    check(JSON.stringify(hLocB) === JSON.stringify(baseLoc), 'P-B6. HEAD localization 与基线完全相同（未选 items 改名的绑定 loc / 未选通用词条不得进 commit）');
    const gB = await getData(srv.url); const stB = Core.hydrateWorkspace(gB.body); const dB = Core.computeDiff(stB, gB.body.git); const grB = Core.groupDiff(stB, gB.body.git, dB);
    const cntB = {}; grB.groups.forEach(function (x) { cntB[x.id] = x.count; });
    check(dB.count === 3 && cntB.items === 3 && cntB.rarities === 0 && cntB.localization === 0 && readJson(projectPaths(repoB).catalog).items[0].name === '未选物品改名',
      'P-B7. 提交后 /api/data：rarities 归零；未选 items 修改（name / basePrice / 绑定 loc.zh = 3 格）仍保留在本地', JSON.stringify(cntB));
  } finally { await stopServer(srv); }

  // ---------- C. 删除物品：独占 loc 随 items 删除，共享类别保留 ----------
  const repoC = makeCurrentSchemaGitRepo(tmpBase, 'partial-c');
  srv = null;
  try {
    srv = await startServer(repoC);
    let g = await getData(srv.url); let st = Core.hydrateWorkspace(g.body);
    check(Core.deleteItem(st, 0) === true && st.loc.length === 268, 'P-C1. 删除 i301（只清独占 2 条名称/描述绑定词；类别表不动）');
    const idx303 = st.items.findIndex(function (it) { return it.id === 'i303'; });
    check(idx303 === 1 && Core.deleteItem(st, idx303) === true && st.items.length === 46 && st.loc.length === 266,
      'P-C2. 再删除共享类别行 i303：46 件 / localization 266 条（只删独占 2 条；类别表 cat_003 潮流手办 保留）');
    check(Core.validateWorkspace(st).ok && st.categories.some(function (c) { return c.id === 'cat_003' && c.zh === '潮流手办'; }) && Core.categoryUsageCount(st, 'cat_003') === 1, 'P-C3. 删除后校验通过、categoryId cat_003 潮流手办 仍被 i402 引用（usage=1）');
    const rc = await postCommit(srv.url, { message: '配表更新 · 删除物品（含绑定 loc）', tables: ['items'], workspace: Core.buildPayload(st) });
    const cC = (rc.body && rc.body.commit) || {};
    check(rc.status === 200 && rc.body.ok === true && cC.pushed === true && JSON.stringify(cC.tables) === JSON.stringify(['items']) &&
      JSON.stringify(cC.files) === JSON.stringify([DATA_RELS[0], DATA_RELS[2]]),
      'P-C4. 选 items 删除提交成功：commit.files = catalog + localization（config 无变化）', JSON.stringify(cC.files));
    check(runGitText(bareOf(repoC), ['rev-parse', 'HEAD']).stdout === cC.hash, 'P-C4b. 删除提交已 push 到临时 bare remote');
    const hCatC = gitShowJson(repoC, DATA_RELS[0]), hLocC = gitShowJson(repoC, DATA_RELS[2]), hCfgC = gitShowJson(repoC, DATA_RELS[1]);
    check(hCatC.items.length === 46 && !hCatC.items.some(function (it) { return it.id === 'i301' || it.id === 'i303'; }) &&
      hCatC.items.filter(function (it) { return it.id === 'i402'; })[0].category === '潮流手办',
      'P-C5. HEAD catalog：46 件（i301/i303 已删），i402 的共享类别 潮流手办 保持不变');
    check(hLocC.entries.length === 266 && !hLocC.entries.some(function (e) { return e.key === '复古游戏卡带' || e.key === '海盐汽水盲盒' || e.key === baseCat.items[0].desc || e.key === baseCat.items[2].desc; }) && !hLocC.entries.some(function (e) { return e.key === '潮流手办' || e.zh === '潮流手办'; }),
      'P-C6. HEAD localization：独占绑定词（名称/描述）随行删除（270→266），类别 潮流手办 不在 loc（只在 config categories）');
    check(JSON.stringify(hCfgC) === JSON.stringify(baseCfg), 'P-C7. HEAD game-config 保持基线（只选 items，不夹带别的表；类别表 cat_003 原样保留）');
    const gC = await getData(srv.url); const stC = Core.hydrateWorkspace(gC.body);
    check(Core.computeDiff(stC, gC.body.git).count === 0 && Core.validateWorkspace(stC).ok && stC.categories.some(function (c) { return c.id === 'cat_003' && c.zh === '潮流手办'; }) && Core.categoryUsageCount(stC, 'cat_003') === 1,
      'P-C8. 提交后 /api/data：diff=0、校验通过、类别 cat_003 潮流手办 仍保留并被 i402 引用（重载一致）');
  } finally { await stopServer(srv); }

  // ---------- D. 错误输入：空选表 / 无实际差异 / 最终组合校验失败 / 空消息 / 校验失败 → 均不提交 ----------
  const repoD = makeCurrentSchemaGitRepo(tmpBase, 'partial-d');
  srv = null;
  try {
    srv = await startServer(repoD);
    const hD0 = runGitText(repoD, ['rev-parse', 'HEAD']).stdout;
    let g = await getData(srv.url); let st = Core.hydrateWorkspace(g.body);
    let before = projectHashes(repoD);
    let rc = await postCommit(srv.url, { message: '空选表', tables: [], workspace: Core.buildPayload(st) });
    check(rc.status === 400 && rc.body.ok === false && /至少选择一张/.test(rc.body.error || '') && sameHashes(before, projectHashes(repoD)) && runGitText(repoD, ['rev-parse', 'HEAD']).stdout === hD0,
      'P-D1. tables=[] 空选表 → 400「至少选择一张要提交的逻辑表」，不写盘不提交');
    rc = await postCommit(srv.url, { message: '未知表', tables: ['no_such_table'] });
    check(rc.status === 400 && /未知的逻辑表/.test(rc.body.error || '') && runGitText(repoD, ['rev-parse', 'HEAD']).stdout === hD0, 'P-D2. tables 含未知逻辑表 → 400，不提交');
    rc = await postCommit(srv.url, { message: '   ', tables: ['items'], workspace: Core.buildPayload(st) });
    check(rc.status === 400 && /提交说明不能为空/.test(rc.body.error || '') && sameHashes(before, projectHashes(repoD)) && runGitText(repoD, ['rev-parse', 'HEAD']).stdout === hD0,
      'P-D3. 空消息 + tables → 400，不写盘不提交');
    const stBad = Core.hydrateWorkspace(g.body); stBad.upgrades[0].step = 0;
    rc = await postCommit(srv.url, { message: '校验失败', tables: ['items'], workspace: Core.buildPayload(stBad) });
    check(rc.status === 400 && Array.isArray(rc.body.errors) && rc.body.errors.some(function (e) { return /step/.test(e.message); }) &&
      sameHashes(before, projectHashes(repoD)) && runGitText(repoD, ['rev-parse', 'HEAD']).stdout === hD0,
      'P-D4. workspace 校验失败（step=0）+ tables → 400 错误列表，不写盘不提交');
    // 无实际差异：只改通用 loc，却选 rarities（rarities 未改）
    st = Core.hydrateWorkspace(g.body);
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Only Unselected');
    rc = await postCommit(srv.url, { message: '所选表无变化', tables: ['rarities'], workspace: Core.buildPayload(st) });
    check(rc.status === 409 && rc.body.ok === false && /所选表没有实际可提交的变更/.test(rc.body.error || '') && runGitText(repoD, ['rev-parse', 'HEAD']).stdout === hD0,
      'P-D5. 所选 rarities 没有实际差异（仅未选通用词条有改动）→ 409 明确报错，HEAD 不变');
    const gD = await getData(srv.url);
    check(readJson(projectPaths(repoD).localization).entries.some(function (e) { return e.key === '开始游戏' && e.en === 'Only Unselected'; }) &&
      Core.hydrateWorkspace(gD.body).loc.some(function (e) { return e.key === '开始游戏' && e.en === 'Only Unselected'; }),
      'P-D6. 无实际差异报错时，完整工作区已按现有流程保存（未选修改保留为本地未提交，不丢）');
    // 最终组合校验失败：当前工作区合法，但 items-only 与基线通用词条组合后中文重复
    st = Core.hydrateWorkspace(gD.body);
    Core.setLocZh(st, Core.findLocIndexByKey(st, '开始游戏'), '新游戏词条别名');
    Core.setTableZh(st, 'items', 0, 'name', '开始游戏');
    check(Core.validateWorkspace(st).ok, 'P-D7. 组合前：当前完整工作区校验通过（开始游戏 通用词条改名 + 物品改名 开始游戏）');
    rc = await postCommit(srv.url, { message: '最终组合校验失败', tables: ['items'], workspace: Core.buildPayload(st) });
    check(rc.status === 400 && Array.isArray(rc.body.errors) && rc.body.errors.some(function (e) { return /中文文本重复/.test(e.message); }) &&
      runGitText(repoD, ['rev-parse', 'HEAD']).stdout === hD0,
      'P-D8. 只选 items 时最终组合同基线通用词条中文重复 → 400 校验错误、不提交（HEAD 不变）', rc.status + ' ' + JSON.stringify(rc.body && rc.body.error));
  } finally { await stopServer(srv); }

  // ---------- E. git commit 失败 → finally 恢复完整当前工作区（含未选修改）；修好后重试成功 ----------
  const repoE = makeCurrentSchemaGitRepo(tmpBase, 'partial-e');
  srv = null;
  try {
    srv = await startServer(repoE);
    let g = await getData(srv.url); let st = Core.hydrateWorkspace(g.body);
    Core.setTableZh(st, 'items', 0, 'name', '回滚验证物品');
    Core.setTableZh(st, 'upgrades', 0, 'name', '回滚验证强化');
    st.rarities[0].accent = '#778899';
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Rollback Generic');
    const payloadE = Core.buildPayload(st);
    const hE0 = runGitText(repoE, ['rev-parse', 'HEAD']).stdout;
    const hooksDir = path.join(repoE, '.git', 'hooks');
    fs.mkdirSync(hooksDir, { recursive: true });
    const hook = path.join(hooksDir, 'pre-commit');
    fs.writeFileSync(hook, '#!/bin/sh\necho hook-reject >&2\nexit 1\n', 'utf8');
    try { fs.chmodSync(hook, 0o755); } catch (e) { /* Windows 可忽略 */ }
    let rc = await postCommit(srv.url, { message: '应被 pre-commit 拒绝', tables: ['items', 'rarities'], workspace: payloadE });
    check(rc.status === 500 && rc.body.ok === false && /git commit 失败/.test(rc.body.error || '') && rc.body.saved === true && runGitText(repoE, ['rev-parse', 'HEAD']).stdout === hE0,
      'P-E1. git commit 被 hook 拒绝（模拟提交失败）→ 500 明确错误、HEAD 不变、saved=true', rc.status + ' ' + JSON.stringify(rc.body && rc.body.error));
    const diskE = { catalog: readJson(projectPaths(repoE).catalog), config: readJson(projectPaths(repoE).config), localization: readJson(projectPaths(repoE).localization) };
    check(diskE.catalog.items[0].name === '回滚验证物品' && diskE.config.upgrades[0].name === '回滚验证强化' && diskE.config.rarities[0].accent === '#778899' &&
      locEntryOf(diskE.localization, '巨型钛金爪').zh === '回滚验证强化' && locEntryOf(diskE.localization, '开始游戏').en === 'Rollback Generic',
      'P-E2. 提交失败后 finally 恢复的是「全部当前修改」三文件（选中 + 未选的强化名 / 通用词条都在，不是只含所选表的半成品）');
    const stE = Core.hydrateWorkspace((await getData(srv.url)).body);
    check(Core.validateWorkspace(stE).ok && Core.getZhForKey(stE, stE.items[0].nameKey) === '回滚验证物品' && Core.getZhForKey(stE, stE.upgrades[0].nameKey) === '回滚验证强化',
      'P-E3. 失败恢复后 /api/data 校验通过、当前编辑值完整', JSON.stringify(Core.validateWorkspace(stE).errors.slice(0, 2)));
    fs.unlinkSync(hook);
    rc = await postCommit(srv.url, { message: '重试：修复后提交所选表', tables: ['items', 'rarities'] });
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.hash !== hE0, 'P-E4. 移除 hook 后重试（不带 workspace，提交已保存的当前工作区）→ 成功');
    check(rc.body.commit && rc.body.commit.message === '重试：修复后提交所选表' && rc.body.commit.pushed === true && rc.body.commit.files.length >= 2 &&
      runGitText(bareOf(repoE), ['rev-parse', 'HEAD']).stdout === rc.body.commit.hash,
      'P-E5. 重试成功 commit：message 正确 / pushed=true / files 非空 / 临时 bare remote HEAD 一致（' + (rc.body.commit && rc.body.commit.files.join(',')) + '）');
  } finally { await stopServer(srv); }
  // ---------- F. v0.2.12 类别表部分提交：只选 categories → catalog 类别文本派生 / 只选 items 换类别 → 用基线类别 zh / 缺类别校验失败 ----------
  const repoCatA = makeCurrentSchemaGitRepo(tmpBase, 'partial-categories-a');
  let srvCat = null;
  try {
    srvCat = await startServer(repoCatA);
    const hCA0 = runGitText(repoCatA, ['rev-parse', 'HEAD']).stdout;
    let g = await getData(srvCat.url); let st = Core.hydrateWorkspace(g.body);
    Core.setCategoryZh(st, 2, '潮流手办·分类改');
    Core.setCategoryEn(st, 2, 'Designer Toys Updated');
    const newCatIdx = Core.addCategory(st);
    Core.setItemCategoryId(st, 0, 'cat_001'); // 明确基线类别无效操作（保持）
    st.items[0].basePrice = 4671; // 未选 items 修改
    Core.setTableZh(st, 'items', 1, 'name', '未选物品改名');
    check(newCatIdx === 50 && st.categories[50].id === 'cat_051' && st.categories[2].zh === '潮流手办·分类改' && st.categories[2].en === 'Designer Toys Updated' && st.items[0].basePrice === 4671 && st.loc.length === 270 && Core.validateWorkspace(st).ok,
      'P-F1. 前置：只改类别表 cat_003 zh/en + 新增 cat_051；未选 items 改 i301.basePrice / i302.name → 完整工作区校验通过');
    let rc = await postCommit(srvCat.url, { message: '配表更新 · 仅提交类别表（catalog 派生）', tables: ['categories'], workspace: Core.buildPayload(st) });
    const cCA = (rc.body && rc.body.commit) || {};
    const hCA1 = runGitText(repoCatA, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && cCA.hash === hCA1 && hCA1 !== hCA0 && cCA.pushed === true && JSON.stringify(cCA.tables) === JSON.stringify(['categories']) && JSON.stringify(cCA.files.slice().sort()) === JSON.stringify([DATA_RELS[0], DATA_RELS[1]].sort()),
      'P-F2. 只选 categories 提交成功：tables=[categories]，实际文件 = catalog + config（catalog 类别文本随最终 categories 派生；localization 无类别词条不带）', rc.status + ' ' + JSON.stringify(rc.body && (rc.body.error || rc.body.errors || '')).slice(0, 500));
    const hCatCA = gitShowJson(repoCatA, DATA_RELS[0]), hCfgCA = gitShowJson(repoCatA, DATA_RELS[1]), hLocCA = gitShowJson(repoCatA, DATA_RELS[2]);
    check(hCfgCA.categories.length === 51 && hCfgCA.categories[2].zh === '潮流手办·分类改' && hCfgCA.categories[2].en === 'Designer Toys Updated' && hCfgCA.categories[50].id === 'cat_051' && hCfgCA.categories[50].zh === '新类别 1' && hCfgCA.categories[50].en === 'New Category 1' &&
      JSON.stringify(hCfgCA.rarities) === JSON.stringify(baseCfg.rarities) && JSON.stringify(hCfgCA.upgrades) === JSON.stringify(baseCfg.upgrades) && JSON.stringify(hCfgCA.consumables) === JSON.stringify(baseCfg.consumables),
      'P-F3. git show HEAD config：categories 51 条（cat_003 zh/en 新值 + cat_051）；rarities/upgrades/consumables 保持基线');
    check(hCatCA.items.length === 48 && hCatCA.items[2].category === '潮流手办·分类改' && hCatCA.items[13].category === '潮流手办·分类改' && hCatCA.items[0].category === '怀旧潮玩' && hCatCA.items[0].basePrice === 4660 && hCatCA.items[1].name === '蓝釉招财猫' &&
      hCatCA.items.every(function (it) { return !('categoryId' in it); }),
      'P-F4. git show HEAD catalog：i303/i404 category 文本随类别表 zh 变为 潮流手办·分类改；未选 items 修改（i301.basePrice=4671 / i302 改名）未入库；catalog 仍只写 category 无 categoryId');
    check(hLocCA.entries.length === 270 && !hLocCA.entries.some(function (e) { return e.zh === '潮流手办·分类改' || e.en === 'Designer Toys Updated' || e.zh === '新类别 1'; }) && JSON.stringify(hLocCA) === JSON.stringify(baseLoc),
      'P-F5. git show HEAD localization 与基线完全相同（类别 zh/en 不进 loc；未选 items 改名 loc 未入库）');
    let g2 = await getData(srvCat.url); let st2 = Core.hydrateWorkspace(g2.body); let d2 = Core.computeDiff(st2, g2.body.git);
    const cnt2 = {}; Core.groupDiff(st2, g2.body.git, d2).groups.forEach(function (x) { cnt2[x.id] = x.count; });
    check(d2.count === 3 && cnt2.items === 3 && cnt2.categories === 0 && cnt2.localization === 0 && st2.categories.length === 51 && st2.items[0].basePrice === 4671 && Core.getZhForKey(st2, st2.items[1].nameKey) === '未选物品改名',
      'P-F6. 类别表提交后 /api/data：categories 归零；未选 items 修改（i301.basePrice + i302 name 原生/loc.zh）仍保留 3 项；完整工作区未丢', JSON.stringify(cnt2));
    check(readJson(projectPaths(repoCatA).config).categories.length === 51 && readJson(projectPaths(repoCatA).config).categories[2].zh === '潮流手办·分类改' && readJson(projectPaths(repoCatA).catalog).items[2].category === '潮流手办·分类改' && readJson(projectPaths(repoCatA).catalog).items[0].basePrice === 4671,
      'P-F7. 提交成功后磁盘仍是完整未选工作区：config categories 51 条、catalog i303 category 新 zh、i301 basePrice 4671 保留');
    check(runGitText(bareOf(repoCatA), ['rev-parse', 'HEAD']).stdout === hCA1 && runGitText(repoCatA, ['log', '-1', '--format=%s', 'HEAD']).stdout === '配表更新 · 仅提交类别表（catalog 派生）', 'P-F8. 类别表部分提交自动 push 到临时 bare remote，message 正确');
    // 再提交剩余 items（此时 categories 已同步，应只提交 items 的 3 项）
    rc = await postCommit(srvCat.url, { message: '配表更新 · 提交剩余 items', tables: ['items'], workspace: Core.buildPayload(st2) });
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.pushed === true && JSON.stringify(rc.body.commit.tables) === JSON.stringify(['items']), 'P-F9. 再提交剩余 items：成功并自动 push');
  } finally { await stopServer(srvCat); }

  const repoCatB = makeCurrentSchemaGitRepo(tmpBase, 'partial-categories-b');
  srvCat = null;
  try {
    srvCat = await startServer(repoCatB);
    let g = await getData(srvCat.url); let st = Core.hydrateWorkspace(g.body);
    Core.setItemCategoryId(st, 0, 'cat_002'); // 换类别（未选 categories）
    st.items[0].basePrice = 4671;
    Core.setTableZh(st, 'items', 1, 'name', '选items改名');
    Core.setCategoryZh(st, 2, '潮流手办·未选分类改');
    Core.setCategoryEn(st, 2, 'Unselected Category En');
    Core.addCategory(st); // 未选的新类别也不能进 commit
    check(Core.validateWorkspace(st).ok, 'P-F10. 前置：items 换类别 cat_001→cat_002 + 改价/改名；categories 未选改 zh/en + 新类别 → 完整工作区校验通过');
    const rc = await postCommit(srvCat.url, { message: '配表更新 · 只提交物品表换类别', tables: ['items'], workspace: Core.buildPayload(st) });
    const cCB = (rc.body && rc.body.commit) || {};
    const hCB1 = runGitText(repoCatB, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && cCB.pushed === true && JSON.stringify(cCB.tables) === JSON.stringify(['items']) && JSON.stringify(cCB.files.slice().sort()) === JSON.stringify([DATA_RELS[0], DATA_RELS[2]].sort()),
      'P-F11. 只选 items 换类别提交成功：tables=[items]，文件 = catalog + localization（config 未选类别改动不进 commit）', rc.status + ' ' + JSON.stringify(rc.body && (rc.body.error || rc.body.errors || '')).slice(0, 500));
    const hCatCB = gitShowJson(repoCatB, DATA_RELS[0]), hCfgCB = gitShowJson(repoCatB, DATA_RELS[1]), hLocCB = gitShowJson(repoCatB, DATA_RELS[2]);
    check(hCatCB.items.length === 48 && hCatCB.items[0].category === '工艺摆件' && hCatCB.items[2].category === '潮流手办' && hCatCB.items[13].category === '潮流手办' && hCatCB.items[0].basePrice === 4671 && hCatCB.items[1].name === '选items改名' && !('categoryId' in hCatCB.items[0]),
      'P-F12. git show HEAD catalog：i301 换到 cat_002 并用基线类别 zh「工艺摆件」写入 category；未选类别改 zh 不影响 HEAD 的 i303/i404（仍 潮流手办）；items 改价/改名已提交');
    check(JSON.stringify(hCfgCB) === JSON.stringify(baseCfg) && hCfgCB.categories.length === 50 && hCfgCB.categories[2].zh === '潮流手办' && hCfgCB.categories[2].en === 'Designer Toys',
      'P-F13. git show HEAD config 仍基线：categories 50 条（未选类别 zh/en 改动与 cat_051 均未入库）');
    check(hLocCB.entries.length === 270 && locEntryOf(hLocCB, '蓝釉招财猫').zh === '选items改名' && !hLocCB.entries.some(function (e) { return e.key === '潮流手办' || e.zh === '潮流手办·未选分类改'; }), 'P-F14. git show HEAD localization：随 items 的名称改动入库；无类别词条');
    const gB2 = await getData(srvCat.url); const stB2 = Core.hydrateWorkspace(gB2.body); const dB2 = Core.computeDiff(stB2, gB2.body.git); const cntB2 = {}; Core.groupDiff(stB2, gB2.body.git, dB2).groups.forEach(function (x) { cntB2[x.id] = x.count; });
    check(dB2.count === 4 && cntB2.categories === 4 && cntB2.items === 0 && stB2.categories.length === 51 && stB2.categories[2].zh === '潮流手办·未选分类改' && stB2.categories[2].en === 'Unselected Category En' && readJson(projectPaths(repoCatB).config).categories.length === 51,
      'P-F15. 提交后 /api/data：items 归零，未选 categories 修改（cat_003 zh+en 2 项 + 新增 cat_051 2 项）仍保留工作区，磁盘完整不丢（diff 4 categories）', JSON.stringify(cntB2));
  } finally { await stopServer(srvCat); }

  const repoCatC = makeCurrentSchemaGitRepo(tmpBase, 'partial-categories-c');
  srvCat = null;
  try {
    srvCat = await startServer(repoCatC);
    let g = await getData(srvCat.url); let st = Core.hydrateWorkspace(g.body);
    Core.addCategory(st); Core.setItemCategoryId(st, 0, 'cat_051');
    check(Core.validateWorkspace(st).ok, 'P-F16. 前置：完整工作区新增 cat_051 并让 i301 引用 → 校验通过');
    const hCC0 = runGitText(repoCatC, ['rev-parse', 'HEAD']).stdout; const beforeCC = projectHashes(repoCatC);
    const rc = await postCommit(srvCat.url, { message: '类别组合校验应失败', tables: ['items'], workspace: Core.buildPayload(st) });
    check(rc.status === 400 && Array.isArray(rc.body.errors) && rc.body.errors.some(function (e) { return /categoryId/.test(e.field || '') || /categoryId/.test(e.message || ''); }) && /类别表|categoryId/.test(JSON.stringify(rc.body.errors)) &&
      runGitText(repoCatC, ['rev-parse', 'HEAD']).stdout === hCC0 && rc.body.saved === true && readJson(projectPaths(repoCatC).config).categories.length === 51,
      'P-F17. 只选 items 但 i301.categoryId=cat_051 不在最终基线 categories → 最终组合校验 400（categoryId 在类别表中不存在），HEAD 不变不提交；完整当前工作区已保存保留（saved=true，类别仍 51 条）', rc.status + ' ' + JSON.stringify(rc.body && (rc.body.errors || rc.body.error || '')).slice(0, 400));
    // 类别表被选 + 物品引用新类别 → 应成功
    const rc2 = await postCommit(srvCat.url, { message: '类别表与物品表一起提交新类别', tables: ['categories', 'items'], workspace: Core.buildPayload(st) });
    check(rc2.status === 200 && rc2.body.ok === true && rc2.body.commit && rc2.body.commit.categories === undefined && JSON.stringify(rc2.body.commit.tables) === JSON.stringify(['items', 'categories']) && rc2.body.commit.pushed === true && rc2.body.commit.files.slice().sort().indexOf(DATA_RELS[1]) >= 0 && rc2.body.commit.files.slice().sort().indexOf(DATA_RELS[0]) >= 0,
      'P-F18. 同一工作区选 categories + items 一起提交 → 成功：新 cat_051 与 i301 引用共同入库，catalog/config 同步', rc2.status + ' ' + JSON.stringify(rc2.body && (rc2.body.errors || rc2.body.error || '')).slice(0, 300));
    const hCatCC = gitShowJson(repoCatC, DATA_RELS[0]), hCfgCC = gitShowJson(repoCatC, DATA_RELS[1]);
    check(hCfgCC.categories.length === 51 && hCfgCC.categories[50].id === 'cat_051' && hCatCC.items[0].category === '新类别 1' && runGitText(bareOf(repoCatC), ['rev-parse', 'HEAD']).stdout === rc2.body.commit.hash,
      'P-F19. git show HEAD：categories 51 含 cat_051，i301.category=新类别 1，临时 bare remote 同步');
  } finally { await stopServer(srvCat); }
  // ---------- G. v0.2.15 全局配置 expectedAmount：保存/校验 / 只选 settings 部分提交 / 未选 settings 保持基线 ----------
  const repoSetA = makeCurrentSchemaGitRepo(tmpBase, 'settings-partial-a');
  let srvSet = null;
  try {
    srvSet = await startServer(repoSetA);
    let g = await getData(srvSet.url);
    check(g.body && g.body.config && g.body.config.expectedAmount === 1 && Object.keys(g.body.config)[0] === 'expectedAmount', 'G1. GET /api/data.config.expectedAmount=1（顶层第一项，全局配置默认预期金额 1 亿）', JSON.stringify(g.body && g.body.config && Object.keys(g.body.config)));
    let st = Core.hydrateWorkspace(g.body);
    check(st.settings.length === 1 && st.settings[0].expectedAmount === 1 && Core.validateWorkspace(st).ok, 'G2. hydrate GET：state.settings=[{expectedAmount:1}] 且校验通过');
    const beforeSet = projectHashes(repoSetA); const headSet0 = runGitText(repoSetA, ['rev-parse', 'HEAD']).stdout;
    for (const badVal of [0, -1, 1.5, 'abc', '', 1000001]) {
      st = Core.hydrateWorkspace(g.body); st.settings[0].expectedAmount = badVal;
      const rcBad = await postPayload(srvSet.url, Core.buildPayload(st));
      check(rcBad.status === 400 && rcBad.body && rcBad.body.ok === false && Array.isArray(rcBad.body.errors) && rcBad.body.errors.some(function (e) { return e.table === 'settings' && e.index === 0 && e.field === 'expectedAmount' && /预期金额 expectedAmount 必须为 1–1000000 的正整数/.test(e.message || ''); }) && sameHashes(beforeSet, projectHashes(repoSetA)) && runGitText(repoSetA, ['rev-parse', 'HEAD']).stdout === headSet0,
        'G3. 预期金额非法值 ' + JSON.stringify(badVal) + ' → POST /api/save 400 定位 settings[0].expectedAmount，三份文件/HEAD 不变');
    }
    st = Core.hydrateWorkspace(g.body); st.settings[0].expectedAmount = 5;
    check(Core.validateWorkspace(st).ok, 'G4. 改预期金额 1→5：validateWorkspace 通过');
    let r = await postPayload(srvSet.url, Core.buildPayload(st));
    const cfgSetDisk = readJson(projectPaths(repoSetA).config);
    const gSet5 = await getData(srvSet.url);
    check(r.status === 200 && r.body && r.body.ok === true && r.body.summary && r.body.summary.expectedAmount === 5 && cfgSetDisk.expectedAmount === 5 && typeof cfgSetDisk.expectedAmount === 'number' && Object.keys(cfgSetDisk).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && gSet5.body.config.expectedAmount === 5 && gSet5.body.config.categories.length === 50,
      'G5. 预期金额 5 保存成功：game-config 顶层第一项 expectedAmount=5(number)，顺序 expectedAmount,categories,...；GET 回读 5，类别/其它数据不变', r.status + ' ' + JSON.stringify(r.body && r.body.errors || r.body && r.body.error));
    check(Core.hydrateWorkspace(gSet5.body).settings[0].expectedAmount === 5, 'G6. 保存后重新 GET/hydrate 仍为预期金额 5（重载保留）');
    // 未选表修改（items.basePrice / upgrades.step / 通用 loc），只选 settings 部分提交
    st = Core.hydrateWorkspace(gSet5.body);
    st.items[0].basePrice = 4671; st.upgrades[0].step = 0.07;
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Settings Only Commit');
    check(Core.validateWorkspace(st).ok && Core.computeDiff(st, gSet5.body.git).count === 4, 'G7. 前置：settings 已 5（1 项）+ 未选 items.basePrice / upgrades.step / 通用 loc -> 当前 diff 4 项');
    const rcSet = await postCommit(srvSet.url, { message: '配表更新 · 只提交全局配置预期金额', tables: ['settings'], workspace: Core.buildPayload(st) });
    const csSet = (rcSet.body && rcSet.body.commit) || {};
    const gSetAfter = await getData(srvSet.url);
    const stSetAfter = Core.hydrateWorkspace(gSetAfter.body);
    const hCfgSet = gitShowJson(repoSetA, DATA_RELS[1]), hCatSet = gitShowJson(repoSetA, DATA_RELS[0]), hLocSet = gitShowJson(repoSetA, DATA_RELS[2]);
    check(rcSet.status === 200 && rcSet.body.ok === true && csSet.pushed === true && JSON.stringify(csSet.tables) === JSON.stringify(['settings']) && JSON.stringify(csSet.files) === JSON.stringify([DATA_RELS[1]]) && hCfgSet.expectedAmount === 5 && hCfgSet.categories.length === 50 && hCfgSet.upgrades[0].step === 0.05 && JSON.stringify(hCatSet) === JSON.stringify(baseCat) && JSON.stringify(hLocSet) === JSON.stringify(baseLoc),
      'G8. 只选 settings 部分提交成功：commit.tables=[settings]、files 仅 game-config；HEAD expectedAmount=5，未选 items/upgrades/loc 均保持基线（catalog/localization 字节不变），自动 push=true', rcSet.status + ' ' + JSON.stringify(rcSet.body && (rcSet.body.error || rcSet.body.errors || '')).slice(0, 300));
    const diffSetAfter = Core.computeDiff(stSetAfter, gSetAfter.body.git); const countsSetAfter = {}; Core.groupDiff(stSetAfter, gSetAfter.body.git, diffSetAfter).groups.forEach(function (x) { countsSetAfter[x.id] = x.count; });
    check(diffSetAfter.count === 3 && countsSetAfter.settings === 0 && countsSetAfter.items === 1 && countsSetAfter.upgrades === 1 && countsSetAfter.localization === 1 && stSetAfter.settings[0].expectedAmount === 5 && stSetAfter.items[0].basePrice === 4671 && stSetAfter.upgrades[0].step === 0.07 && Core.getEnForKey(stSetAfter, '开始游戏') === 'Settings Only Commit' && readJson(projectPaths(repoSetA).config).expectedAmount === 5 && readJson(projectPaths(repoSetA).catalog).items[0].basePrice === 4671,
      'G9. settings-only 提交后：/api/data diff 只剩未选 items 1 + upgrades 1 + localization 1；完整当前工作区（含 settings=5 与未选修改）保留在磁盘，不丢', JSON.stringify(countsSetAfter));
    check(runGitText(bareOf(repoSetA), ['rev-parse', 'HEAD']).stdout === runGitText(repoSetA, ['rev-parse', 'HEAD']).stdout, 'G10. settings-only 提交自动 push 到临时 bare remote（HEAD 一致）');
  } finally { await stopServer(srvSet); }

  const repoSetB = makeCurrentSchemaGitRepo(tmpBase, 'settings-partial-b');
  srvSet = null;
  try {
    srvSet = await startServer(repoSetB);
    let g = await getData(srvSet.url); let st = Core.hydrateWorkspace(g.body);
    st.settings[0].expectedAmount = 5; st.items[0].basePrice = 4671;
    check(Core.validateWorkspace(st).ok, 'G11. 前置：预期金额 5（settings 未选）+ items.basePrice 4671（选中 items）');
    const rcSetB = await postCommit(srvSet.url, { message: '配表更新 · 只提交 items 不动未选 settings', tables: ['items'], workspace: Core.buildPayload(st) });
    const csSetB = (rcSetB.body && rcSetB.body.commit) || {};
    const hCfgSetB = gitShowJson(repoSetB, DATA_RELS[1]); const hCatSetB = gitShowJson(repoSetB, DATA_RELS[0]);
    const gSetB = await getData(srvSet.url); const stSetB = Core.hydrateWorkspace(gSetB.body); const dSetB = Core.computeDiff(stSetB, gSetB.body.git); const cSetB = {}; Core.groupDiff(stSetB, gSetB.body.git, dSetB).groups.forEach(function (x) { cSetB[x.id] = x.count; });
    check(rcSetB.status === 200 && rcSetB.body.ok === true && csSetB.pushed === true && JSON.stringify(csSetB.tables) === JSON.stringify(['items']) && JSON.stringify(csSetB.files) === JSON.stringify([DATA_RELS[0]]) && hCfgSetB.expectedAmount === 1 && JSON.stringify(hCfgSetB.categories) === JSON.stringify(baseCfg.categories) && hCatSetB.items[0].basePrice === 4671,
      'G12. 未选 settings、只提交 items：HEAD config.expectedAmount 仍基线 1，catalog 新 basePrice 4671；files 仅 catalog；自动 push=true', rcSetB.status + ' ' + JSON.stringify(rcSetB.body && (rcSetB.body.error || rcSetB.body.errors || '')).slice(0, 300));
    check(dSetB.count === 1 && cSetB.settings === 1 && cSetB.items === 0 && stSetB.settings[0].expectedAmount === 5 && readJson(projectPaths(repoSetB).config).expectedAmount === 5,
      'G13. 提交后未选 settings 修改保留：/api/data diff 仅 settings.expectedAmount 1 项（1→5），磁盘 config expectedAmount 仍当前 5（HEAD 基线为 1）', JSON.stringify(cSetB));
  } finally { await stopServer(srvSet); }

  notes.push('全局配置 settings 临时仓库：settings-partial-a / settings-partial-b（如 --keep-temp 保留）');

  notes.push('类别表部分提交临时仓库：partial-categories-a / partial-categories-b / partial-categories-c（如 --keep-temp 保留）');

  notes.push('部分提交验证临时仓库：partial-a / partial-b / partial-c / partial-d / partial-e（如 --keep-temp 保留）');
}

// ======================= 4d. 自动 push / 手动 push 补救 =======================

async function pushTests(tmpBase, ctx) {
  section('4d. 自动 push：临时 bare remote 前进 / 坏路径·被拒时保留本地 commit + ahead / POST /api/push 重试 / 无 upstream');
  const JSON_HEADERS = { 'Content-Type': 'application/json' };
  const postPush = async function (url) {
    return httpJson(url + 'api/push', { method: 'POST', headers: JSON_HEADERS, body: JSON.stringify({}) });
  };

  // ---------- 有临时 bare remote + upstream：成功 → 坏路径失败 → 手动 push 成功 → 被拒 → 手动 push 成功 → 累积 unpushed 一并推送 ----------
  const repo = makeCurrentSchemaGitRepo(tmpBase, 'push-repo');
  const bare = bareOf(repo);
  let srv = null;
  try {
    srv = await startServer(repo);
    const g0 = await getData(srv.url);
    check(g0.body.git.available === true && g0.body.git.hasUpstream === true && g0.body.git.ahead === 0 &&
      /^origin\//.test(g0.body.git.upstream || '') && runGitText(repo, ['remote', 'get-url', 'origin']).stdout === bare,
      'PUSH-0. 临时仓库带 origin（临时 bare remote）与 upstream=' + g0.body.git.upstream + '，ahead=0（绝无真实 origin）');

    let st = Core.hydrateWorkspace(g0.body);
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Push Sync 1');
    let rc = await postCommit(srv.url, { message: '推送测试 提交 1', tables: ['localization'], workspace: Core.buildPayload(st) });
    const h1 = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.pushed === true && !rc.body.commit.pushError &&
      rc.body.commit.short === h1.slice(0, 7) && runGitText(bare, ['rev-parse', 'HEAD']).stdout === h1 && rc.body.git.ahead === 0 &&
      runGitText(repo, ['ls-remote', 'origin']).stdout.indexOf(h1) >= 0,
      'PUSH-1. 自动 push 成功：commit.pushed=true、无 pushError、ahead=0、临时 bare HEAD 与 git ls-remote 均到新 HEAD', rc.status + ' ' + JSON.stringify(rc.body && (rc.body.error || rc.body.commit)));

    // 把临时 remote 改成坏路径 → 自动 push 失败但本地 commit 保留
    const goodUrl = runGitText(repo, ['remote', 'get-url', 'origin']).stdout;
    const badUrl = goodUrl + '-missing-for-test';
    runGitText(repo, ['remote', 'set-url', 'origin', badUrl]);
    st = Core.hydrateWorkspace((await getData(srv.url)).body);
    Core.setLocEn(st, Core.findLocIndexByKey(st, '设置'), 'Settings Push Fail');
    rc = await postCommit(srv.url, { message: '推送测试 提交 2 远端坏路径', tables: ['localization'], workspace: Core.buildPayload(st) });
    const h2 = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.hash === h2 && h2 !== h1 &&
      rc.body.commit.pushed === false && /git push 失败/.test(rc.body.commit.pushError || '') &&
      runGitText(bare, ['rev-parse', 'HEAD']).stdout === h1 && rc.body.git.ahead === 1 && rc.body.git.hasUpstream === true,
      'PUSH-2. 远端坏路径：本地 commit 保留（HEAD 前进）/ 响应仍 ok:true + pushed:false + pushError / bare 仍 h1 / ahead=1', JSON.stringify({ pushed: rc.body.commit && rc.body.commit.pushed, err: rc.body.commit && rc.body.commit.pushError, ahead: rc.body.git && rc.body.git.ahead }));
    const g2 = await getData(srv.url); const st2 = Core.hydrateWorkspace(g2.body);
    check(g2.body.git.ahead === 1 && g2.body.git.hasUpstream === true && st2.loc.some(function (e) { return e.key === '设置' && e.en === 'Settings Push Fail'; }) &&
      Core.computeDiff(st2, g2.body.git).count === 0,
      'PUSH-3. 失败后 /api/data：ahead=1、新内容已本地提交（diff=0）、数据不丢');
    let pr = await postPush(srv.url);
    check(pr.status === 502 && pr.body.ok === false && pr.body.pushed === false && /git push 失败/.test(pr.body.error || '') &&
      pr.body.git && pr.body.git.ahead === 1 && runGitText(repo, ['rev-parse', 'HEAD']).stdout === h2,
      'PUSH-4. 坏远端时 POST /api/push → 502 {ok:false,pushed:false,error}，HEAD/ahead 不变', JSON.stringify(pr.body && pr.body.error));

    // 修好 remote → POST /api/push 只推送不 commit → ahead 归零 → bare/ls-remote 前进
    runGitText(repo, ['remote', 'set-url', 'origin', goodUrl]);
    const headBeforePush = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    pr = await postPush(srv.url);
    check(pr.status === 200 && pr.body.ok === true && pr.body.pushed === true && pr.body.head === h2 && pr.body.short === h2.slice(0, 7) &&
      pr.body.ahead === 0 && pr.body.git && pr.body.git.ahead === 0 && !!pr.body.upstream &&
      runGitText(repo, ['rev-parse', 'HEAD']).stdout === headBeforePush && runGitText(bare, ['rev-parse', 'HEAD']).stdout === h2 &&
      runGitText(repo, ['ls-remote', 'origin']).stdout.indexOf(h2) >= 0,
      'PUSH-5. 修好远端后 POST /api/push → 200 pushed:true、ahead=0、bare HEAD=h2、不产生新 commit（HEAD 不变）');
    let g3 = await getData(srv.url);
    check(g3.body.git.ahead === 0 && Core.computeDiff(Core.hydrateWorkspace(g3.body), g3.body.git).count === 0, 'PUSH-6. push 成功后 GET /api/data：ahead=0、diff=0');

    // bare remote 的 pre-receive 拒绝 → 自动 push 失败仍保留本地 commit；移除 hook 后 /api/push 成功
    const hook = path.join(bare, 'hooks', 'pre-receive');
    fs.mkdirSync(path.dirname(hook), { recursive: true });
    fs.writeFileSync(hook, '#!/bin/sh\necho rejected by verify pre-receive >&2\nexit 1\n', 'utf8');
    try { fs.chmodSync(hook, 0o755); } catch (e) { /* Windows 可忽略 */ }
    st = Core.hydrateWorkspace(g3.body);
    Core.setLocEn(st, Core.findLocIndexByKey(st, '设置'), 'Settings Push Rejected');
    rc = await postCommit(srv.url, { message: '推送测试 提交 3 被远端拒绝', tables: ['localization'], workspace: Core.buildPayload(st) });
    const h3 = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.hash === h3 && rc.body.commit.pushed === false &&
      /git push 失败/.test(rc.body.commit.pushError || '') && rc.body.git.ahead === 1 && runGitText(bare, ['rev-parse', 'HEAD']).stdout === h2,
      'PUSH-7. bare remote pre-receive 拒绝：本地 commit 仍成功、pushed:false + pushError、ahead=1、远端仍 h2', JSON.stringify(rc.body.commit && rc.body.commit.pushError));
    fs.unlinkSync(hook);
    pr = await postPush(srv.url);
    check(pr.status === 200 && pr.body.ok === true && pr.body.pushed === true && pr.body.head === h3 && pr.body.ahead === 0 &&
      runGitText(bare, ['rev-parse', 'HEAD']).stdout === h3, 'PUSH-8. 移除拒绝 hook 后 POST /api/push 成功 → pushed:true、ahead=0、bare HEAD=h3');

    // 此前已有本地未推送提交（手工 local-extra commit，ahead=1）→ 再自动 commit 时普通 git push 一并推送多个提交
    fs.writeFileSync(path.join(repo, 'local-extra.txt'), 'local extra unpushed commit\n', 'utf8');
    runGitText(repo, ['add', 'local-extra.txt']);
    runGitText(repo, ['commit', '-qm', 'local extra unpushed']);
    const g4 = await getData(srv.url);
    check(g4.body.git.ahead === 1, 'PUSH-9a. 手工制造 1 个本地未推送提交（不影响配表数据）→ ahead=1');
    st = Core.hydrateWorkspace(g4.body);
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'Push Sync After Local Extra');
    rc = await postCommit(srv.url, { message: '推送测试 提交 4 带上本地领先', tables: ['localization'], workspace: Core.buildPayload(st) });
    const h4 = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.pushed === true && rc.body.git.ahead === 0 &&
      runGitText(bare, ['rev-parse', 'HEAD']).stdout === h4 && runGitText(bare, ['cat-file', '-e', 'HEAD:local-extra.txt']).code === 0,
      'PUSH-9. 自动 push 一并推送此前 unpushed 提交：bare HEAD=h4、local-extra.txt 在远端、ahead=0');
  } finally { await stopServer(srv); }

  // ---------- 无 remote / 无 upstream：本地 commit 仍成功，pushed:false + pushError；/api/push 409 ----------
  const repoN = makeCurrentSchemaGitRepo(tmpBase, 'push-no-remote', true);
  let srvN = null;
  try {
    srvN = await startServer(repoN);
    const g = await getData(srvN.url);
    check(g.body.git.available === true && g.body.git.hasUpstream === false && g.body.git.upstream === null && g.body.git.ahead === null,
      'PUSH-10. 无 remote 仓库：git.available=true / hasUpstream=false / upstream=null / ahead=null');
    let st = Core.hydrateWorkspace(g.body);
    Core.setLocEn(st, Core.findLocIndexByKey(st, '开始游戏'), 'No Remote Yet');
    const h0 = runGitText(repoN, ['rev-parse', 'HEAD']).stdout;
    let rc = await postCommit(srvN.url, { message: '无 remote 提交', tables: ['localization'], workspace: Core.buildPayload(st) });
    const h1 = runGitText(repoN, ['rev-parse', 'HEAD']).stdout;
    check(rc.status === 200 && rc.body.ok === true && rc.body.commit && rc.body.commit.pushed === false && /upstream/.test(rc.body.commit.pushError || '') &&
      h1 !== h0 && rc.body.git.hasUpstream === false && rc.body.git.ahead === null,
      'PUSH-11. 无 remote：本地 commit 成功、pushed:false + pushError（无 upstream），不假装提交失败', JSON.stringify(rc.body.commit && rc.body.commit.pushError));
    let pr = await postPush(srvN.url);
    check(pr.status === 409 && pr.body.ok === false && pr.body.pushed === false && /upstream/.test(pr.body.error || '') && runGitText(repoN, ['rev-parse', 'HEAD']).stdout === h1,
      'PUSH-12. 无 upstream 时 POST /api/push → 409 {ok:false,pushed:false,error}，HEAD 不变');
  } finally { await stopServer(srvN); }
  notes.push('push 验证临时仓库：push-repo / push-no-remote 及各自 bare remote（*.git，位于临时目录；如 --keep-temp 保留）');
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
  section('5. 无头浏览器主流程（mock AI）：逻辑表侧栏 / 提交弹窗（按表部分提交）/ deepseek-flash 翻译与图标 / 保存 / 重载 / 错误映射');
  if (NO_BROWSER) { skip('无头浏览器主流程', '命令行指定 --no-browser'); return; }
  const puppeteer = loadPuppeteer();
  if (!puppeteer) { skip('无头浏览器主流程', '找不到 puppeteer（可设置 PUPPETEER_MODULE；或只跑静态+HTTP 验证）'); return; }
  const chromePath = findChrome();
  if (!chromePath) { skip('无头浏览器主流程', '找不到 Chrome/Edge（可设置 CHROME_PATH）'); return; }

  const N = ctx.N;
  const repo = makeCurrentSchemaGitRepo(tmpBase, 'browser-main-repo');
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
    page.on('console', function (msg) {
      if (msg.type() === 'error') {
        const tx = msg.text();
        if (tx.indexOf('Failed to load resource') >= 0 && tx.indexOf('502') >= 0) return; // 故意触发的 mock 生图失败 502
        pageErrors.push('console: ' + tx);
      }
    });
    page.on('requestfailed', function (req) { pageErrors.push('requestfailed: ' + req.url() + ' ' + (req.failure() ? req.failure().errorText : '')); });
    page.on('dialog', async function (dialog) { dialogMessages.push(dialog.message()); try { await dialog.accept(); } catch (e) { /* ignore */ } });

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
    const waitFn = async function (fn, arg, timeout) {
      await page.waitForFunction(fn, { timeout: timeout || 15000 }, arg);
      await sleep(140);
    };
    const stateInfo = async function () {
      return page.evaluate(function () {
        const s = window.__configEditor.getState();
        const d = window.__configEditor.getDiff();
        const ls = window.ConfigCore.locStats(s);
        const gc = window.__configEditor.getLogicalGroups().groups;
        const counts = {}; gc.forEach(function (g) { counts[g.id] = g.count; });
        return { count: d.count, locLen: s.loc.length, total: ls.total, bound: ls.bound, generic: ls.generic, dirty: window.__configEditor.isDirty(), valOk: window.__configEditor.getValidation().ok, counts: counts };
      });
    };
    const groupCounts = async function () {
      return page.evaluate(function () {
        const gc = window.__configEditor.getLogicalGroups().groups;
        const counts = {}; gc.forEach(function (g) { counts[g.id] = g.count; });
        return counts;
      });
    };
    const sidebarTables = async function () { return page.$$eval('#git-table-list .git-table-btn', function (els) { return els.map(function (e) { return e.dataset.gitTable; }); }); };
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
      await waitFn(function () { return !window.__configEditor.isDirty(); }, null, 15000);
      await sleep(200);
      return dialogMessages.length - before;
    };
    const installFetchDelay = async function (pathPart, ms) {
      await page.evaluate(function (part, delay) {
        const orig = window.fetch.bind(window);
        window.__verifyOrigFetch = orig;
        window.fetch = function (url, opts) {
          if (String(url).indexOf(part) >= 0) {
            return new Promise(function (resolve) { setTimeout(function () { resolve(orig(url, opts)); }, delay); });
          }
          return orig(url, opts);
        };
      }, pathPart, ms);
    };
    const restoreFetch = async function () {
      await page.evaluate(function () { if (window.__verifyOrigFetch) window.fetch = window.__verifyOrigFetch; });
    };

    await page.goto(server.url, { waitUntil: 'domcontentloaded', timeout: 20000 });
    await page.waitForSelector('body[data-ready="true"]', { timeout: 20000 });
    await sleep(300);

    // ===================== 初始状态（新 schema HEAD=当前真实数据，diff=0） =====================
    check((await evalText('#mode-badge')).includes('本地服务器') && (await evalText('#validation-count')) === '通过', '浏览器：初始加载状态 / 本地服务器 / 校验通过');
    check((await evalText('#load-state')).includes('类别 50') && (await evalText('#load-state')).includes('本地化 270（表内 112 / 通用 158）') && (await evalText('#load-state')).includes('星级 4') && (await evalText('#load-state')).includes('全局配置 预期金额 1 亿'), '浏览器：顶部载入摘要：类别 50、本地化 270（表内 112 / 通用 158）、星级 4、全局配置预期金额 1 亿');
    check((await evalText('#count-items')) === '48' && (await evalText('#count-categories')) === '50' && (await evalText('#count-rarities')) === '4' && (await evalText('#count-upgrades')) === '6' && (await evalText('#count-consumables')) === '2' && (await evalText('#count-settings')) === '1' && (await evalText('#count-localization')) === '158', '浏览器：页签计数 48 / 类别 50 / 4（星级）/ 6 / 2 / 全局配置 1 / 本地化页 158（只计通用可见）');
    const initInfo = await stateInfo();
    check(initInfo.count === 0 && initInfo.total === 270 && initInfo.bound === 112 && initInfo.generic === 158 && initInfo.dirty === false && initInfo.valOk === true, '浏览器：初始 diff=0、state 270 / 112 / 158、未修改、校验通过');
    check((await count('#git-table-list li')) === 0 && (await count('#git-diff-list')) === 0 && (await count('.diff-item')) === 0, '浏览器：无修改时侧栏无逐格 diff 列表（旧 #git-diff-list / .diff-item 已移除）');
    check((await page.$eval('#git-empty', function (el) { return el.hidden; })) === false && (await evalText('#git-empty')).includes('与 HEAD 一致'), '浏览器：无修改时侧栏显示「与 HEAD 一致」');
    check((await evalText('#git-change-count')) === '0' && (await evalText('#top-change-count')) === '0' && (await page.$eval('#btn-open-commit', function (el) { return el.disabled; })) === true, '浏览器：变更计数 0；无变更时「提交到 Git…」按钮禁用');
    check(/^配表更新 \d{4}-\d{2}-\d{2} \d{2}:\d{2}$/.test(await page.$eval('#commit-message', function (el) { return el.value; })), '浏览器：提交说明默认值为「配表更新 YYYY-MM-DD HH:mm」（#commit-message 在弹窗内）');
    const unityNote0 = await evalText('#unity-note');
    check(unityNote0.includes('Unity Editor 会自动导入') && unityNote0.includes('Play 中会热重载配表 / 图标 / 文案') && unityNote0.includes('无需重启 Play') &&
      unityNote0.includes('首次安装热重载脚本需 Unity 编译一次') && unityNote0.includes('独立 exe 仍需重新打包') && !unityNote0.includes('停止 Play'),
      '浏览器：#unity-note 已改为 Unity 自动导入 / Play 热重载（无需重启 Play；首次编译热重载脚本一次；独立 exe 仍需重新打包）');
    const sideText0 = await evalText('#git-sidebar');
    check(sideText0.includes('提交到 Git…') && sideText0.includes('push 当前分支到 origin') && sideText0.includes('不 force') && sideText0.includes('推送到远端') && !sideText0.includes('不自动 push'),
      '浏览器：侧栏说明改为提交后自动 push（不 force；失败可点「推送到远端」重试），不再写「不自动 push」');
    check((await page.$eval('#git-push-row', function (el) { return el.hidden; })) === false && (await page.$eval('#btn-push', function (el) { return el.disabled; })) === true &&
      (await evalText('#btn-push')).includes('已同步'), '浏览器：有 upstream 且 ahead=0 → 侧栏显示「推送到远端（已同步）」且禁用');
    const tabOrder = await page.$$eval('.tabs .tab', function (els) { return els.map(function (e) { return e.dataset.tab; }); });
    check(tabOrder.join(',') === 'items,categories,upgrades,consumables,rarities,settings,localization', '浏览器：7 个页签顺序 物品/类别/强化/道具/星级/全局配置/本地化');
    const itemHeads = await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); });
    check(itemHeads.length === 12 && itemHeads.indexOf('类别') >= 0 && itemHeads.indexOf('基础概率') >= 0 && itemHeads.indexOf('操作') >= 0 && itemHeads.indexOf('类别中文') < 0 && itemHeads.indexOf('English category') < 0 && itemHeads.every(function (h) { return h !== 'accent' && h !== 'sub'; }), '浏览器：物品表 12 列：类别为下拉单列，旧类别中文/English category 列已移除，含只读基础概率与操作');
    check((await count('select[data-table="items"][data-field="categoryId"]')) === 48 && (await count('[data-table="items"][data-field="category"], [data-table="items"][data-field="categoryEn"]')) === 0, '浏览器：物品表 48 个类别下拉 categoryId；无旧 category/categoryEn 输入控件');
    check((await page.$eval('select[data-table="items"][data-index="0"][data-field="categoryId"]', function (el) { return el.value + '|' + el.options[el.selectedIndex].textContent; })) === 'cat_001|怀旧潮玩 · Retro Toys' && (await page.$eval('select[data-table="items"][data-index="2"][data-field="categoryId"]', function (el) { return el.value; })) === 'cat_003', '浏览器：类别下拉默认显示 cat_001 怀旧潮玩 · Retro Toys；i303 选中 cat_003');
    check((await count('[data-table="items"][data-field="accent"], [data-table="items"][data-field="sub"]')) === 0, '浏览器：物品表不存在 accent/sub 输入控件（由星级表派生）');
    check((await evalText('[data-item-prob="0"]')) === '6.502%' && (await evalText('[data-item-prob="47"]')) === '0.136%', '浏览器：物品表基础概率初始显示 3 位小数（i301 6.502% / i612 0.136%）');
    check((await count('#table-host tbody tr')) === 48 && (await count('#table-host .sync-btn')) === 96 && (await count('#table-host .glyph-preview')) === 48, '浏览器：物品表 48 行 / 96 个英文同步按钮（仅名称+描述）/ 48 个 glyph 预览');
    check((await count('[data-action="delete-item"]')) === 48 && (await page.$$eval('[data-action="delete-item"]', function (els) { return els.every(function (e) { return !e.disabled; }); })) === true, '浏览器：物品表 48 行（含原 48 件）删除按钮全部可用；取消内置保护');
    check((await page.$eval('#btn-add-item', function (el) { return el.disabled; })) === false && (await evalText('#btn-add-item')).includes('新增物品'), '浏览器：物品表工具区有「＋ 新增物品」按钮（可用）');
    check((await evalText('#table-hint')).includes('DS 生成图标') && (await evalText('#table-hint')).includes('右键 # 行号') && (await evalText('#table-footnote')).includes('任意物品都可删除'), '浏览器：物品表说明含 DS 生成图标 / 右键 # 行号 / 任意物品可删（不再说内置不可删）');
    check((await evalText('#table-hint')).includes('类别表') && (await evalText('#table-hint')).includes('categoryId') && (await evalText('#table-footnote')).includes('只在类别表维护'), '浏览器：物品表说明强调类别下拉来自类别表、类别本地化只在类别表维护');
    check((await page.$eval('select[data-table="items"][data-index="2"][data-field="categoryId"]', function (el) { return el.options[el.selectedIndex].textContent; })) === '潮流手办 · Designer Toys' && (await page.$eval('select[data-table="items"][data-index="13"][data-field="categoryId"]', function (el) { return el.value; })) === 'cat_003', '浏览器：i303/i404 两行类别下拉同选 cat_003 潮流手办 · Designer Toys（共享 categoryId，不再共享 loc key）');

    // glyph 图集预览（无 icon 时）仍正常：未知 glyph → 占位；改回 → 恢复
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'no_such_glyph', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.classList.contains('is-unknown'); })) === true && (await page.$eval('.glyph-preview[data-index="0"]', function (el) { return getComputedStyle(el).backgroundImage; })) === 'none', '浏览器：未知 glyph 显示占位（is-unknown，无背景图）');
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cassette', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.classList.contains('is-unknown'); })) === false && (await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.style.backgroundPosition; })) === '0px 0px', '浏览器：glyph 改回 cassette → 图集预览恢复（0px 0px）');
    check((await stateInfo()).count === 0, '浏览器：glyph 来回改回原值 → diff 仍为 0');

    // ===================== v0.2.15：全局配置 settings / 预期金额 expectedAmount（亿）+ 实时目标金额 / 回退 =====================
    await clickTab('settings', 1);
    const setHeads = await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); });
    check(setHeads.length === 5 && setHeads[0] === '#' && setHeads[1] === '配置项' && setHeads[2] === '预期金额（亿）' && setHeads[3] === '目标金额（只读）' && setHeads[4] === '说明', '浏览器：全局配置页 5 列：# / 配置项 / 预期金额（亿）/ 目标金额（只读）/ 说明', JSON.stringify(setHeads));
    check((await evalText('#count-settings')) === '1' && (await count('[data-settings-row="0"]')) === 1 && (await evalText('[data-goal-target]')) === '¥100,000,000', '浏览器：全局配置页签 count 1 / 1 行；初始预期金额 1 亿，目标金额只读显示 ¥100,000,000');
    const setInputSel = 'input[data-table="settings"][data-index="0"][data-field="expectedAmount"]';
    const setAttrs = await page.$eval(setInputSel, function (el) { return { type: el.type, min: el.min, step: el.step, value: el.value, title: el.title, aria: el.getAttribute('aria-label'), inputMode: !!el.getAttribute('data-field') }; });
    check(setAttrs.type === 'number' && setAttrs.min === '1' && setAttrs.step === '1' && setAttrs.value === '1' && setAttrs.title.includes('亿') && setAttrs.title.includes('100,000,000') && setAttrs.aria.includes('预期金额') && setAttrs.inputMode === true,
      '浏览器：预期金额输入 type=number min=1 step=1 value=1；label/title 说明单位亿（1 亿 = ¥100,000,000）', JSON.stringify(setAttrs));
    const goalMenu0 = await page.evaluate(function () {
      const el = document.querySelector('input[data-table="settings"][data-index="0"][data-field="expectedAmount"]');
      const ev = new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 100, clientY: 100 });
      const notCancelled = el.dispatchEvent(ev);
      const targetEl = document.querySelector('[data-goal-target]');
      const ev2 = new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 100, clientY: 100 });
      const targetNotCancelled = targetEl.dispatchEvent(ev2);
      return { notCancelled: notCancelled, targetNotCancelled: targetNotCancelled, menuHidden: document.getElementById('cell-revert-menu').hidden, enHidden: document.getElementById('en-context-menu').hidden };
    });
    check(goalMenu0.notCancelled === true && goalMenu0.targetNotCancelled === true && goalMenu0.menuHidden === true && goalMenu0.enHidden === true, '浏览器：未改的预期金额输入 / 只读目标金额右键 → 不劫持原生菜单（无 cell/en 菜单）');
    await setVal(setInputSel, '5', ['input']); await sleep(260);
    const goal5 = await page.evaluate(function () { const s = window.__configEditor.getState(), d = window.__configEditor.getDiff(); const inp = document.querySelector('input[data-table="settings"][data-index="0"][data-field="expectedAmount"]'); const side = document.querySelector('.git-table-btn[data-git-table="settings"]'); return { value: inp.value, target: document.querySelector('[data-goal-target]').textContent, settings: s.settings[0].expectedAmount, count: d.count, counts: window.__configEditor.getLogicalGroups().groups.reduce(function (o, g) { o[g.id] = g.count; return o; }, {}), valOk: window.__configEditor.getValidation().ok, uncommitted: inp.classList.contains('is-uncommitted'), sidebar: side ? side.textContent.replace(/\s+/g, ' ').trim() : null, goalMenuHidden: document.getElementById('cell-revert-menu').hidden }; });
    check(goal5.value === '5' && goal5.target === '¥500,000,000' && goal5.settings === '5' && goal5.count === 1 && goal5.counts.settings === 1 && goal5.valOk === true && goal5.uncommitted === true && goal5.sidebar && goal5.sidebar.includes('全局配置') && goal5.sidebar.includes('1'),
      '浏览器：预期金额改 5 → 目标金额实时 ¥500,000,000；diff 1（settings:1，全局配置侧栏 1 项）；校验通过 / 输入未提交高亮', JSON.stringify(goal5));
    await page.click('#btn-open-commit'); await sleep(250);
    const goalModal = await page.evaluate(function () {
      const table = document.querySelector('#commit-diff-grid table.commit-diff-table'); const tr = table ? table.querySelector('tbody tr.commit-diff-row') : null;
      const left = Array.from(document.querySelectorAll('#commit-table-list .commit-table-item')).map(function (g) { return { id: g.dataset.commitGroup, label: g.querySelector('.commit-table-name').textContent.trim(), count: g.querySelector('.commit-table-count').textContent.trim(), preview: g.classList.contains('is-preview') }; });
      const n = tr ? tr.querySelector('.commit-diff-new') : null; const o = tr ? tr.querySelector('.commit-diff-old') : null;
      return { left: left, title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent, table: table ? table.dataset.diffTable : null, headers: table ? Array.from(table.querySelectorAll('thead th.commit-diff-col')).map(function (th) { return th.dataset.field; }).join(',') : '', rows: table ? table.querySelectorAll('tbody tr.commit-diff-row').length : 0, kind: tr ? tr.dataset.diffKind : '', label: tr ? tr.querySelector('.commit-diff-rowlabel').textContent : '', cells: tr ? tr.querySelectorAll('td.commit-diff-cell').length : 0, newText: n ? n.textContent : '', oldText: o ? o.textContent : '', bound: document.getElementById('commit-diff-note').dataset.boundCount };
    });
    check(goalModal.left.length === 1 && goalModal.left[0].id === 'settings' && goalModal.left[0].label === '全局配置' && goalModal.left[0].count === '1 行 · 1 列' && goalModal.left[0].preview === true && goalModal.title === '全局配置' && goalModal.summary === '1 行 · 1 列' && goalModal.table === 'settings' && goalModal.headers === 'expectedAmount' && goalModal.rows === 1 && goalModal.kind === 'changed' && goalModal.label.includes('预期金额') && goalModal.cells === 1 && goalModal.newText === '5' && goalModal.oldText.includes('旧：1') && goalModal.bound === '0',
      '浏览器：提交弹窗 settings 预览 → 左栏「全局配置 · 1 行 · 1 列」默认预览；DT 网格 1 行 1 列 expectedAmount（修改 / 旧 1 → 新 5 / bound 0）', JSON.stringify(goalModal));
    await page.keyboard.press('Escape'); await sleep(180);
    await snap('browser-goal-setting.png');
    // 非法值：0 / -1 / 1.5 / abc(数字输入清空) / 空 → 校验失败定位 settings，目标金额 —，保存禁用
    for (const badGoal of [0, -1, 1.5, 'abc', '']) {
      await setVal(setInputSel, String(badGoal), ['input']); await sleep(220);
      const badInfo = await page.evaluate(function () { const v = window.__configEditor.getValidation(); return { ok: v.ok, errs: v.errors.map(function (e) { return e.message; }), bad: (v.bad.settings || {})[0] || {}, saveDisabled: document.getElementById('btn-save').disabled, target: document.querySelector('[data-goal-target]').textContent, valText: document.getElementById('validation-count').textContent }; });
      check(badInfo.ok === false && badInfo.bad.expectedAmount === true && badInfo.errs.some(function (m) { return m.indexOf('预期金额 expectedAmount 必须为 1–1000000 的正整数') >= 0; }) && badInfo.saveDisabled === true && badInfo.target === '—' && badInfo.valText.includes('错误'),
        '浏览器：预期金额非法值 ' + JSON.stringify(badGoal) + ' → 校验失败定位 settings[0].expectedAmount，目标金额 —，保存禁用', JSON.stringify(badInfo));
    }
    await setVal(setInputSel, '5', ['input']); await sleep(240);
    // 保存 5 → 落盘顶层 expectedAmount=5 (int)；GET 回读 5；重新载入仍 5
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty() && !document.getElementById('btn-reload').disabled); }, null, 15000);
    await sleep(220);
    const cfgGoalDisk = readJson(p.config);
    const gGoalSaved = await getData(server.url);
    check(cfgGoalDisk.expectedAmount === 5 && typeof cfgGoalDisk.expectedAmount === 'number' && Object.keys(cfgGoalDisk).join(',') === 'expectedAmount,categories,rarities,upgrades,consumables' && gGoalSaved.body.config.expectedAmount === 5 && (await stateInfo()).count === 1 && (await stateInfo()).dirty === false,
      '浏览器：全局配置保存 5 → game-config.json 顶层第一项 expectedAmount=5(number)，GET 回读 5；diff 仍 1 项未提交 / 与磁盘一致');
    const goalReloadResp = page.waitForResponse(function (res) { return res.url().indexOf('/api/data') >= 0 && res.request().method() === 'GET'; }, { timeout: 10000 });
    await page.click('#btn-reload'); await goalReloadResp; await sleep(280);
    const goalReloaded = await page.evaluate(function () { const s = window.__configEditor.getState(); return { v: s.settings[0].expectedAmount, shown: document.querySelector('input[data-table="settings"][data-index="0"][data-field="expectedAmount"]').value, target: document.querySelector('[data-goal-target]').textContent, diff: window.__configEditor.getDiff().count, dirty: window.__configEditor.isDirty(), valOk: window.__configEditor.getValidation().ok }; });
    check(goalReloaded.v === 5 && goalReloaded.shown === '5' && goalReloaded.target === '¥500,000,000' && goalReloaded.diff === 1 && goalReloaded.dirty === false && goalReloaded.valOk === true,
      '浏览器：保存 5 后重新载入 → 全局配置仍 5 / 目标 ¥500,000,000 / diff 1（相对 HEAD 基线 1）/ 校验通过', JSON.stringify(goalReloaded));
    // 改回 1 保存 → 恢复 baseline 磁盘（保持后续流程基线一致）
    await setVal(setInputSel, '1', ['input']); await sleep(220);
    check((await stateInfo()).count === 0 && (await evalText('[data-goal-target]')) === '¥100,000,000' && (await evalText('#toast')) !== undefined, '浏览器：预期金额改回 1 → 目标金额 ¥100,000,000，diff 0（相对 HEAD 基线）');
    await page.click('#btn-save'); await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty() && !document.getElementById('btn-reload').disabled); }, null, 15000); await sleep(200);
    check(readJson(p.config).expectedAmount === 1 && (await stateInfo()).count === 0 && (await stateInfo()).dirty === false && (await stateInfo()).valOk === true, '浏览器：预期金额改回 1 并保存 → 磁盘 expectedAmount=1 / diff 0 / 与磁盘一致 / 校验通过（全局配置页收尾回基线）');
    // 单格回退 settings.expectedAmount
    await setVal(setInputSel, '5', ['input']); await sleep(240);
    await page.click(setInputSel, { button: 'right' }); await sleep(180);
    const goalCellMenu = await page.evaluate(function () { const m = document.getElementById('cell-revert-menu'); return { hidden: m.hidden, target: document.getElementById('cell-revert-target').textContent, btn: document.getElementById('ctx-cell-revert').textContent, enHidden: document.getElementById('en-context-menu').hidden }; });
    check(goalCellMenu.hidden === false && goalCellMenu.enHidden === true && goalCellMenu.btn === '↩ 一键回退该单元格到 HEAD' && goalCellMenu.target.includes('预期金额') && goalCellMenu.target.includes('预期金额（亿）') && goalCellMenu.target.includes('旧：1') && goalCellMenu.target.includes('当前：5'),
      '浏览器：已改预期金额输入右键 → 通用 #cell-revert-menu「一键回退该单元格到 HEAD」+ 预期金额 / 预期金额（亿）/ 旧：1 → 当前：5', JSON.stringify(goalCellMenu));
    await page.click('#ctx-cell-revert'); await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000); await sleep(160);
    check((await page.$eval(setInputSel, function (el) { return el.value; })) === '1' && (await evalText('[data-goal-target]')) === '¥100,000,000' && (await evalText('#toast')).includes('已回退「预期金额（亿）」到 HEAD') && (await stateInfo()).valOk === true,
      '浏览器：单格回退 expectedAmount → 输入 5→1、目标金额回 ¥100,000,000、diff 0、校验通过、toast 已回退「预期金额（亿）」');
    // 整表回退 settings
    await setVal(setInputSel, '5', ['input']); await sleep(240);
    await page.click('.git-table-btn[data-git-table="settings"]', { button: 'right' }); await sleep(180);
    const goalTableMenu = await page.evaluate(function () { const m = document.getElementById('git-table-context-menu'); return { hidden: m.hidden, target: document.getElementById('git-table-revert-target').textContent, btn: document.getElementById('ctx-git-table-revert').textContent }; });
    check(goalTableMenu.hidden === false && goalTableMenu.target.includes('全局配置 · 1 项变更') && goalTableMenu.btn.includes('一键回退「全局配置」到 HEAD'), '浏览器：侧栏全局配置右键 → 菜单「全局配置 · 1 项变更」/「↩ 一键回退『全局配置』到 HEAD」', JSON.stringify(goalTableMenu));
    await page.click('#ctx-git-table-revert'); await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000); await sleep(160);
    check((await page.$eval(setInputSel, function (el) { return el.value; })) === '1' && (await evalText('[data-goal-target]')) === '¥100,000,000' && (await evalText('#toast')).includes('已回退 全局配置 的 1 项更改到 HEAD') && (await stateInfo()).valOk === true && (await sidebarTables()).length === 0,
      '浏览器：整表回退 settings → 预期金额 1 / 目标 ¥100,000,000 / toast 已回退 全局配置 的 1 项更改到 HEAD / diff 0 / 侧栏清空');
    await clickTab('items', 48);

    // ===================== 本地化页：只显示 158 通用词条 / 筛选 / 绑定词隐藏 =====================
    await clickTab('localization', 158);
    const locRows = async function () { return page.$$eval('#table-host tr[data-loc-row]', function (els) { return els.length; }); };
    const rk0 = await page.$$eval('#table-host input.loc-key-input', function (els) { return els.map(function (e) { return e.value; }); });
    check(rk0.length === 158 && (await locRows()) === 158 && (await count('#table-host .sync-btn')) === 158, '浏览器：本地化页只渲染 158 行通用词条（绑定词条不渲染，不是置灰）');
    check(rk0.indexOf('开始游戏') >= 0 && rk0.indexOf('复古游戏卡带') < 0 && rk0.indexOf('巨型钛金爪') < 0 && rk0.indexOf(FEVER_KEY) < 0 && rk0.indexOf('潮流手办') < 0 && rk0.indexOf('怀旧潮玩') < 0, '浏览器：本地化页显示 开始游戏 等通用词，不显示名称/描述绑定词与已迁出的类别词');
    check((await evalText('#table-hint')).includes('158') && (await evalText('#table-hint')).includes('112') && (await evalText('#table-hint')).includes('类别') && (await evalText('#table-hint')).includes('已隐藏') && (await evalText('#loc-filter-count')).includes('158 / 158') && (await evalText('#loc-filter-count')).includes('表内已隐藏 112'), '浏览器：本地化页说明 / 筛选计数 158 通用、112 名称/描述隐藏；类别只在类别表');
    await setVal('#loc-filter', '开始游戏', ['input']);
    check((await locRows()) === 1 && (await evalText('#loc-filter-count')).includes('1 / 158'), '浏览器：筛选「开始游戏」→ 1 条通用词条');
    await setVal('#loc-filter', '复古游戏卡带', ['input']);
    check((await locRows()) === 0 && (await evalText('#table-host .loc-empty-row')).includes('已隐藏') && (await evalText('#loc-filter-count')).includes('0 / 158'), '浏览器：按绑定词「复古游戏卡带」筛选 → 0 条 + 空状态说明表内词条已隐藏');
    await setVal('#loc-filter', '', ['input']);
    check((await locRows()) === 158, '浏览器：清空筛选恢复 158 条通用词条');
    await snap('browser-localization.png');

    // ===================== 类别表：50 条 / 唯一本地化入口 / 使用件数 / 删除未使用 =====================
    await clickTab('categories', 50);
    const catHeads = await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); });
    check(catHeads.length === 6 && catHeads[1].includes('id（只读）') && catHeads[2].includes('中文名 zh') && catHeads[3].includes('English name en') && catHeads[4].includes('使用件数') && catHeads[5] === '操作', '浏览器：类别表 6 列：# / id（只读）/ 中文名 zh / English name en / 使用件数（只读）/ 操作', JSON.stringify(catHeads));
    check((await count('#table-host tbody tr')) === 50 && (await evalText('#btn-add-category')).includes('新增类别'), '浏览器：类别表渲染 50 行，工具区有「＋ 新增类别」');
    check((await page.$eval('[data-table="categories"][data-index="0"][data-field="id"]', function (el) { return el.readOnly && el.value; })) === 'cat_001' && (await page.$eval('[data-table="categories"][data-index="49"][data-field="id"]', function (el) { return el.readOnly && el.value; })) === 'cat_050', '浏览器：既有类别 id cat_001..cat_050 只读');
    check((await page.$eval('[data-table="categories"][data-index="2"][data-field="zh"]', function (el) { return el.value; })) === '潮流手办' && (await page.$eval('[data-table="categories"][data-index="2"][data-field="en"]', function (el) { return el.value; })) === 'Designer Toys', '浏览器：类别表 zh/en 在类别表直接编辑（潮流手办 / Designer Toys）');
    const usageUi = await page.$$eval('[data-category-usage]', function (els) { return els.map(function (e) { return e.textContent; }); });
    check(usageUi.length === 50 && usageUi[0] === '1' && usageUi[2] === '2' && usageUi[12] === '0' && usageUi[24] === '0' && usageUi[49] === '0', '浏览器：使用件数只读：cat_001=1、cat_003=2、cat_013/025/050=0');
    check((await count('[data-action="delete-category"]:disabled')) === 47 && (await page.$eval('[data-action="delete-category"][data-index="0"]', function (el) { return el.disabled && el.title.includes('仍被 1 件物品使用，不能删除'); })) && (await page.$eval('[data-action="delete-category"][data-index="12"]', function (el) { return !el.disabled; })), '浏览器：使用中的 47 个类别删除按钮禁用并提示「仍被 N 件物品使用，不能删除」；未使用的 3 个可删');
    check((await evalText('#table-hint')).includes('类别本地化') && (await evalText('#table-hint')).includes('唯一入口') && (await evalText('#table-footnote')).includes('categoryId') && (await evalText('#table-hint')).includes('仍被 N 件物品使用，不能删除'), '浏览器：类别表说明强调类别本地化唯一入口 / 物品表直接选它 / 使用中不可删 / zh 唯一');
    await snap('browser-category-table.png');

    // ===================== v0.2.13：类别表 English 列统一 .en-cell（↻ / #en-context-menu：同步记忆 → AI 未命中） =====================
    const catEnCells = await page.$$eval('#table-host .en-cell[data-en-table="categories"]', function (els) { return els.map(function (e) { return { index: e.dataset.enIndex, field: e.dataset.enField, sync: e.dataset.enSync }; }); });
    check(catEnCells.length === 50 && catEnCells.every(function (c, i) { return c.index === String(i) && c.field === 'en' && c.sync === '1'; }) && (await count('#table-host [data-action="sync-en"][data-sync-table="categories"][data-sync-field="en"]')) === 50 &&
      (await count('#table-host .en-cell[data-en-table="categories"] input[data-table="categories"][data-index="0"][data-field="en"]')) === 1 && (await count('#table-host [data-table="categories"][data-field="zh"]')) === 50,
      '浏览器：类别表 English 列全部改为 .en-cell 包装（50 个 data-en-table=categories / 50 个可见 ↻ 同步按钮；zh/id 不包 en-cell）');
    const catSyncBtn0 = await page.$eval('[data-action="sync-en"][data-sync-table="categories"][data-sync-index="0"][data-sync-field="en"]', function (el) { return { text: el.textContent.trim(), title: el.title, aria: el.getAttribute('aria-label') }; });
    check(catSyncBtn0.text === '↻' && catSyncBtn0.title === '按中文同步英文' && catSyncBtn0.aria === '按中文同步英文', '浏览器：类别 en ↻ 按钮文案/title/aria=按中文同步英文', JSON.stringify(catSyncBtn0));
    const catEnSel0 = 'input[data-table="categories"][data-index="0"][data-field="en"]';
    await page.click(catEnSel0, { button: 'right' }); await sleep(180);
    const catEnMenu0 = await page.evaluate(function () { const m = document.getElementById('en-context-menu'); return { hidden: m.hidden, syncHidden: document.getElementById('ctx-sync-en').hidden, syncText: document.getElementById('ctx-sync-en').textContent, revertHidden: document.getElementById('ctx-en-revert').hidden, revertText: document.getElementById('ctx-en-revert').textContent, cellHidden: document.getElementById('cell-revert-menu').hidden, rowHidden: document.getElementById('row-context-menu').hidden }; });
    check(catEnMenu0.hidden === false && catEnMenu0.syncHidden === false && catEnMenu0.syncText.includes('按中文同步英文') && catEnMenu0.syncText.includes('记忆 / deepseek-flash') && catEnMenu0.revertHidden === true && catEnMenu0.cellHidden === true && catEnMenu0.rowHidden === true,
      '浏览器：类别 en 未改右键 → 打开统一 #en-context-menu；同步项在、回退项隐藏；不弹通用 #cell-revert-menu', JSON.stringify(catEnMenu0));
    await page.keyboard.press('Escape'); await sleep(120);
    await setVal(catEnSel0, 'Old Toys', ['input']); await sleep(260);
    const catEnChangedInfo = await page.evaluate(function () { const s = window.__configEditor.getState(), d = window.__configEditor.getDiff(); return { en: s.categories[0].en, locLen: s.loc.length, count: d.count, fields: d.items.filter(function (x) { return x.table === 'categories'; }).map(function (x) { return x.field; }), valOk: window.__configEditor.getValidation().ok, dirty: window.__configEditor.isDirty() }; });
    check(catEnChangedInfo.en === 'Old Toys' && catEnChangedInfo.locLen === 270 && catEnChangedInfo.count === 1 && catEnChangedInfo.fields.join(',') === 'en' && catEnChangedInfo.valOk === true && catEnChangedInfo.dirty === true,
      '浏览器：类别 en 改 Old Toys → 仅 categories.en 1 项 diff，loc 仍 270（不产生类别 loc 词条）', JSON.stringify(catEnChangedInfo));
    await page.click(catEnSel0, { button: 'right' }); await sleep(180);
    const catEnMenu1 = await page.evaluate(function () { const m = document.getElementById('en-context-menu'); return { hidden: m.hidden, syncHidden: document.getElementById('ctx-sync-en').hidden, syncText: document.getElementById('ctx-sync-en').textContent, revertHidden: document.getElementById('ctx-en-revert').hidden, revertText: document.getElementById('ctx-en-revert').textContent, cellHidden: document.getElementById('cell-revert-menu').hidden }; });
    check(catEnMenu1.hidden === false && catEnMenu1.syncHidden === false && catEnMenu1.syncText.includes('记忆 / deepseek-flash') && catEnMenu1.revertHidden === false && catEnMenu1.revertText === '↩ 一键回退该单元格到 HEAD' && catEnMenu1.cellHidden === true,
      '浏览器：类别 en 已改 Old Toys 右键 → 统一 #en-context-menu 同时显示同步项与「↩ 一键回退该单元格到 HEAD」回退项（不弹通用菜单）', JSON.stringify(catEnMenu1));
    await snap('browser-category-en-sync-menu.png');
    await page.keyboard.press('Escape'); await sleep(120);
    // 翻译记忆命中：↻ 按钮按中文 怀旧潮玩 → Retro Toys，只写 row.en；diff 回 0，loc 条目数不变
    await page.click('[data-action="sync-en"][data-sync-table="categories"][data-sync-index="0"][data-sync-field="en"]');
    await waitFn(function () { var t = document.getElementById('toast').textContent; var s = window.__configEditor.getState(); return t.indexOf('已按翻译记忆同步英文：Retro Toys') >= 0 && s.categories[0].en === 'Retro Toys'; }, null, 5000);
    const catSyncHit = await page.evaluate(function () { const s = window.__configEditor.getState(), d = window.__configEditor.getDiff(); return { en: s.categories[0].en, shown: document.querySelector('input[data-table="categories"][data-index="0"][data-field="en"]').value, locLen: s.loc.length, count: d.count, dirty: window.__configEditor.isDirty(), toast: document.getElementById('toast').textContent, freshEntry: window.ConfigCore.getEntryByKey(s, '怀旧潮玩') }; });
    check(catSyncHit.en === 'Retro Toys' && catSyncHit.shown === 'Retro Toys' && catSyncHit.locLen === 270 && catSyncHit.count === 0 && catSyncHit.dirty === false && catSyncHit.toast.includes('已按翻译记忆同步英文：Retro Toys') && !catSyncHit.freshEntry,
      '浏览器：类别 en 翻译记忆同步成功（怀旧潮玩→Retro Toys）→ 写 row.en / 输入回显 / diff 归 0 / dirty false；loc 仍 270 且无对应 loc 条目', JSON.stringify(catSyncHit));
    check((await count('#table-host .en-cell[data-en-table="categories"]')) === 50 && (await count('#table-host [data-action="sync-en"][data-sync-table="categories"]')) === 50, '浏览器：类别 en 同步后重渲染 → 仍 50 个 .en-cell / 50 个 ↻ 按钮');
    await page.click(catEnSel0, { button: 'right' }); await sleep(160);
    check((await page.$eval('#ctx-en-revert', function (el) { return el.hidden; })) === true && (await page.$eval('#ctx-sync-en', function (el) { return el.hidden; })) === false, '浏览器：类别 en 同步回基线后右键 → 同步项仍在 / 回退项隐藏');
    await page.keyboard.press('Escape'); await sleep(100);
    // 未命中记忆：改未使用类别 cat_013 的 zh → 点 ↻ 调 deepseek-flash（mock 延迟），busy 状态 → 回写 category.en（不写 loc）
    const aiZhOld = await page.$eval('[data-table="categories"][data-index="12"][data-field="zh"]', function (el) { return el.value; });
    const aiEnOld = await page.$eval('input[data-table="categories"][data-index="12"][data-field="en"]', function (el) { return el.value; });
    await setVal('[data-table="categories"][data-index="12"][data-field="zh"]', 'AI同步类别测试', ['change']); await sleep(280);
    await installFetchDelay('/api/ai/translate', 700);
    await page.click('[data-action="sync-en"][data-sync-table="categories"][data-sync-index="12"][data-sync-field="en"]');
    await sleep(150);
    const catAiBusy = await page.evaluate(function () { const b = document.querySelector('[data-action="sync-en"][data-sync-table="categories"][data-sync-index="12"][data-sync-field="en"]'); const s = window.__configEditor.getState(); return { text: b.textContent.trim(), disabled: b.disabled, busy: b.classList.contains('is-busy'), aria: b.getAttribute('aria-busy'), en: s.categories[12].en, locLen: s.loc.length }; });
    check(catAiBusy.text === '翻译中…' && catAiBusy.disabled === true && catAiBusy.busy === true && catAiBusy.aria === 'true' && catAiBusy.en === aiEnOld && catAiBusy.locLen === 270,
      '浏览器：类别 en 记忆未命中 → 调 deepseek-flash 期间 ↻ 禁用「翻译中…」/ is-busy / aria-busy=true；类别 en 原值、loc 270 未变', JSON.stringify(catAiBusy));
    await waitFn(function () { return document.getElementById('toast').textContent.indexOf('deepseek-flash 翻译完成：[EN] AI同步类别测试') >= 0; }, null, 10000);
    await restoreFetch(); await sleep(200);
    const catAiDone = await page.evaluate(function () { const s = window.__configEditor.getState(), d = window.__configEditor.getDiff(), b = document.querySelector('[data-action="sync-en"][data-sync-table="categories"][data-sync-index="12"][data-sync-field="en"]'); const c = {}; d.items.forEach(function (x) { if (x.table === 'categories') c[x.field] = (c[x.field] || 0) + 1; }); return { en: s.categories[12].en, shown: document.querySelector('input[data-table="categories"][data-index="12"][data-field="en"]').value, zh: s.categories[12].zh, locLen: s.loc.length, count: d.count, catFields: c, valOk: window.__configEditor.getValidation().ok, toast: document.getElementById('toast').textContent, buttonText: b.textContent.trim(), buttonDisabled: b.disabled, buttonBusy: b.classList.contains('is-busy'), entry: window.ConfigCore.getEntryByKey(s, '[EN] AI同步类别测试') }; });
    check(catAiDone.en === '[EN] AI同步类别测试' && catAiDone.shown === '[EN] AI同步类别测试' && catAiDone.zh === 'AI同步类别测试' && catAiDone.locLen === 270 && catAiDone.count === 2 && catAiDone.catFields.zh === 1 && catAiDone.catFields.en === 1 && catAiDone.valOk === true && catAiDone.buttonText === '↻' && catAiDone.buttonDisabled === false && catAiDone.buttonBusy === false && !catAiDone.entry,
      '浏览器：类别 en AI 翻译成功 → 写当前类别 row.en=[EN] AI同步类别测试（经 id 查回、不写 loc）；diff 2（zh+en）/ loc 270 / 校验通过 / 按钮恢复 ↻ 可用；无对应 loc 条目', JSON.stringify(catAiDone));
    // 修改后的类别 en 右键回退到 HEAD（类别 zh 修改保留）：统一 #en-context-menu 的回退项
    await page.$eval('input[data-table="categories"][data-index="12"][data-field="en"]', function (el) { el.scrollIntoView({ block: 'center', inline: 'center' }); }); await sleep(240);
    await page.click('input[data-table="categories"][data-index="12"][data-field="en"]', { button: 'right' }); await sleep(180);
    const catAiMenu = await page.evaluate(function () { const m = document.getElementById('en-context-menu'); return { hidden: m.hidden, syncHidden: document.getElementById('ctx-sync-en').hidden, revertHidden: document.getElementById('ctx-en-revert').hidden, revertText: document.getElementById('ctx-en-revert').textContent, cellHidden: document.getElementById('cell-revert-menu').hidden }; });
    check(catAiMenu.hidden === false && catAiMenu.syncHidden === false && catAiMenu.revertHidden === false && catAiMenu.revertText === '↩ 一键回退该单元格到 HEAD' && catAiMenu.cellHidden === true,
      '浏览器：AI 同步修改后的类别 en 右键 → 统一 #en-context-menu 同步项 + 回退项都在', JSON.stringify(catAiMenu));
    await page.click('#ctx-en-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 1; }, null, 5000); await sleep(180);
    const catAiReverted = await page.evaluate(function () { const s = window.__configEditor.getState(), d = window.__configEditor.getDiff(); return { en: s.categories[12].en, zh: s.categories[12].zh, locLen: s.loc.length, count: d.count, field: d.items[0] && d.items[0].field, toast: document.getElementById('toast').textContent, valOk: window.__configEditor.getValidation().ok }; });
    check(catAiReverted.en === aiEnOld && catAiReverted.zh === 'AI同步类别测试' && catAiReverted.locLen === 270 && catAiReverted.count === 1 && catAiReverted.field === 'zh' && catAiReverted.toast.includes('已回退「English name en」到 HEAD') && catAiReverted.valOk === true,
      '浏览器：类别 en 右键回退 → 恢复 HEAD 英文（旧 en 值），类别 zh 修改与 diff 1（zh）保留，loc 270 未变；toast 已回退 English name en', JSON.stringify(catAiReverted));
    const dlgCat13 = await reloadClean();
    check(dlgCat13 === 1 && (await stateInfo()).count === 0 && (await stateInfo()).valOk === true, '浏览器：放弃类别 zh/AI 测试修改并重新载入 → 类别表恢复干净基线（diff 0 / 校验通过）');

    // ===================== 星级表基础（保留旧功能） =====================
    await clickTab('rarities', 4);
    const rarityHeads = await page.$$eval('#table-host thead th', function (ths) { return ths.map(function (t) { return t.textContent.trim(); }); });
    check(rarityHeads.length === 8 && rarityHeads.indexOf('基础星级概率') >= 0 && rarityHeads.indexOf('件数') >= 0 && rarityHeads.some(function (h) { return h.includes('accent'); }) && rarityHeads.some(function (h) { return h.includes('baseWeight'); }) && rarityHeads.some(function (h) { return h.includes('priceWeightExponent'); }), '浏览器：星级表 8 列（# / rarity / accent / sub / baseWeight / priceWeightExponent / 基础星级概率 / 件数）');
    const starProbTexts0 = await page.$$eval('[data-rarity-prob]', function (els) { return els.map(function (e) { return e.textContent; }); });
    const starCountTexts0 = await page.$$eval('[data-rarity-count]', function (els) { return els.map(function (e) { return e.textContent; }); });
    check(starProbTexts0.join(' ') === '64.000% 25.000% 9.000% 2.000%' && starCountTexts0.join(',') === '12,12,12,12', '浏览器：星级表基础概率 64/25/9/2%、件数均为 12');
    check((await page.$$eval('[data-table="rarities"][data-field="rarity"]', function (els) { return els.every(function (e) { return e.readOnly; }); })) === true, '浏览器：星级表 rarity 只读');
    await snap('browser-rarity-table.png');

    // ===================== 翻译记忆命中（强化 nameEn，不修改值） =====================
    await clickTab('upgrades', 6);
    check((await evalText('#table-hint')).includes('本地化唯一入口') && (await count('#table-host .sync-btn')) === 12, '浏览器：强化表说明强调本地化唯一入口；12 个英文同步按钮');
    await page.click('[data-action="sync-en"][data-sync-table="upgrades"][data-sync-index="0"][data-sync-field="nameEn"]');
    await sleep(320);
    check((await evalText('#toast')).includes('已按翻译记忆同步英文：Giant Titanium Claw') && (await page.$eval('[data-table="upgrades"][data-index="0"][data-field="nameEn"]', function (el) { return el.value; })) === 'Giant Titanium Claw', '浏览器：翻译记忆命中 → 同旧行为（按中文同步 Giant Titanium Claw，toast 说明翻译记忆）');
    check((await stateInfo()).dirty === false, '浏览器：记忆命中且值相同 → 未产生未保存修改');

    // ===================== 未命中：deepseek-flash 翻译（等待状态 / 成功 / 失败保留原值） =====================
    await clickTab('items', 48);
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '星尘游园纪念币', ['change']);
    await setVal('[data-table="items"][data-index="0"][data-field="nameEn"]', '', ['input']);
    await installFetchDelay('/api/ai/translate', 700);
    await page.click('[data-action="sync-en"][data-sync-table="items"][data-sync-index="0"][data-sync-field="nameEn"]');
    await sleep(140);
    const busyTr = await page.$eval('[data-action="sync-en"][data-sync-table="items"][data-sync-index="0"][data-sync-field="nameEn"]', function (el) { return { disabled: el.disabled, text: el.textContent.trim(), busy: el.classList.contains('is-busy') }; });
    check(busyTr.disabled === true && busyTr.text.includes('翻译中') && busyTr.busy === true, '浏览器：翻译记忆未命中 → 请求 /api/ai/translate 期间按钮禁用并显示「翻译中…」（避免重复点击）', JSON.stringify(busyTr));
    await waitFn(function () { var b = document.querySelector('[data-action="sync-en"][data-sync-table="items"][data-sync-index="0"][data-sync-field="nameEn"]'); return b && !b.classList.contains('is-busy') && b.textContent.trim() === '↻'; }, null, 10000);
    await restoreFetch();
    const trInfo = await page.evaluate(function () {
      const s = window.__configEditor.getState();
      const e = window.ConfigCore.getEntryByKey(s, '复古游戏卡带');
      return { en: e.en, shown: document.querySelector('[data-table="items"][data-index="0"][data-field="nameEn"]').value, toast: document.getElementById('toast').textContent, ok: window.__configEditor.getValidation().ok, dirty: window.__configEditor.isDirty(), count: window.__configEditor.getDiff().count };
    });
    check(trInfo.en === '[EN] 星尘游园纪念币' && trInfo.shown === trInfo.en && trInfo.toast.includes('deepseek-flash 翻译完成') && trInfo.ok === true && trInfo.dirty === true, '浏览器：未命中 → deepseek-flash（mock）翻译写入绑定 key 的 localization.en 并联动该格；toast「deepseek-flash 翻译完成」；标未保存', JSON.stringify(trInfo));
    await snap('browser-ai-translate.png');
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '翻译失败测试__AI_FAIL__', ['change']);
    const enBeforeFail = await page.$eval('[data-table="items"][data-index="0"][data-field="nameEn"]', function (el) { return el.value; });
    await page.click('[data-action="sync-en"][data-sync-table="items"][data-sync-index="0"][data-sync-field="nameEn"]');
    await waitFn(function () { return document.getElementById('toast').textContent.indexOf('deepseek-flash 翻译失败') >= 0; }, null, 10000);
    const trFail = await page.evaluate(function () {
      const s = window.__configEditor.getState();
      return { en: window.ConfigCore.getEntryByKey(s, '复古游戏卡带').en, shown: document.querySelector('[data-table="items"][data-index="0"][data-field="nameEn"]').value, toast: document.getElementById('toast').textContent, ok: window.__configEditor.getValidation().ok };
    });
    check(trFail.en === enBeforeFail && trFail.shown === enBeforeFail && trFail.toast.includes('未修改，可手动填写') && trFail.ok === true, '浏览器：deepseek-flash 翻译失败 → toast「deepseek-flash 翻译失败：…（未修改，可手动填写）」，保留原英文，不破坏校验', JSON.stringify(trFail));
    check((await evalText('#toast')).indexOf('未找到该中文对应的英文，请手动填写') < 0, '浏览器：失败提示不再以「未找到…手动填写」作为唯一结果');

    // 恢复干净状态 → 共享类别编辑（中文联动两行 / 同一 key）→ 重载
    let dlg = await reloadClean();
    check(dlg === 1 && (await evalText('#validation-count')) === '通过' && (await stateInfo()).count === 0, '浏览器：有未保存修改时重新载入 → 确认框 → 清理回到与 HEAD 一致');
    // ===================== 类别下拉换类别 / 类别表编辑 / 新增 / 删除 / 重复校验 =====================
    await clickTab('items', 48);
    const catSel = 'select[data-table="items"][data-index="0"][data-field="categoryId"]';
    check((await page.$eval(catSel, function (el) { return el.options.length; })) === 50 && (await page.$eval(catSel, function (el) { return el.options[0].value + '|' + el.options[0].textContent; })) === 'cat_001|怀旧潮玩 · Retro Toys', '浏览器：i301 类别下拉 50 个选项来自类别表（按类别表顺序，显示 zh · English）');
    await page.focus(catSel);
    await snap('browser-category-dropdown.png');
    await page.select(catSel, 'cat_002');
    await sleep(320);
    const swapInfo = await page.evaluate(function () { const s = window.__configEditor.getState(); const d = window.__configEditor.getDiff(); const sel = document.querySelector('select[data-table="items"][data-index="0"][data-field="categoryId"]'); return { catId: s.items[0].categoryId, catText: window.ConfigCore.buildPayload(s).catalog.items[0].category, loc: s.loc.length, count: d.count, itemCounts: d.items.filter(function (x) { return x.table === 'items'; }).map(function (x) { return x.field; }), sel: sel.value, cls: sel.classList.contains('is-uncommitted'), catDiff: d.items.filter(function (x) { return x.table === 'categories'; }).length, catUsage2: window.ConfigCore.categoryUsage(s)['cat_002'], catUsage1: window.ConfigCore.categoryUsage(s)['cat_001'] || 0, valOk: window.__configEditor.getValidation().ok }; });
    check(swapInfo.catId === 'cat_002' && swapInfo.catText === '工艺摆件' && swapInfo.loc === 270 && swapInfo.count === 1 && swapInfo.itemCounts.join(',') === 'categoryId' && swapInfo.sel === 'cat_002' && swapInfo.cls === true && swapInfo.catDiff === 0 && swapInfo.catUsage2 === 2 && swapInfo.catUsage1 === 0 && swapInfo.valOk === true,
      '浏览器：i301 下拉换类别 cat_001→cat_002 → payload category=工艺摆件；diff 仅 items.categoryId 1 项（categories 0）；loc 仍 270 无类别词条；高亮/校验/使用件数更新', JSON.stringify(swapInfo));
    dlg = await reloadClean();
    check(dlg === 1 && (await stateInfo()).count === 0, '浏览器：下拉换类别后重新载入 → 丢弃未保存修改恢复干净基线');
    await clickTab('categories', 50);
    await setVal('[data-table="categories"][data-index="2"][data-field="zh"]', '潮流手办·改', ['change']);
    await sleep(280);
    const catZhInfo = await page.evaluate(function () { const s = window.__configEditor.getState(); const p = window.ConfigCore.buildPayload(s); const d = window.__configEditor.getDiff(); const g = window.__configEditor.getLogicalGroups().groups; const c = {}; g.forEach(function (x) { c[x.id] = x.count; }); return { count: d.count, counts: c, i303: p.catalog.items[2].category, i404: p.catalog.items[13].category, other: p.catalog.items[0].category, zh: s.categories[2].zh, loc: s.loc.length }; });
    check(catZhInfo.count === 1 && catZhInfo.counts.categories === 1 && catZhInfo.counts.items === 0 && catZhInfo.i303 === '潮流手办·改' && catZhInfo.i404 === '潮流手办·改' && catZhInfo.other === '怀旧潮玩' && catZhInfo.zh === '潮流手办·改' && catZhInfo.loc === 270,
      '浏览器：类别表改 cat_003 zh 潮流手办·改 → 仅 categories 1 项（items 0，不重复计）；i303/i404 派生 category 同步变化，i301 不变', JSON.stringify(catZhInfo));
    await setVal('[data-table="categories"][data-index="2"][data-field="en"]', 'Trendy Figures', ['input']);
    await setVal('[data-table="categories"][data-index="2"][data-field="zh"]', '潮流手办', ['change']);
    await sleep(260);
    check((await stateInfo()).count === 1 && (await stateInfo()).counts.categories === 1 && (await page.$eval('[data-table="categories"][data-index="2"][data-field="en"]', function (el) { return el.value; })) === 'Trendy Figures', '浏览器：类别表改 en 单独 → categories diff 1（en）；en 输入显示新值');
    await setVal('[data-table="categories"][data-index="2"][data-field="en"]', 'Designer Toys', ['input']);
    await sleep(260);
    check((await stateInfo()).count === 0 && (await stateInfo()).dirty === false, '浏览器：类别 zh/en 改回基线 → diff 0 / 与磁盘一致（类别表编辑可逆）');
    // 新增类别 cat_051 → 使用 → 使用中不可删 → 未使用可删 → 重复 zh 校验
    await page.click('#btn-add-category'); await sleep(280);
    let addCatInfo = await page.evaluate(function () { const s = window.__configEditor.getState(); const d = window.__configEditor.getDiff(); return { len: s.categories.length, last: s.categories[50], loc: s.loc.length, count: d.count, cats: d.items.filter(function (x) { return x.table === 'categories'; }).length, val: window.__configEditor.getValidation().ok }; });
    check(addCatInfo.len === 51 && addCatInfo.last.id === 'cat_051' && addCatInfo.last.zh === '新类别 1' && addCatInfo.last.en === 'New Category 1' && addCatInfo.loc === 270 && addCatInfo.count === 2 && addCatInfo.cats === 2 && addCatInfo.val === true,
      '浏览器：＋ 新增类别 → cat_051 / 新类别 1 / New Category 1；只增类别（categories diff 2，items 0，loc 仍 270）', JSON.stringify(addCatInfo));
    await clickTab('items', 48);
    await page.select(catSel, 'cat_051'); await sleep(300);
    const useNewCat = await page.evaluate(function () { const s = window.__configEditor.getState(); const d = window.__configEditor.getDiff(); const c = {}; d.items.forEach(function (x) { if (x.table === 'items' && x.field === 'categoryId') c.value = x.newValue; }); return { cat: s.items[0].categoryId, payload: window.ConfigCore.buildPayload(s).catalog.items[0].category, val: window.__configEditor.getValidation().ok, count: d.count, newValue: c.value, loc: s.loc.length }; });
    check(useNewCat.cat === 'cat_051' && useNewCat.payload === '新类别 1' && useNewCat.val === true && useNewCat.count === 3 && useNewCat.newValue === 'cat_051' && useNewCat.loc === 270,
      '浏览器：i301 下拉选择新增类别 cat_051 → 校验通过，diff 3（categories 2 + items.categoryId 1），loc 仍 270');
    await clickTab('categories', 51);
    check((await page.$eval('[data-action="delete-category"][data-index="50"]', function (el) { return el.disabled; })) === true && (await page.$eval('[data-action="delete-category"][data-index="50"]', function (el) { return el.title; })) === '仍被 1 件物品使用，不能删除' && (await page.$eval('[data-category-usage="50"]', function (el) { return el.textContent; })) === '1', '浏览器：新增类别被 i301 使用后 → 使用件数 1，删除按钮禁用 title「仍被 1 件物品使用，不能删除」');
    dlg = await reloadClean();
    check(dlg === 1 && (await stateInfo()).count === 0, '浏览器：引用新增类别后放弃重载 → 恢复 50 类别基线');
    await clickTab('categories', 50);
    await page.click('#btn-add-category'); await sleep(280);
    await page.click('[data-action="delete-category"][data-index="50"]'); await sleep(280);
    check((await count('[data-category-row]')) === 50 && (await stateInfo()).count === 0 && (await evalText('#toast')).includes('已删除未使用类别：cat_051'), '浏览器：新增 cat_051 未使用 → 点删除成功，回到 50 类别 / diff 0 / toast 说明');
    await page.click('#btn-add-category'); await sleep(260);
    await setVal('[data-table="categories"][data-index="50"][data-field="zh"]', '怀旧潮玩', ['change']);
    await sleep(300);
    const dupInfo = await page.evaluate(function () { const v = window.__configEditor.getValidation(); return { ok: v.ok, errs: v.errors.map(function (e) { return e.message; }), saveDisabled: document.getElementById('btn-save').disabled, valText: document.getElementById('validation-count').textContent, bad: (v.bad.categories || {})[50] || {} }; });
    check(dupInfo.ok === false && dupInfo.errs.some(function (m) { return m.includes('类别中文重复') || m.includes('中文文本重复'); }) && dupInfo.saveDisabled === true && dupInfo.valText.includes('项错误') && dupInfo.bad.zh === true,
      '浏览器：新增类别 zh 改成已有「怀旧潮玩」→ 校验失败定位 categories[50].zh（类别中文重复），保存禁用', JSON.stringify(dupInfo).slice(0, 400));
    await setVal('[data-table="categories"][data-index="50"][data-field="en"]', '', ['input']);
    await sleep(240);
    const emptyEnInfo = await page.evaluate(function () { const v = window.__configEditor.getValidation(); return { ok: v.ok, errs: v.errors.map(function (e) { return e.message; }), bad: (v.bad.categories || {})[50] || {} }; });
    check(emptyEnInfo.ok === false && emptyEnInfo.errs.some(function (m) { return m.includes('English name en 不能为空'); }) && emptyEnInfo.bad.en === true, '浏览器：新增类别 en 清空 → 校验失败定位 categories[50].en');
    dlg = await reloadClean();
    check(dlg === 1 && (await stateInfo()).count === 0 && (await count('[data-category-row]')) === 50, '浏览器：放弃重复/空值编辑重载 → 类别回 50 / diff 0');
    await clickTab('items', 48);

    // ===================== 主编辑流程：物品 / 强化 / 星级 / 通用词条 + DS 生成图标 =====================
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '复古游戏卡带·改', ['change']);
    await sleep(220);
    await setVal('[data-table="items"][data-index="0"][data-field="nameEn"]', 'Retro Game Cartridge Custom', ['input']);
    const longDesc = '这是一段用于验证提交弹窗长文本截断与 title 全量的描述，'.repeat(5) + '星尘闪烁。';
    check(longDesc.length > 120, '测试前置：长描述 > 120 字符（' + longDesc.length + '）');
    await setVal('[data-table="items"][data-index="0"][data-field="desc"]', longDesc, ['change']);
    await sleep(220);
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cat', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.style.backgroundPosition; })) === '-40px 0px', '浏览器：改 glyph 文本 → 图集预览实时切换（cat → -40px 0px）');
    await clickTab('upgrades', 6);
    await setVal('[data-table="upgrades"][data-index="0"][data-field="name"]', '巨型钛金爪·改', ['change']);
    await sleep(220);
    await setVal('[data-table="upgrades"][data-index="0"][data-field="step"]', '0.06', ['input']);
    check((await evalText('[data-effect-index="0"]')).includes('爪径 +0.06/级'), '浏览器：强化 step 0.06 → 每级效果实时更新');
    await setVal('[data-table="upgrades"][data-index="0"][data-field="nameEn"]', 'Giant Titanium Claw Mk II', ['input']);
    await clickTab('rarities', 4);
    await setVal('[data-table="rarities"][data-index="0"][data-field="accent"]', '#aa11bb', ['input']);
    await setVal('[data-table="rarities"][data-index="0"][data-field="baseWeight"]', '80', ['input']);
    await sleep(240);
    check((await evalText('[data-rarity-prob="0"]')) === '68.966%', '浏览器：星级表 baseWeight 64→80 → 基础星级概率实时 68.966%');
    check((await page.$eval('[data-table="rarities"][data-index="0"][data-field="accent"]', function (el) { return el.classList.contains('is-uncommitted'); })) === true, '浏览器：改星级表 accent → 单元格未提交高亮');
    await clickTab('localization', 158);
    const startIdx = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '开始游戏'; }); });
    await setVal('#loc-filter', '开始游戏', ['input']);
    await sleep(200);
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', 'Start Game Now', ['input']);
    await setVal('#loc-filter', '', ['input']);
    await sleep(220);
    await clickTab('items', 48);

    // DS 生成图标：等待状态 + 成功写入 icon / 预览 img / diff 更新
    await installFetchDelay('/api/ai/icon', 800);
    await page.click('[data-action="generate-icon"][data-index="0"]');
    await sleep(160);
    const iconBusyUi = await page.evaluate(function () {
      const b = document.querySelector('[data-action="generate-icon"][data-index="0"]');
      const st = document.querySelector('[data-icon-status="0"]');
      return { text: b.textContent.trim(), disabled: b.disabled, status: st ? st.textContent : '' };
    });
    check(iconBusyUi.disabled === true && iconBusyUi.text === '生成中…' && iconBusyUi.status.includes('deepseek-flash 正在画，约 2–4 分钟'), '浏览器：生成中按钮禁用并显示「生成中…」；行内提示「deepseek-flash 正在画，约 2–4 分钟」', JSON.stringify(iconBusyUi));
    await waitFn(function () { const el = document.querySelector('img.glyph-preview[data-index="0"]'); return !!(el && el.src.indexOf('data:image/png;base64,') === 0 && el.complete && el.naturalWidth === 384); }, null, 15000);
    await restoreFetch();
    await sleep(200);
    const iconAfter = await page.evaluate(function () {
      const s = window.__configEditor.getState();
      const el = document.querySelector('.glyph-preview[data-index="0"]');
      const change = window.__configEditor.getDiff().items.filter(function (x) { return x.table === 'items' && x.field === 'icon'; })[0];
      return { icon: (s.items[0].icon || '').slice(0, 40), iconLen: (s.items[0].icon || '').length, tag: el.tagName, cls: el.className, src: (el.getAttribute('src') || '').slice(0, 30), toast: document.getElementById('toast').textContent, ok: window.__configEditor.getValidation().ok, count: window.__configEditor.getDiff().count, hasDiff: !!change };
    });
    check(iconAfter.tag === 'IMG' && iconAfter.cls.indexOf('is-custom') >= 0 && iconAfter.src.indexOf('data:image/png;base64,') === 0 && iconAfter.iconLen === 59042, '浏览器：deepseek-flash（mock）生成图标成功 → 行 icon 写入 dataUrl，glyph 预览变为自定义 <img>（不再显示图集裁切）', JSON.stringify(iconAfter));
    check(iconAfter.toast.includes('deepseek-flash 图标生成完成') && iconAfter.ok === true && iconAfter.hasDiff === true, '浏览器：图标成功 toast 提示、校验通过、diff 标记 items.icon 变更（未保存）');
    check(iconAfter.count === 16, '浏览器：全部编辑 + icon 后 diff=16（物品 8 / 强化 5 / 星级 2 / 本地化 1）', '实际 ' + iconAfter.count);
    const countsBeforeCommit = await groupCounts();
    check(countsBeforeCommit.items === 8 && countsBeforeCommit.upgrades === 5 && countsBeforeCommit.rarities === 2 && countsBeforeCommit.consumables === 0 && countsBeforeCommit.localization === 1, '浏览器：逻辑表分组计数（绑定 loc 归 owning 表）物品 8 / 强化 5 / 星级 2 / 道具 0 / 本地化文本 1', JSON.stringify(countsBeforeCommit));
    check((await sidebarTables()).join(',') === 'items,upgrades,rarities,localization' && (await evalText('#git-change-count')) === '16' && (await evalText('#top-change-count')) === '16', '浏览器：侧栏只列有变更的逻辑表（物品表 / 强化表 / 星级表 / 本地化文本），顶部与侧栏计数 16 一致', (await sidebarTables()).join(','));
    const sideTexts = await page.$$eval('#git-table-list .git-table-btn', function (els) { return els.map(function (e) { return e.textContent.replace(/\s+/g, ' ').trim(); }); });
    check(sideTexts.some(function (t) { return t.includes('物品表') && t.includes('8'); }) && sideTexts.some(function (t) { return t.includes('本地化文本') && t.includes('1'); }) && sideTexts.every(function (t) { return t.indexOf('复古游戏卡带') < 0 && t.indexOf('→') < 0; }), '浏览器：侧栏只显示逻辑表名 + 变更数（不再逐格列 old→new）');
    check((await count('#git-table-list .git-table-note')) === 0 && sideTexts.every(function (t) { return t.indexOf('items 字段') < 0 && t.indexOf('同步 catalog') < 0; }), '浏览器：侧栏只显示表名 + 计数，不渲染 note 说明（note 只保留在提交弹窗中）');

    // 侧栏表名可点击切页签
    await page.click('.git-table-btn[data-git-table="localization"]');
    await waitFn(function () { return document.getElementById('tab-localization').classList.contains('is-active'); }, null, 5000);
    check((await page.$$eval('#table-host tbody tr', function (els) { return els.length; })) === 158, '浏览器：点击侧栏「本地化文本」→ 切到本地化页签（158 行通用词条）');
    await page.click('.git-table-btn[data-git-table="items"]');
    await waitFn(function () { return document.getElementById('tab-items').classList.contains('is-active'); }, null, 5000);
    await sleep(150);

    // 清空 glyph 再恢复：自定义 icon 优先；「恢复图集」清空 icon 回到图集（之后重新生成用于提交）
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'robot', ['input']);
    check((await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.tagName; })) === 'IMG', '浏览器：有自定义 icon 时改 glyph 文本 → 预览仍为 img（icon 优先，glyph 仅回退元数据）');
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cat', ['input']);
    await page.click('[data-action="clear-icon"][data-index="0"]');
    await sleep(250);
    check((await page.evaluate(function () { return window.__configEditor.getState().items[0].icon; })) === '' && (await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.tagName; })) === 'DIV' && (await page.$eval('.glyph-preview[data-index="0"]', function (el) { return el.style.backgroundImage; })).indexOf('/api/atlas.png') >= 0, '浏览器：「恢复图集」清空 icon → 预览回到 glyph 图集裁切（div background）');
    check((await stateInfo()).count === 15, '浏览器：恢复图集后 icon diff 消失（16→15）');
    await page.click('[data-action="generate-icon"][data-index="0"]');
    await waitFn(function () { const el = document.querySelector('img.glyph-preview[data-index="0"]'); return !!(el && el.complete && el.naturalWidth === 384); }, null, 15000);
    await sleep(200);
    check((await stateInfo()).count === 16, '浏览器：重新 DS 生成图标 → diff 回到 16');
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = el.scrollWidth; el.scrollTop = 0; });
    await sleep(200);
    await snap('browser-ai-icon.png');
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 0; el.scrollTop = 0; });
    await sleep(160);

    // ===================== 提交到 Git 弹窗 =====================
    await page.click('#btn-open-commit');
    await sleep(250);
    check((await page.$eval('#commit-modal', function (el) { return el.hidden; })) === false, '浏览器：点击「提交到 Git…」弹出模态框 #commit-modal');
    check((await evalText('#btn-commit')) === '提交所选表并推送' && (await evalText('#commit-modal')).includes('自动 push') && (await evalText('#commit-modal')).includes('不 force') && !(await evalText('#commit-modal')).includes('不自动 push'),
      '浏览器：弹窗按钮文本为「提交所选表并推送」，弹窗说明自动 push / 不 force / 不 pull-rebase（不再写仅本地 commit 不自动 push）');
    const modalInfo = await page.evaluate(function () {
      return Array.from(document.querySelectorAll('#commit-table-list .commit-table-item')).map(function (g) {
        const cb = g.querySelector('input[data-commit-table]');
        const btn = g.querySelector('[data-commit-preview]');
        return { id: g.dataset.commitGroup, checked: cb.checked, label: g.querySelector('.commit-table-name').textContent.trim(), countText: g.querySelector('.commit-table-count').textContent.trim(), preview: g.classList.contains('is-preview'), buttonType: btn ? btn.tagName : '' };
      });
    });
    check(modalInfo.map(function (g) { return g.id; }).join(',') === 'items,upgrades,rarities,localization' && modalInfo.map(function (g) { return g.label; }).join(',') === '物品表,强化表,星级表,本地化文本',
      '浏览器：提交弹窗左栏只列有变更的逻辑表（物品表 / 强化表 / 星级表 / 本地化文本；道具表无变更不列）');
    check(modalInfo.every(function (g) { return g.checked === true && g.buttonType === 'BUTTON'; }) && modalInfo.map(function (g) { return g.countText; }).join('|') === '1 行 · 5 列|1 行 · 3 列|1 行 · 2 列|1 行 · 1 列',
      '浏览器：左栏每表 checkbox 默认全选 + 表名 + 行/列计数（物品 1 行 5 列 / 强化 1 行 3 列 / 星级 1 行 2 列 / 本地化 1 行 1 列），不再是 16 项逐格列表', JSON.stringify(modalInfo));
    check(modalInfo[0].preview === true && modalInfo.slice(1).every(function (g) { return !g.preview; }), '浏览器：默认预览第一张有变更表（物品表）且仅它高亮');
    const grid0 = await page.evaluate(function () {
      const table = document.querySelector('#commit-diff-grid table.commit-diff-table');
      const trs = table ? Array.from(table.querySelectorAll('tbody tr.commit-diff-row')) : [];
      const r0 = trs[0];
      const label = r0 ? r0.querySelector('.commit-diff-rowlabel') : null;
      return {
        title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent,
        note: document.getElementById('commit-diff-note').textContent, bound: document.getElementById('commit-diff-note').dataset.boundCount,
        table: table ? table.dataset.diffTable : null,
        headers: table ? Array.from(table.querySelectorAll('thead th.commit-diff-col')).map(function (th) { return th.dataset.field; }) : [],
        rows: trs.length, kinds: trs.map(function (r) { return r.dataset.diffKind; }).join(','), labels: trs.map(function (r) { const l = r.querySelector('.commit-diff-rowlabel'); return l ? l.textContent : ''; }),
        rowCells: r0 ? r0.querySelectorAll('td.commit-diff-cell').length : 0, emptyCells: r0 ? r0.querySelectorAll('td.commit-diff-cell.is-empty').length : 0,
        oldChanges: document.querySelectorAll('#commit-modal .commit-change').length, oldLists: document.querySelectorAll('#commit-modal .commit-changes').length,
        oldBadges: document.querySelectorAll('#commit-modal .commit-change-kind').length
      };
    });
    check(grid0.title === '物品表' && grid0.summary === '1 行 · 5 列' && grid0.table === 'items' && grid0.bound === '3' &&
      grid0.note.includes('另有 3 个绑定本地化格随表提交（不在网格重复显示）') && grid0.headers.join(',') === 'name,nameEn,desc,glyph,icon' &&
      grid0.rows === 1 && grid0.kinds === 'changed' && grid0.labels.join('|') === 'i301 · 复古游戏卡带·改' && grid0.rowCells === 5 && grid0.emptyCells === 0,
      '浏览器：右栏 DT 网格默认显示物品表 1 行 · 5 列（中文名 / English name / 中文描述 / glyph / icon），行首为「修改」徽标 + i301 · 复古游戏卡带·改；header 注明另有 3 个绑定本地化格随表提交',
      JSON.stringify(grid0));
    check(grid0.oldChanges === 0 && grid0.oldLists === 0 && grid0.oldBadges === 0 && (await count('#commit-diff-grid .commit-change')) === 0, '浏览器：弹窗不再渲染旧 .commit-change / .commit-changes / .commit-change-kind 逐格列表');
    const descChange = await page.evaluate(function (longDesc) {
      const td = document.querySelector('#commit-diff-grid td.commit-diff-cell[data-field="desc"]');
      if (!td) return null;
      const o = td.querySelector('.commit-diff-old'), n = td.querySelector('.commit-diff-new');
      return { newText: n ? n.textContent : '', newTitle: n ? n.title : '', oldText: o ? o.textContent : '', oldTitle: o ? o.title : '', truncated: n ? (n.textContent !== longDesc && n.textContent.length < longDesc.length) : false, hasEllipsis: n ? n.textContent.indexOf('…') >= 0 : false, titleIsFull: n ? n.title === longDesc : false };
    }, longDesc);
    check(descChange && descChange.truncated && descChange.hasEllipsis && descChange.titleIsFull && descChange.oldText.indexOf('旧：') === 0 && descChange.oldTitle.length > 0 && descChange.oldTitle !== longDesc,
      '浏览器：DT 网格长文本新值截断（…）+ title 全量；修改格同时显示旧值（旧：…，title 旧值全量）', JSON.stringify(descChange && { len: descChange.newText.length, titleLen: descChange.newTitle.length, oldTextStart: descChange.oldText.slice(0, 20) }));
    const iconChange = await page.evaluate(function () {
      const td = document.querySelector('#commit-diff-grid td.commit-diff-cell[data-field="icon"]');
      if (!td) return null;
      const n = td.querySelector('.commit-diff-new'), o = td.querySelector('.commit-diff-old');
      return { text: n ? n.textContent : '', title: n ? n.title : '', oldText: o ? o.textContent : '', hasDataUrl: document.getElementById('commit-modal').innerHTML.indexOf('data:image/png;base64,') >= 0 };
    });
    check(iconChange && iconChange.text.includes('自定义图标 PNG') && iconChange.title.includes('自定义图标 PNG') && iconChange.title.indexOf('data:image/') < 0 && iconChange.oldText.indexOf('旧：') === 0 && iconChange.hasDataUrl === false,
      '浏览器：icon 变更格只显示「自定义图标 PNG · 约 N 字节」摘要（title 也是摘要，不出现整段 data URL）', JSON.stringify(iconChange));
    // 1024×768 视口：弹窗完整在屏内、左右两栏都在、右侧可横向滚动、提交/取消/标题/底栏可见
    await page.setViewport({ width: 1024, height: 768, deviceScaleFactor: 1 });
    await sleep(300);
    const fit1024 = await page.evaluate(function () {
      const dlg = document.querySelector('#commit-modal .modal-dialog').getBoundingClientRect();
      const l = document.getElementById('commit-left-panel').getBoundingClientRect();
      const r = document.getElementById('commit-diff-panel').getBoundingClientRect();
      const sc = document.getElementById('commit-diff-scroll');
      const btn = document.getElementById('btn-commit').getBoundingClientRect();
      const cancel = document.getElementById('btn-cancel-commit').getBoundingClientRect();
      const head = document.querySelector('#commit-modal .modal-head').getBoundingClientRect();
      const foot = document.querySelector('#commit-modal .modal-foot').getBoundingClientRect();
      return {
        vw: window.innerWidth, vh: window.innerHeight, left: dlg.left, right: dlg.right, top: dlg.top, bottom: dlg.bottom,
        leftW: l.width, rightW: r.width, diffClientW: sc.clientWidth, diffScrollW: sc.scrollWidth,
        commitVisible: btn.bottom <= window.innerHeight && btn.top >= 0 && btn.right <= window.innerWidth && btn.left >= 0,
        cancelVisible: cancel.bottom <= window.innerHeight && cancel.top >= 0 && cancel.right <= window.innerWidth,
        headTop: head.top >= 0, footBottom: foot.bottom <= window.innerHeight, pageOverflowX: document.documentElement.scrollWidth > window.innerWidth + 1
      };
    });
    check(fit1024.vw === 1024 && fit1024.vh === 768 && fit1024.left >= 0 && fit1024.right <= 1024 && fit1024.top >= 0 && fit1024.bottom <= 768 &&
      fit1024.leftW > 150 && fit1024.rightW > 300 && fit1024.diffClientW > 0 && fit1024.diffScrollW > fit1024.diffClientW &&
      fit1024.commitVisible === true && fit1024.cancelVisible === true && fit1024.headTop === true && fit1024.footBottom === true && fit1024.pageOverflowX === false,
      '浏览器：1024×768 视口弹窗完整在屏内且左右栏都在（右侧差异网格横向滚动可接受）；header/footer/提交/取消按钮不被遮挡，页面无横向溢出', JSON.stringify(fit1024));
    await page.setViewport({ width: 1600, height: 1000, deviceScaleFactor: 1 });
    await sleep(280);
    // 左表切换预览 + checkbox 独立 + 提交说明/已选状态保持
    await setVal('#commit-message', '切换预览保留提交说明', ['input']);
    await page.evaluate(function () {
      ['upgrades', 'localization'].forEach(function (t) { const cb = document.querySelector('#commit-table-list input[data-commit-table="' + t + '"]'); cb.checked = false; cb.dispatchEvent(new Event('change', { bubbles: true })); });
    });
    await sleep(120);
    const previewInfo = async function () {
      return page.evaluate(function () {
        const active = document.querySelector('#commit-table-list .commit-table-item.is-preview');
        const table = document.querySelector('#commit-diff-grid table.commit-diff-table');
        const trs = table ? Array.from(table.querySelectorAll('tbody tr.commit-diff-row')) : [];
        return {
          active: active ? active.dataset.commitGroup : null,
          title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent,
          note: document.getElementById('commit-diff-note').textContent, bound: document.getElementById('commit-diff-note').dataset.boundCount,
          table: table ? table.dataset.diffTable : null,
          headers: table ? Array.from(table.querySelectorAll('thead th.commit-diff-col')).map(function (th) { return th.dataset.field; }).join(',') : '',
          rows: trs.length, kinds: trs.map(function (r) { return r.dataset.diffKind; }).join(','),
          labels: trs.map(function (r) { const l = r.querySelector('.commit-diff-rowlabel'); return l ? l.textContent : ''; }).join('|'),
          checked: Array.from(document.querySelectorAll('#commit-table-list input[data-commit-table]:checked')).map(function (e) { return e.value; }).join(','),
          message: document.getElementById('commit-message').value
        };
      });
    };
    const pvAfterUncheck = await previewInfo();
    check(pvAfterUncheck.active === 'items' && pvAfterUncheck.message === '切换预览保留提交说明' && pvAfterUncheck.checked === 'items,rarities' &&
      (await page.$$eval('#commit-table-list input[data-commit-table]', function (els) { return els.map(function (e) { return e.value + ':' + e.checked; }).join(','); })) === 'items:true,upgrades:false,rarities:true,localization:false',
      '浏览器：取消勾选 upgrades / localization → 当前预览仍是物品表，提交说明和已选状态保留（checkbox 与预览独立）');
    await page.click('#commit-table-list [data-commit-preview="rarities"]');
    await sleep(140);
    const pvR = await previewInfo();
    check(pvR.active === 'rarities' && pvR.title === '星级表' && pvR.summary === '1 行 · 2 列' && pvR.table === 'rarities' && pvR.headers === 'accent,baseWeight' &&
      pvR.rows === 1 && pvR.kinds === 'changed' && pvR.labels === 'rarity=3 · 3★' && pvR.bound === '0' && pvR.checked === 'items,rarities' && pvR.message === '切换预览保留提交说明',
      '浏览器：点左栏「星级表」→ 右侧切换为 1 行 · 2 列（accent / baseWeight，同 3★ 行）；勾选 items+rarities 与提交说明保持不变', JSON.stringify(pvR));
    await page.click('#commit-table-list [data-commit-preview="upgrades"]');
    await sleep(140);
    const pvU = await previewInfo();
    check(pvU.active === 'upgrades' && pvU.title === '强化表' && pvU.summary === '1 行 · 3 列' && pvU.table === 'upgrades' && pvU.headers === 'name,nameEn,step' &&
      pvU.rows === 1 && pvU.kinds === 'changed' && pvU.labels === 'clawSize · 巨型钛金爪·改' && pvU.bound === '2' && pvU.note.includes('另有 2 个绑定本地化格随表提交') &&
      pvU.checked === 'items,rarities' && pvU.message === '切换预览保留提交说明',
      '浏览器：点左栏「强化表」→ 右侧 1 行 · 3 列（中文名 / English name / 每级数值 step）；绑定本地化 2 格仅提示不在网格重复；无 key= 重复行', JSON.stringify(pvU));
    await page.click('#commit-table-list [data-commit-preview="localization"]');
    await sleep(140);
    const pvL = await previewInfo();
    check(pvL.active === 'localization' && pvL.title === '本地化文本' && pvL.summary === '1 行 · 1 列' && pvL.table === 'localization' && pvL.headers === 'en' &&
      pvL.rows === 1 && pvL.kinds === 'changed' && pvL.labels === 'key=开始游戏' && pvL.checked === 'items,rarities' && pvL.message === '切换预览保留提交说明',
      '浏览器：点左栏「本地化文本」→ 右侧 1 行 · 1 列（本次只改了通用词条 en；行首 key=开始游戏）；勾选/说明保持', JSON.stringify(pvL));
    await page.click('#commit-table-list [data-commit-preview="items"]');
    await sleep(140);
    const pvBack = await previewInfo();
    check(pvBack.active === 'items' && pvBack.title === '物品表' && pvBack.summary === '1 行 · 5 列' && pvBack.checked === 'items,rarities' && pvBack.message === '切换预览保留提交说明' &&
      (await page.$$eval('#commit-table-list input[data-commit-table]', function (els) { return els.map(function (e) { return e.value + ':' + e.checked; }); })).join(',') === 'items:true,upgrades:false,rarities:true,localization:false',
      '浏览器：切回物品表 → 仍只勾选 items,rarities，提交说明「切换预览保留提交说明」未丢（切换预览不重建左栏 checkbox）');
    // 复选框联动：全不选 → 禁用；选 1 个 → 可用
    await page.evaluate(function () { document.querySelectorAll('#commit-table-list input[data-commit-table]').forEach(function (cb) { cb.checked = false; cb.dispatchEvent(new Event('change', { bubbles: true })); }); });
    await sleep(120);
    check((await page.$eval('#btn-commit', function (el) { return el.disabled; })) === true, '浏览器：弹窗所有表均未勾选 → 「提交所选表到 Git」禁用');
    await page.evaluate(function () { document.querySelectorAll('#commit-table-list input[data-commit-table]').forEach(function (cb) { cb.checked = true; cb.dispatchEvent(new Event('change', { bubbles: true })); }); });
    await sleep(120);
    check((await page.$eval('#btn-commit', function (el) { return el.disabled; })) === false, '浏览器：重新全选 → 提交按钮可用');
    // 空提交说明 → 弹窗内错误提示，不提交
    const headBeforeA = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    await setVal('#commit-message', '', ['input']);
    await page.click('#btn-commit');
    await sleep(250);
    check((await page.$eval('#commit-modal', function (el) { return el.hidden; })) === false && (await page.$eval('#commit-error', function (el) { return el.hidden; })) === false && (await evalText('#commit-error')).includes('提交说明不能为空') && runGitText(repo, ['rev-parse', 'HEAD']).stdout === headBeforeA,
      '浏览器：空提交说明 → 弹窗内错误提示「提交说明不能为空」，不关闭不提交');
    // 关闭（Esc）→ 重开 → 填说明、只选 items + rarities → 提交
    await page.keyboard.press('Escape');
    await sleep(180);
    check((await page.$eval('#commit-modal', function (el) { return el.hidden; })) === true, '浏览器：Esc 关闭提交弹窗');
    await page.click('#btn-open-commit');
    await sleep(220);
    const msg1 = '配表更新 · 浏览器部分提交 物品+星级';
    await setVal('#commit-message', msg1, ['input']);
    await page.evaluate(function () {
      ['upgrades', 'localization'].forEach(function (t) {
        const cb = document.querySelector('#commit-table-list input[data-commit-table="' + t + '"]');
        cb.checked = false; cb.dispatchEvent(new Event('change', { bubbles: true }));
      });
    });
    await sleep(120);
    await snap('browser-commit-modal.png');
    check((await page.$$eval('#commit-table-list input[data-commit-table]:checked', function (els) { return els.map(function (e) { return e.value; }); })).join(',') === 'items,rarities' && (await page.$eval('#btn-commit', function (el) { return el.disabled; })) === false, '浏览器：弹窗内可只勾选 物品表+星级表（取消强化表 / 本地化文本），提交按钮仍可用');
    await page.click('#btn-commit');
    await waitFn(function () { return document.getElementById('commit-modal').hidden === true && window.__configEditor.getDiff().count === 6; }, null, 25000);
    await sleep(300);
    const headAfterA = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    const toastA = await evalText('#toast');
    check(headAfterA !== headBeforeA && toastA.includes('已提交并推送：') && toastA.includes(headAfterA.slice(0, 7)) && toastA.includes('已推送到'), '浏览器：只提交所选表成功 → 弹窗关闭、toast「已提交并推送」含新 HEAD 短 hash：' + toastA.slice(0, 90), toastA);
    check(runGitText(repo, ['log', '-1', '--format=%s', 'HEAD']).stdout === msg1 && (await page.$eval('#commit-modal', function (el) { return el.hidden; })) === true, '浏览器：commit message 与弹窗输入一致；提交成功关闭弹窗');
    check(runGitText(bareOf(repo), ['rev-parse', 'HEAD']).stdout === headAfterA && runGitText(repo, ['ls-remote', 'origin']).stdout.indexOf(headAfterA) >= 0,
      '浏览器：自动 push 成功 → 临时 bare remote HEAD 与 git ls-remote 到新 HEAD（只含所选表提交）');
    check((await page.$eval('#btn-push', function (el) { return el.disabled; })) === true && (await evalText('#btn-push')).includes('已同步') &&
      (await page.evaluate(function () { return window.__configEditor.getGit().ahead; })) === 0, '浏览器：提交并推送后侧栏「推送到远端（已同步）」禁用、gitInfo.ahead=0');
    const afterPartial = await stateInfo();
    check(afterPartial.count === 6 && afterPartial.counts.upgrades === 5 && afterPartial.counts.localization === 1 && afterPartial.counts.items === 0 && afterPartial.counts.rarities === 0 && afterPartial.dirty === false && afterPartial.valOk === true,
      '浏览器：提交后重载状态 → diff 只剩未选的 强化表 5 + 本地化文本 1 = 6；选中表归零；校验通过', JSON.stringify(afterPartial.counts));
    check((await sidebarTables()).join(',') === 'upgrades,localization' && (await evalText('#git-change-count')) === '6' && (await evalText('#top-change-count')) === '6', '浏览器：侧栏只保留未提交的逻辑表（强化表 / 本地化文本），计数 6');
    check((await count('.is-uncommitted')) === 0, '浏览器：已提交的物品表不留未提交高亮（当前物品表无 is-uncommitted）');
    await clickTab('upgrades', 6);
    check((await count('.is-uncommitted')) > 0 && (await page.$eval('[data-table="upgrades"][data-index="0"][data-field="name"]', function (el) { return el.classList.contains('is-uncommitted'); })) === true,
      '浏览器：切到未选强化表 → 未提交修改单元格仍带 is-uncommitted 高亮（name / nameEn / step / loc 同步）');
    await clickTab('items', 48);
    const hCatA = gitShowJson(repo, DATA_RELS[0]), hCfgA = gitShowJson(repo, DATA_RELS[1]), hLocA = gitShowJson(repo, DATA_RELS[2]);
    check(hCatA.items[0].name === '复古游戏卡带·改' && hCatA.items[0].glyph === 'cat' && hCatA.items[0].desc === longDesc && hCatA.items[0].icon && hCatA.items[0].icon.indexOf('data:image/png;base64,') === 0 &&
      Object.keys(hCatA.items[0]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub,icon', '浏览器提交 HEAD catalog：物品新名 / 新英文（在 loc）/ glyph / 长描述 / icon 字段顺序正确（第 11 字段）');
    check(hCfgA.rarities[0].accent === '#AA11BB' && hCfgA.rarities[0].baseWeight === 80 && hCfgA.upgrades[0].name !== '巨型钛金爪·改' && hCfgA.upgrades[0].name === ctx.cfg.upgrades[0].name, '浏览器提交 HEAD config：星级表 accent #AA11BB / baseWeight 80 已提交；未选强化表仍是基线（未选内容未入库）');
    check(hLocA.entries.length === 270 && locEntryOf(hLocA, '复古游戏卡带').zh === '复古游戏卡带·改' && locEntryOf(hLocA, '复古游戏卡带').en === 'Retro Game Cartridge Custom' &&
      locEntryOf(hLocA, ctx.cat.items[0].desc).zh === longDesc && locEntryOf(hLocA, '巨型钛金爪').zh === ctx.cfg.upgrades[0].name && locEntryOf(hLocA, '开始游戏').en === 'Start Game', '浏览器提交 HEAD localization：items 绑定 loc（含新英文 / 长描述）随 items；未选强化 loc 与通用词条维持基线');
    const stAfterLines = runGitText(repo, ['status', '--porcelain']).stdout.split(/\r?\n/).filter(Boolean);
    check(stAfterLines.some(function (l) { return l.trim() === 'M ' + DATA_RELS[1]; }) && stAfterLines.some(function (l) { return l.trim() === 'M ' + DATA_RELS[2]; }) && !stAfterLines.some(function (l) { return l.indexOf('catalog.json') >= 0; }) &&
      stAfterLines.indexOf('A  unrelated-staged.txt') >= 0 && stAfterLines.indexOf('?? untracked.txt') >= 0, '浏览器：提交后 git status 只剩未选表对应的 config / localization 修改；无关 staged / untracked 保持', JSON.stringify(stAfterLines));
    const diskAfterA = readJson(p.config);
    check(diskAfterA.upgrades[0].name === '巨型钛金爪·改' && diskAfterA.upgrades[0].step === 0.06 && readJson(p.localization).entries.some(function (e) { return e.key === '开始游戏' && e.en === 'Start Game Now'; }),
      '浏览器：提交后磁盘仍保留未选修改（强化名 / step / 通用词条 en），不丢用户编辑');

    // ===================== 保存回工程 / 重载（保留未提交 diff） =====================
    await page.click('#btn-save');
    await waitFn(function () {
      const el = document.getElementById('save-summary');
      return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty() && document.getElementById('btn-reload').disabled === false);
    }, null, 20000);
    await sleep(250);
    const saveText = await evalText('#save-summary');
    check(saveText.includes('物品 48') && saveText.includes('星级 4') && saveText.includes('本地化 270 条'), '浏览器：保存回工程成功 → 摘要 物品 48 / 星级 4 / 本地化 270 条', saveText);
    check((await stateInfo()).count === 6, '浏览器：保存不提交 → 未提交 diff 仍为 6');
    await page.click('#btn-reload');
    await waitFn(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, null, 15000);
    await sleep(250);
    check((await stateInfo()).count === 6 && (await evalText('#dirty-state')).includes('与磁盘一致') && (await stateInfo()).valOk === true, '浏览器：重新载入磁盘后未保存修改清除、未提交 diff 6 保留、校验通过');
    await snap('browser-after-save.png');

    // 重开弹窗：只剩强化表 / 本地化文本；取消按钮关闭
    await page.click('#btn-open-commit');
    await sleep(220);
    check((await page.$$eval('#commit-table-list input[data-commit-table]', function (els) { return els.map(function (e) { return e.value + ':' + e.checked; }); })).join(',') === 'upgrades:true,localization:true' &&
      (await evalText('#commit-diff-title')) === '强化表' && (await evalText('#commit-diff-summary')) === '1 行 · 3 列' &&
      (await count('#commit-diff-grid tbody tr.commit-diff-row')) === 1 && (await count('#commit-diff-grid thead th.commit-diff-col')) === 3 &&
      (await evalText('#commit-diff-note')).includes('另有 2 个绑定本地化格随表提交') && (await count('#commit-table-list .commit-change')) === 0,
      '浏览器：重开提交弹窗只列剩余两张表（默认全选）；默认预览强化表 1 行 · 3 列（另有 2 个绑定本地化格随表），不再逐格 6 项');
    await page.click('#btn-cancel-commit');
    await sleep(180);
    check((await page.$eval('#commit-modal', function (el) { return el.hidden; })) === true, '浏览器：弹窗「取消」按钮关闭');

    // 新增通用词条（custom_1）→ 弹窗出现「新增」标记；提交剩余（先 localizations，再 upgrades）
    await clickTab('localization', 158);
    await page.click('#btn-add-loc');
    await sleep(320);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.loc.length + '|' + s.loc[s.loc.length - 1].key; })) === (N + 1) + '|custom_1', '浏览器：新增通用词条 → custom_1（state.loc 318 条）');
    await setVal('[data-table="localization"][data-index="' + N + '"][data-field="zh"]', '界面测试词条', ['change']);
    await sleep(260);
    await setVal('[data-table="localization"][data-index="' + N + '"][data-field="en"]', 'UI Test Entry', ['input']);
    check((await evalText('#count-localization')) === '159' && (await evalText('#load-state')).includes('本地化 274（表内 112 / 通用 159）'), '浏览器：新增后本地化页签 159、载入摘要 274（表内 112 / 通用 159）');
    check((await page.$eval('tr[data-loc-row="' + N + '"]', function (el) { return el.classList.contains('is-uncommitted-row'); })) === true, '浏览器：新增本地化行整行高亮（is-uncommitted-row）');
    await page.click('#btn-open-commit');
    await sleep(220);
    await page.click('#commit-table-list [data-commit-preview="localization"]');
    await sleep(140);
    const addedBadge = await page.evaluate(function () {
      const l = document.querySelector('#commit-table-list .commit-table-item[data-commit-group="localization"]');
      const table = document.querySelector('#commit-diff-grid table.commit-diff-table');
      const rows = table ? Array.from(table.querySelectorAll('tbody tr.commit-diff-row')) : [];
      return {
        leftCount: l ? l.querySelector('.commit-table-count').textContent : '',
        title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent,
        table: table ? table.dataset.diffTable : null,
        headers: table ? Array.from(table.querySelectorAll('thead th.commit-diff-col')).map(function (th) { return th.dataset.field; }).join(',') : '',
        rowCount: rows.length,
        row0: rows[0] ? { kind: rows[0].dataset.diffKind, label: rows[0].querySelector('.commit-diff-rowlabel').textContent, dashZh: !!(rows[0].querySelector('td.commit-diff-cell[data-field="zh"].is-empty') && rows[0].querySelector('td.commit-diff-cell[data-field="zh"]').textContent === '—'), enNew: (rows[0].querySelector('td.commit-diff-cell[data-field="en"] .commit-diff-new') || {}).textContent || '', enOld: (rows[0].querySelector('td.commit-diff-cell[data-field="en"] .commit-diff-old') || {}).textContent || '' } : null,
        row1: rows[1] ? { kind: rows[1].dataset.diffKind, label: rows[1].querySelector('.commit-diff-rowlabel').textContent, badge: (rows[1].querySelector('.commit-diff-kind') || {}).textContent || '', cells: rows[1].querySelectorAll('td.commit-diff-cell').length, addedCells: rows[1].querySelectorAll('td.commit-diff-cell.kind-added').length, news: Array.from(rows[1].querySelectorAll('.commit-diff-new')).map(function (el) { return el.textContent; }).join('|'), olds: rows[1].querySelectorAll('.commit-diff-old').length } : null,
        oldChanges: document.querySelectorAll('#commit-table-list .commit-change, #commit-diff-grid .commit-change').length
      };
    });
    check(addedBadge.title === '本地化文本' && addedBadge.summary === '2 行 · 2 列' && addedBadge.leftCount === '2 行 · 2 列' && addedBadge.table === 'localization' && addedBadge.headers === 'zh,en' && addedBadge.rowCount === 2 &&
      addedBadge.row0 && addedBadge.row0.kind === 'changed' && addedBadge.row0.label === 'key=开始游戏' && addedBadge.row0.dashZh === true && addedBadge.row0.enNew === 'Start Game Now' && addedBadge.row0.enOld.indexOf('旧：') === 0 &&
      addedBadge.row1 && addedBadge.row1.kind === 'added' && addedBadge.row1.label === 'key=custom_1' && addedBadge.row1.badge === '新增' && addedBadge.row1.cells === 2 && addedBadge.row1.addedCells === 2 && addedBadge.row1.news === '界面测试词条|UI Test Entry' && addedBadge.row1.olds === 0 && addedBadge.oldChanges === 0,
      '浏览器：本地化文本预览 = 2 行 · 2 列网格：key=开始游戏 仅 en 改动（zh 显示 —，旧：Start Game → Start Game Now）；key=custom_1 为 1 条「新增」行、2 个新增格（界面测试词条 / UI Test Entry），不拆成 3 条逐格', JSON.stringify(addedBadge));
    // 只选本地化文本提交
    await page.evaluate(function () { const cb = document.querySelector('#commit-table-list input[data-commit-table="upgrades"]'); cb.checked = false; cb.dispatchEvent(new Event('change', { bubbles: true })); });
    // 故意把临时 remote 指向坏路径 → 本次自动 push 失败，但本地 commit 必须成功保留
    const remoteUrl = runGitText(repo, ['remote', 'get-url', 'origin']).stdout;
    runGitText(repo, ['remote', 'set-url', 'origin', remoteUrl + '-broken-browser']);
    const msg2 = '配表更新 · 浏览器提交通用词条';
    await setVal('#commit-message', msg2, ['input']);
    await page.click('#btn-commit');
    await waitFn(function () { return document.getElementById('commit-modal').hidden === true && window.__configEditor.getDiff().count === 5; }, null, 25000);
    await sleep(220);
    const headAfterB = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    check(headAfterB !== headAfterA && runGitText(repo, ['log', '-1', '--format=%s', 'HEAD']).stdout === msg2 && (await sidebarTables()).join(',') === 'upgrades' && (await evalText('#git-change-count')) === '5',
      '浏览器：再选本地化文本提交 → HEAD 前进；侧栏只剩未提交的强化表（5 项）');
    const toastFailB = await evalText('#toast');
    const failUi = await page.evaluate(function () {
      return { banner: document.getElementById('error-banner').textContent, bannerHidden: document.getElementById('error-banner').hidden, pushHidden: document.getElementById('git-push-row').hidden, pushDisabled: document.getElementById('btn-push').disabled, pushText: document.getElementById('btn-push').textContent, pushState: document.getElementById('git-push-state').textContent, ahead: window.__configEditor.getGit().ahead };
    });
    check(toastFailB.includes('已本地提交 ' + headAfterB.slice(0, 7)) && toastFailB.includes('但 push 失败'), '浏览器：自动 push 失败 → toast「已本地提交 <short>，但 push 失败：…」（本地 commit 已成功，不假装没提交）', toastFailB);
    check(failUi.bannerHidden === false && failUi.banner.includes('已本地提交 ' + headAfterB.slice(0, 7)) && failUi.banner.includes('push 失败') &&
      failUi.pushHidden === false && failUi.pushDisabled === false && failUi.pushText.includes('待推送 1') && failUi.ahead === 1,
      '浏览器：push 失败后显示警告 banner；侧栏「推送到远端（待推送 1）」可见且可点；ahead=1', JSON.stringify(failUi));
    check(runGitText(bareOf(repo), ['rev-parse', 'HEAD']).stdout === headAfterA, '浏览器：push 失败时临时 bare remote 仍停在 headAfterA（本地 HEAD 已前进到 headAfterB）');
    await snap('browser-push-failed.png');
    const hLocB = gitShowJson(repo, DATA_RELS[2]);
    check(hLocB.entries.length === 274 && hLocB.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '界面测试词条' && e.en === 'UI Test Entry'; }) && locEntryOf(hLocB, '开始游戏').en === 'Start Game Now' &&
      locEntryOf(hLocB, '巨型钛金爪').zh === ctx.cfg.upgrades[0].name, '浏览器：HEAD localization 含 custom_1 与 开始游戏 en；未选强化绑定 zh 仍基线');
    // 修好临时 remote → 点侧栏「推送到远端」重试（不产生新 commit）→ ahead 归零、bare HEAD 到 headAfterB
    runGitText(repo, ['remote', 'set-url', 'origin', remoteUrl]);
    await page.click('#btn-push');
    await waitFn(function () { return document.getElementById('toast').textContent.indexOf('已推送到远端：') >= 0; }, null, 15000);
    await sleep(220);
    const pushOkUi = await page.evaluate(function () {
      return { toast: document.getElementById('toast').textContent, bannerHidden: document.getElementById('error-banner').hidden, pushDisabled: document.getElementById('btn-push').disabled, pushText: document.getElementById('btn-push').textContent, ahead: window.__configEditor.getGit().ahead };
    });
    check(pushOkUi.toast.includes('已推送到远端：' + headAfterB.slice(0, 7)) && pushOkUi.pushDisabled === true && pushOkUi.pushText.includes('已同步') && pushOkUi.ahead === 0 && pushOkUi.bannerHidden === true,
      '浏览器：修好远端后点「推送到远端」→ toast「已推送到远端：<short>」、警告清除、按钮回「已同步」禁用、ahead=0', JSON.stringify(pushOkUi));
    check(runGitText(bareOf(repo), ['rev-parse', 'HEAD']).stdout === headAfterB && runGitText(repo, ['rev-parse', 'HEAD']).stdout === headAfterB &&
      runGitText(repo, ['ls-remote', 'origin']).stdout.indexOf(headAfterB) >= 0, '浏览器：手动 push 成功 → 临时 bare remote HEAD 与 ls-remote 到 headAfterB，HEAD 未变（无新 commit）');
    await snap('browser-push-synced.png');
    // 最后提交 upgrades → diff 0
    await page.click('#btn-open-commit');
    await sleep(220);
    const finalMsg = '配表更新 · 浏览器提交强化表';
    await setVal('#commit-message', finalMsg, ['input']);
    await page.click('#btn-commit');
    await waitFn(function () { return document.getElementById('commit-modal').hidden === true && window.__configEditor.getDiff().count === 0; }, null, 25000);
    await sleep(300);
    const headFinal = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    const hCfgFinal = gitShowJson(repo, DATA_RELS[1]);
    check(hCfgFinal.upgrades[0].name === '巨型钛金爪·改' && hCfgFinal.upgrades[0].step === 0.06 && (await evalText('#toast')).includes(headFinal.slice(0, 7)), '浏览器：最后提交强化表成功（HEAD 含强化新名与 step 0.06），toast 含短 hash');
    check(runGitText(bareOf(repo), ['rev-parse', 'HEAD']).stdout === headFinal && (await evalText('#toast')).includes('已提交并推送：') &&
      (await page.evaluate(function () { return window.__configEditor.getGit().ahead; })) === 0 && (await page.$eval('#btn-push', function (el) { return el.disabled; })) === true,
      '浏览器：最后提交也自动 push 到临时 bare remote（HEAD 一致）→ toast「已提交并推送」、ahead=0、推送到远端（已同步）禁用');
    check((await evalText('#git-empty')).includes('与 HEAD 一致') && (await stateInfo()).count === 0 && (await count('#git-table-list li')) === 0 && (await count('.is-uncommitted')) === 0 && (await count('.is-uncommitted-row')) === 0,
      '浏览器：全部提交后侧栏「与 HEAD 一致」、计数 0、未提交高亮全清');
    check((await page.$eval('#btn-open-commit', function (el) { return el.disabled; })) === true && (await stateInfo()).dirty === false && (await stateInfo()).valOk === true, '浏览器：全部提交后无变更 → 提交按钮禁用、与磁盘一致、校验通过');
    const msgAfter = await page.$eval('#commit-message', function (el) { return el.value; });
    check(/^配表更新 \d{4}-\d{2}-\d{2} \d{2}:\d{2}$/.test(msgAfter) && msgAfter !== finalMsg, '浏览器：提交成功后提交说明重置为新的默认「配表更新 …」');
    const finalStatus = runGitText(repo, ['status', '--porcelain']).stdout.split(/\r?\n/).filter(Boolean);
    check(finalStatus.indexOf('A  unrelated-staged.txt') >= 0 && finalStatus.indexOf('?? untracked.txt') >= 0 && runGitText(repo, ['diff', '--cached', '--name-only']).stdout === 'unrelated-staged.txt' &&
      runGitText(repo, ['cat-file', '-e', 'HEAD:unrelated-staged.txt']).code !== 0, '浏览器：全部提交后无关 staged / untracked 仍保持原样且从未进入提交');
    await snap('browser-committed.png');

    // ===================== 校验错误映射（隐藏 loc 错误 → owning 表；保存 / 提交禁用；重载恢复） =====================
    await clickTab('items', 48);
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '', ['change']);
    await sleep(280);
    check((await evalText('#validation-count')).includes('项错误') && (await page.$eval('#btn-save', function (el) { return el.disabled; })) === true && (await page.$eval('#btn-open-commit', function (el) { return el.disabled; })) === true,
      '浏览器：清空物品名 → 校验错误；保存 / 提交按钮禁用');
    const errLinks = await page.evaluate(function () { return Array.from(document.querySelectorAll('.validation-link')).map(function (b) { return { table: b.dataset.errTable, index: b.dataset.errIndex, field: b.dataset.errField, text: b.textContent.trim() }; }); });
    check(errLinks.length > 0 && errLinks.every(function (t) { return t.table === 'items'; }) && errLinks.some(function (t) { return t.index === '0' && t.field === 'name'; }),
      '浏览器：清空物品名 → 校验错误映射到 owning items[0].name；无 localization 隐藏行死链', JSON.stringify(errLinks.slice(0, 3)));
    await page.click('.validation-link');
    await sleep(300);
    const errAct = await activeInfo();
    check(errAct && errAct.table === 'items' && errAct.index === '0' && errAct.field === 'name' && errAct.flash === true, '浏览器：点击校验错误 → 聚焦/闪烁 items[0].name（映射保留）', JSON.stringify(errAct));
    dlg = await reloadClean();
    check(dlg === 1 && (await evalText('#validation-count')) === '通过' && (await stateInfo()).count === 0, '浏览器：放弃错误编辑重新载入 → 校验恢复通过、diff 0');

    check(pageErrors.length === 0, '浏览器：主流程无 pageerror / console error / 失败请求', pageErrors.slice(0, 5).join(' | '));
    notes.push('主流程浏览器截图：' + shots.join(', '));
  } catch (e) {
    check(false, '浏览器主流程异常', e && e.stack ? e.stack.split('\n').slice(0, 6).join(' | ') : String(e));
    try {
      if (browser) {
        const pages = await browser.pages();
        if (pages && pages[0]) { fs.mkdirSync(EVIDENCE_DIR, { recursive: true }); await pages[0].screenshot({ path: path.join(EVIDENCE_DIR, 'browser-failure.png') }); }
      }
    } catch (e2) { /* ignore */ }
  } finally {
    try { if (browser) await browser.close(); } catch (e) { /* ignore */ }
    await stopServer(server);
  }
}

async function browserItemFlow(tmpBase, ctx) {
  section('5b. 无头浏览器：物品 # 行号右键菜单（删除 / 插入下一行 / 插入到最后）/ 取消内置保护 / 新行 DS 翻译与图标 / 保存重载 / 删到空星校验');
  if (NO_BROWSER) { skip('无头浏览器物品右键菜单流程', '命令行指定 --no-browser'); return; }
  const puppeteer = loadPuppeteer();
  if (!puppeteer) { skip('无头浏览器物品右键菜单流程', '找不到 puppeteer（可设置 PUPPETEER_MODULE）'); return; }
  const chromePath = findChrome();
  if (!chromePath) { skip('无头浏览器物品右键菜单流程', '找不到 Chrome/Edge（可设置 CHROME_PATH）'); return; }

  const N = ctx.N;
  const repo = makeCurrentSchemaGitRepo(tmpBase, 'browser-items-repo');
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
    page.on('console', function (msg) {
      if (msg.type() === 'error') {
        const tx = msg.text();
        if (tx.indexOf('Failed to load resource') >= 0 && tx.indexOf('502') >= 0) return; // 故意触发的 mock 生图失败 502
        pageErrors.push('console: ' + tx);
      }
    });
    page.on('requestfailed', function (req) { pageErrors.push('requestfailed: ' + req.url() + ' ' + (req.failure() ? req.failure().errorText : '')); });
    page.on('dialog', async function (dialog) { dialogMessages.push(dialog.message()); try { await dialog.accept(); } catch (e) { /* ignore */ } });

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
      await page.waitForFunction(function (expected) { return document.querySelectorAll('#table-host tbody tr').length === expected; }, { timeout: 8000 }, rows);
      await sleep(150);
    };
    const waitFn = async function (fn, arg, timeout) {
      await page.waitForFunction(fn, { timeout: timeout || 15000 }, arg);
      await sleep(140);
    };
    const info = async function () {
      return page.evaluate(function () {
        const s = window.__configEditor.getState();
        const ls = window.ConfigCore.locStats(s);
        return { items: s.items.length, loc: s.loc.length, total: ls.total, bound: ls.bound, generic: ls.generic, valOk: window.__configEditor.getValidation().ok, dirty: window.__configEditor.isDirty(), diff: window.__configEditor.getDiff().count, keys: s.loc.map(function (e) { return e.key; }) };
      });
    };
    const rowInfo = async function (index) {
      return page.evaluate(function (idx) {
        const s = window.__configEditor.getState();
        const r = s.items[idx] || null;
        return r ? { id: r.id, rarity: r.rarity, basePrice: r.basePrice, glyph: r.glyph, nameKey: r.nameKey, categoryId: r.categoryId, descKey: r.descKey, icon: r.icon || '' } : null;
      }, index);
    };
    const activeInfo = async function () {
      return page.evaluate(function () {
        const a = document.activeElement;
        if (!a || !a.dataset) return null;
        return { tag: a.tagName, table: a.dataset.table || null, index: a.dataset.index || null, field: a.dataset.field || null };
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
    const reloadClean = async function () {
      const before = dialogMessages.length;
      await page.click('#btn-reload');
      await waitFn(function () { return !window.__configEditor.isDirty(); }, null, 15000);
      await sleep(200);
      return dialogMessages.length - before;
    };
    const menuHidden = async function () { return page.$eval('#row-context-menu', function (el) { return el.hidden; }); };
    const openRowMenu = async function (index) { await page.click('td.row-num[data-row-num="' + index + '"]', { button: 'right' }); await sleep(180); };
    const waitRows = async function (n) { await page.waitForFunction(function (expected) { return document.querySelectorAll('#table-host tbody tr').length === expected; }, { timeout: 8000 }, n); await sleep(180); };

    await page.goto(server.url, { waitUntil: 'domcontentloaded', timeout: 20000 });
    await page.waitForSelector('body[data-ready="true"]', { timeout: 20000 });
    await sleep(300);

    const init = await info();
    check(init.items === 48 && init.loc === 270 && init.valOk === true && init.diff === 0, '增删流程：初始加载 物品 48 / 本地化 270 / 校验通过 / diff 0');
    check((await count('[data-action="delete-item"]')) === 48 && (await page.$$eval('[data-action="delete-item"]', function (els) { return els.every(function (e) { return !e.disabled; }); })) === true, '增删流程：初始 48 个删除按钮全部可用（内置保护已取消）');
    check((await count('[data-action="generate-icon"]')) === 48 && (await count('[data-action="clear-icon"]')) === 48 && (await page.$$eval('[data-action="clear-icon"]', function (els) { return els.every(function (e) { return e.disabled; }); })) === true, '增删流程：每行有「DS 生成图标」按钮与禁用的「恢复图集」按钮（无 icon）');
    check((await count('#btn-add-item')) === 1 && (await page.$eval('#table-hint', function (el) { return el.textContent; })).includes('右键 # 行号'), '增删流程：保留「＋ 新增物品」按钮；说明含右键 # 行号');

    // 强化表 / 道具表无加行；非物品表 # 不支持右键菜单
    await clickTab('upgrades', 6);
    check((await count('#btn-add-item')) === 0 && (await page.$eval('#table-tools', function (el) { return el.hidden; })) === true && (await evalText('#table-hint')).includes('不可新增 / 删除'), '增删流程：强化表无加行按钮（工具区隐藏），说明固定 id 不可增删');
    await clickTab('consumables', 2);
    check((await count('#btn-add-item')) === 0 && (await page.$eval('#table-tools', function (el) { return el.hidden; })) === true && (await evalText('#table-hint')).includes('不可新增 / 删除'), '增删流程：道具表无加行按钮，说明固定 id 不可增删');
    await clickTab('rarities', 4);
    await page.click('#table-host td.row-num', { button: 'right' });
    await sleep(200);
    check((await menuHidden()) === true, '增删流程：非物品表（星级表）的 # 行号右键不弹出菜单');
    await clickTab('items', 48);

    // ===================== 右键「插入下一行」 =====================
    const glyphsBeforeInsert = await page.evaluate(function () { return window.__configEditor.getState().items.map(function (it) { return it.glyph; }); });
    await page.$eval('[data-table="items"][data-index="0"][data-field="name"]', function (el) { el.focus(); });
    await openRowMenu(0);
    check((await menuHidden()) === false && (await evalText('#row-context-menu')).includes('删除该行') && (await evalText('#row-context-menu')).includes('插入下一行') && (await evalText('#row-context-menu')).includes('插入到最后一行'), '增删流程：物品表 # 单元格右键 → 自定义菜单显示 3 项（删除该行 / 插入下一行 / 插入到最后一行）');
    const menuBox = await page.$eval('#row-context-menu', function (el) { const r = el.getBoundingClientRect(); return { left: r.left, top: r.top, right: r.right, bottom: r.bottom, iw: window.innerWidth, ih: window.innerHeight }; });
    check(menuBox.left >= 0 && menuBox.top >= 0 && menuBox.right <= menuBox.iw && menuBox.bottom <= menuBox.ih, '增删流程：右键菜单显示在视口内', JSON.stringify(menuBox));
    const af = await activeInfo();
    check(af && af.table === 'items' && af.index === '0' && af.field === 'name', '增删流程：右键 # 行号不改变当前焦点（仍 focus items[0].name）', JSON.stringify(af));
    await snap('browser-row-context-menu.png');
    await page.click('#ctx-row-insert-next');
    await waitRows(49);
    const ins = await rowInfo(1);
    check(ins && ins.id === 'i313' && ins.rarity === 3 && ins.basePrice === 10205 && ins.glyph === 'custom_icon_1' && ins.nameKey === 'custom_1' && ins.descKey === 'custom_2' && ins.categoryId === 'cat_001' && !('categoryKey' in ins), '增删流程：「插入下一行」→ 新行在 index=1（i313 / 3★ / 10205 / glyph=custom_icon_1 / 默认类别 cat_001 / 2 条 custom 本地化）', JSON.stringify(ins));
    const ins2 = await rowInfo(2);
    check(ins2 && ins2.id === 'i302' && (await menuHidden()) === true, '增删流程：原 i302 顺延到 index=2；操作后右键菜单关闭');
    const glyphCheck = await page.evaluate(function (before) {
      const s = window.__configEditor.getState();
      const el = document.querySelector('.glyph-preview[data-index="1"]');
      return { item0: s.items[0].glyph, shiftedUnchanged: s.items.slice(2).map(function (it) { return it.glyph; }).join('|') === before.slice(1).join('|'), nextPlaceholder: window.ConfigCore.nextPlaceholderGlyph(s), cls: el ? el.className : '', title: el ? el.title : '', pseudo: el ? getComputedStyle(el, '::after').content : '', bg: el ? getComputedStyle(el).backgroundImage : '' };
    }, glyphsBeforeInsert);
    check(glyphCheck.item0 === 'cassette' && glyphCheck.shiftedUnchanged === true && glyphCheck.nextPlaceholder === 'custom_icon_2' &&
      glyphCheck.cls.indexOf('is-unknown') >= 0 && glyphCheck.cls.indexOf('glyph-preview') >= 0 && glyphCheck.title.indexOf('占位') >= 0 && glyphCheck.pseudo.indexOf('待生成图标') >= 0 && glyphCheck.bg === 'none',
      '增删流程：插入行 glyph 唯一占位 custom_icon_1；已有 48 行 glyph 不变；下一个占位递增 custom_icon_2；预览显示「待生成图标」占位（非图集图、非坏图）', JSON.stringify(glyphCheck));
    await snap('browser-glyph-placeholder.png');
    let inf = await info();
    check(inf.items === 49 && inf.loc === 272 && inf.total === 272 && inf.bound === 114 && inf.generic === 158 && inf.valOk === true && inf.dirty === true, '增删流程：插入后 49 件 / 272 词条（绑定 114 / 通用 158）/ 校验通过 / 未保存');
    check(inf.diff < 40, '增删流程：插入中间行后 diff 按 id 对齐，不会把后续 47 行全部误报（实际 diff=' + inf.diff + '）');
    check(inf.diff === 14, '增删流程：插入下一行 diff = 新行 10 个原生字段 + 2 条 custom loc × zh/en = 13（按 id 对齐）', '实际 ' + inf.diff);
    check((await page.$eval('td.row-num[data-row-num="1"]', function (el) { return el.textContent.trim(); })) === '2' && (await page.$eval('[data-action="delete-item"][data-index="1"]', function (el) { return el.disabled; })) === false, '增删流程：DOM 行号与新行删除按钮同步（新行行号 2、删除可用）');

    // ===================== v0.2.9：新增 1 行物品 → DT 弹窗左「1 行 · 10 列」+ 右 1 条新增行（不是 16 行逐格） =====================
    await page.click('#btn-open-commit');
    await sleep(240);
    const newRowModal = await page.evaluate(function () {
      const table = document.querySelector('#commit-diff-grid table.commit-diff-table');
      const trs = table ? Array.from(table.querySelectorAll('tbody tr.commit-diff-row')) : [];
      const r = trs[0];
      const vals = {};
      if (r) Array.from(r.querySelectorAll('td.commit-diff-cell')).forEach(function (td) { const el = td.querySelector('.commit-diff-new'); vals[td.dataset.field] = el ? el.textContent : '—'; });
      return {
        groups: Array.from(document.querySelectorAll('#commit-table-list .commit-table-item')).map(function (g) { return { id: g.dataset.commitGroup, count: g.querySelector('.commit-table-count').textContent.trim(), checked: g.querySelector('input[data-commit-table]').checked, preview: g.classList.contains('is-preview') }; }),
        title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent,
        note: document.getElementById('commit-diff-note').textContent, bound: document.getElementById('commit-diff-note').dataset.boundCount,
        headers: table ? Array.from(table.querySelectorAll('thead th.commit-diff-col')).map(function (th) { return th.dataset.field; }).join(',') : '',
        rows: trs.length, kinds: trs.map(function (x) { return x.dataset.diffKind; }).join(','),
        labels: trs.map(function (x) { return x.querySelector('.commit-diff-rowlabel').textContent; }).join('|'),
        cells: r ? r.querySelectorAll('td.commit-diff-cell').length : 0, news: r ? r.querySelectorAll('.commit-diff-new').length : 0,
        olds: r ? r.querySelectorAll('.commit-diff-old').length : 0, empty: r ? r.querySelectorAll('td.commit-diff-cell.is-empty').length : 0,
        vals: vals, oldChanges: document.querySelectorAll('#commit-table-list .commit-change, #commit-diff-grid .commit-change').length
      };
    });
    check(newRowModal.groups.length === 1 && newRowModal.groups[0].id === 'items' && newRowModal.groups[0].count === '1 行 · 10 列' && newRowModal.groups[0].checked === true && newRowModal.groups[0].preview === true &&
      newRowModal.title === '物品表' && newRowModal.summary === '1 行 · 10 列' && newRowModal.bound === '4' && newRowModal.note.includes('另有 4 个绑定本地化格随表提交（不在网格重复显示）') &&
      newRowModal.headers === 'id,rarity,name,nameEn,categoryId,basePrice,desc,descEn,glyph' && newRowModal.rows === 1 && newRowModal.kinds === 'added' && newRowModal.labels === 'i313 · 新物品 1' &&
      newRowModal.cells === 9 && newRowModal.news === 9 && newRowModal.olds === 0 && newRowModal.empty === 0 && newRowModal.oldChanges === 0 &&
      newRowModal.vals.id === 'i313' && newRowModal.vals.name === '新物品 1' && newRowModal.vals.categoryId === '怀旧潮玩' && newRowModal.vals.basePrice === '10205' && newRowModal.vals.glyph === 'custom_icon_1',
      '增删流程（DT 弹窗）：新增 1 行物品 → 左栏只有物品表「1 行 · 10 列」；右栏恰好 1 条「新增」数据行 i313 · 新物品 1 / 10 个原生列（含 id/中文名/类别 categoryId/basePrice/glyph）=10 个新值格；绑定 4 格仅 header 提示', JSON.stringify(newRowModal));
    await snap('browser-commit-modal-rows.png');
    await page.keyboard.press('Escape');
    await sleep(160);
    check((await page.$eval('#commit-modal', function (el) { return el.hidden; })) === true, '增删流程：插行后预览 DT 弹窗 Esc 关闭 → 回到物品表继续编辑');

    // ===================== 新行：英文同步未命中 → deepseek-flash 翻译（mock） =====================
    await setVal('[data-table="items"][data-index="1"][data-field="nameEn"]', '', ['input']);
    check((await page.$eval('#btn-save', function (el) { return el.disabled; })) === true && (await info()).valOk === false, '增删流程：清空新行 English name → 校验报错、保存禁用');
    await page.click('[data-action="sync-en"][data-sync-table="items"][data-sync-index="1"][data-sync-field="nameEn"]');
    await waitFn(function () { return document.getElementById('toast').textContent.indexOf('deepseek-flash 翻译完成') >= 0; }, null, 10000);
    check((await page.$eval('[data-table="items"][data-index="1"][data-field="nameEn"]', function (el) { return el.value; })) === 'New Item 1' && (await evalText('#toast')).includes('deepseek-flash 翻译完成：New Item 1'), '增删流程：新行中文「新物品 1」↻（清空英文后点按钮）→ deepseek-flash（mock）翻译 New Item 1 写回，toast 说明翻译完成');
    inf = await info();
    check(inf.valOk === true && inf.dirty === true && inf.diff === 13, '增删流程：新行翻译后校验恢复通过、diff 回到 13');
    // 空中文 → 提示先填中文，不发请求
    await setVal('[data-table="items"][data-index="1"][data-field="name"]', '', ['change']);
    await sleep(200);
    await page.click('[data-action="sync-en"][data-sync-table="items"][data-sync-index="1"][data-sync-field="nameEn"]');
    await sleep(220);
    check((await evalText('#toast')).includes('中文为空') && (await evalText('#toast')).includes('请先填写中文'), '增删流程：中文为空时点 ↻ → 提示先填写中文（不调用翻译）');
    await setVal('[data-table="items"][data-index="1"][data-field="name"]', '新物品 1', ['change']);
    await sleep(200);

    // ===================== 新行：DS 生成图标（等待状态 → 成功 → 失败保留旧图标） =====================
    await page.evaluate(function () {
      const orig = window.fetch.bind(window);
      window.__verifyOrigFetch = orig;
      window.fetch = function (url, opts) {
        if (String(url).indexOf('/api/ai/icon') >= 0) return new Promise(function (resolve) { setTimeout(function () { resolve(orig(url, opts)); }, 700); });
        return orig(url, opts);
      };
    });
    await page.click('[data-action="generate-icon"][data-index="1"]');
    await sleep(140);
    const newBusy = await page.evaluate(function () {
      const b = document.querySelector('[data-action="generate-icon"][data-index="1"]');
      const st = document.querySelector('[data-icon-status="1"]');
      return { text: b.textContent.trim(), disabled: b.disabled, status: st ? st.textContent : '' };
    });
    check(newBusy.disabled === true && newBusy.text === '生成中…' && newBusy.status.includes('deepseek-flash 正在画，约 2–4 分钟'), '增删流程：新行点「DS 生成图标」→ 按钮禁用「生成中…」+ 行内提示 deepseek-flash 正在画（约 2–4 分钟）', JSON.stringify(newBusy));
    await waitFn(function () { const el = document.querySelector('img.glyph-preview[data-index="1"]'); return !!(el && el.complete && el.naturalWidth === 384 && el.src.indexOf('data:image/png;base64,') === 0); }, null, 15000);
    await page.evaluate(function () { if (window.__verifyOrigFetch) window.fetch = window.__verifyOrigFetch; });
    await sleep(180);
    const newIcon1 = (await rowInfo(1)).icon;
    check(newIcon1.indexOf('data:image/png;base64,') === 0 && newIcon1.length === 59042 && (await evalText('#toast')).includes('deepseek-flash 图标生成完成'), '增删流程：新行生图成功 → icon=dataUrl（384 PNG）、预览 img、toast 完成');
    inf = await info();
    check(inf.valOk === true && inf.dirty === true && inf.diff === 14, '增删流程：新行 icon 生成 → diff 13→14（items.icon 变更），校验通过');
    // 失败保留旧图标：名称带 mock 失败标记
    await setVal('[data-table="items"][data-index="1"][data-field="name"]', '失败测试__AI_FAIL__', ['change']);
    await page.click('[data-action="generate-icon"][data-index="1"]');
    await waitFn(function () { const t = document.getElementById('toast').textContent; return t.indexOf('图标生成失败') >= 0 || t.indexOf('图标生成未完成') >= 0 || t.indexOf('图标生成失败') >= 0; }, null, 10000);
    await sleep(160);
    const afterFail = await page.evaluate(function () {
      const s = window.__configEditor.getState();
      const el = document.querySelector('.glyph-preview[data-index="1"]');
      return { icon: s.items[1].icon || '', tag: el ? el.tagName : '', toast: document.getElementById('toast').textContent, ok: window.__configEditor.getValidation().ok };
    });
    check(afterFail.tag === 'IMG' && afterFail.icon === newIcon1 && afterFail.toast.includes('deepseek-flash') && afterFail.ok === true, '增删流程：生图失败（mock 失败标记）→ toast 错误、保留原有 icon 与 img 预览、校验不受影响', JSON.stringify({ toast: afterFail.toast }));
    await setVal('[data-table="items"][data-index="1"][data-field="name"]', '新物品 1', ['change']);
    await sleep(220);

    // ===================== 保存（含 icon）/ 重载 / 恢复图集 / 保存重载 =====================
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty()); }, null, 20000);
    await sleep(250);
    check((await evalText('#save-summary')).includes('物品 49') && (await evalText('#save-summary')).includes('本地化 272 条'), '增删流程：保存摘要 物品 49 / 本地化 272 条');
    const cat49 = readJson(p.catalog), loc307 = readJson(p.localization);
    const disk1 = cat49.items[1] || {};
    check(cat49.items.length === 49 && loc307.entries.length === 272 && disk1.id === 'i313' && disk1.name === '新物品 1' && disk1.category === '怀旧潮玩' && disk1.glyph === 'custom_icon_1' && disk1.accent === '#6FA8A0' && disk1.sub === '#3F6F68', '增删流程：保存落盘 catalog 49 条（新行在第 2 位 i313 / 3★ / category=所属类别 zh 怀旧潮玩 / glyph 唯一占位 / 默认 accent-sub） / localization 272 条');
    check(Object.keys(disk1).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub,icon' && disk1.icon === newIcon1, '增删流程：catalog.json 写入 icon 且字段顺序为 9 基础字段后第 10 位 icon（data:image/png;base64,...）');
    check(loc307.entries.some(function (e) { return e.key === 'custom_1' && e.zh === '新物品 1' && e.en === 'New Item 1'; }) && loc307.entries.some(function (e) { return e.key === 'custom_2'; }) && !loc307.entries.some(function (e) { return e.key === 'custom_3' || e.zh === '新类别 1'; }), '增删流程：localization 272 条含 custom_1 名称 / custom_2 描述绑定词条，无类别词条');
    await page.click('#btn-reload');
    await waitFn(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, null, 15000);
    await sleep(250);
    inf = await info();
    const reloaded = await page.evaluate(function () {
      const s = window.__configEditor.getState(); const el = document.querySelector('.glyph-preview[data-index="1"]');
      return { icon: s.items[1].icon || '', tag: el ? el.tagName : '', src: el ? (el.getAttribute('src') || '').slice(0, 30) : '', diff: window.__configEditor.getDiff().count, toast: document.getElementById('toast').textContent };
    });
    check(inf.items === 49 && inf.loc === 272 && inf.valOk === true && reloaded.icon === newIcon1 && reloaded.tag === 'IMG' && reloaded.src.indexOf('data:image/png;base64,') === 0 && reloaded.diff === 14,
      '增删流程：保存后重新载入 → 49 / 272 / icon 保留（重载后仍 img 预览）/ diff 14（相对未提交 HEAD）/ 校验通过');
    // 恢复图集 → 清空 icon、保存、重载
    await page.click('[data-action="clear-icon"][data-index="1"]');
    await sleep(240);
    check((await rowInfo(1)).icon === '' && (await page.$eval('.glyph-preview[data-index="1"]', function (el) { return el.tagName; })) === 'DIV' && (await info()).diff === 13 && (await evalText('#toast')).includes('已恢复 glyph 图集预览'), '增删流程：「恢复图集」→ icon 清空（diff 14→13），预览回到 div 图集背景');
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty()); }, null, 20000);
    await sleep(220);
    const cat49b = readJson(p.catalog);
    check(Object.keys(cat49b.items[1]).join(',') === 'id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub' && !('icon' in cat49b.items[1]), '增删流程：恢复图集并保存 → catalog 新行回到 10 字段（无 icon）');
    await page.click('#btn-reload');
    await waitFn(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, null, 15000);
    await sleep(220);
    check((await rowInfo(1)).icon === '' && (await page.$eval('.glyph-preview[data-index="1"]', function (el) { return el.tagName; })) === 'DIV', '增删流程：恢复图集后重新载入 → icon 为空、图集预览（div）');

    // 删除新增行（右侧删除按钮）→ 回 48 / 304 → 保存重载
    await page.click('[data-action="delete-item"][data-index="1"]');
    await waitRows(48);
    inf = await info();
    check(inf.items === 48 && inf.loc === 270 && inf.bound === 112 && inf.generic === 158 && inf.valOk === true && inf.diff === 0, '增删流程：点新增行「删除」→ 48 件 / loc 272→270（清理独占 custom_1/2）/ 校验通过 / diff 回到 0');
    check(inf.keys.indexOf('custom_1') < 0 && inf.keys.indexOf('custom_2') < 0 && (await evalText('#toast')).includes('已删除物品 i313'), '增删流程：删除后独占自定义词条已清理，toast 提示已删除物品 i313');
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('物品 48') && !window.__configEditor.isDirty()); }, null, 20000);
    await sleep(220);
    check(readJson(p.catalog).items.length === 48 && readJson(p.localization).entries.length === 270, '增删流程：删除后保存落盘回到 48 件 / 270 条');
    await page.click('#btn-reload');
    await waitFn(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, null, 15000);
    await sleep(220);
    check((await info()).items === 48 && (await evalText('#count-items')) === '48', '增删流程：删除后重新载入 → 48 件 / 页签 48');

    // ===================== 右键菜单关闭方式（Esc / 点击外部 / 滚动 / 切页） =====================
    await openRowMenu(0);
    await page.keyboard.press('Escape');
    await sleep(140);
    check((await menuHidden()) === true, '增删流程：右键菜单按 Esc 关闭');
    await openRowMenu(0);
    await page.click('#table-title');
    await sleep(140);
    check((await menuHidden()) === true, '增删流程：右键菜单点击外部关闭');
    await openRowMenu(0);
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = Math.min(40, el.scrollWidth); });
    await sleep(200);
    check((await menuHidden()) === true, '增删流程：右键菜单在表格滚动时关闭');
    await page.$eval('#table-scroll', function (el) { el.scrollLeft = 0; });
    await sleep(100);
    await openRowMenu(0);
    await page.click('#tab-upgrades');
    await sleep(250);
    check((await menuHidden()) === true && (await page.$eval('#tab-upgrades', function (el) { return el.classList.contains('is-active'); })) === true, '增删流程：右键菜单在切页签时关闭');
    await clickTab('items', 48);
    // 视口边缘 clamp（直接派发 contextmenu 到行号，坐标靠近右下）
    const clamped = await page.evaluate(function () {
      const td = document.querySelector('td.row-num[data-row-num="0"]');
      td.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: window.innerWidth - 3, clientY: window.innerHeight - 3 }));
      const r = document.getElementById('row-context-menu').getBoundingClientRect();
      return { hidden: document.getElementById('row-context-menu').hidden, left: r.left, top: r.top, right: r.right, bottom: r.bottom, iw: window.innerWidth, ih: window.innerHeight };
    });
    check(clamped.hidden === false && clamped.left >= 0 && clamped.top >= 0 && clamped.right <= clamped.iw && clamped.bottom <= clamped.ih, '增删流程：右键菜单靠近视口右下角时仍被限制在视口内', JSON.stringify(clamped));
    await page.keyboard.press('Escape');
    await sleep(120);

    // 「插入到最后一行」
    await openRowMenu(0);
    await page.click('#ctx-row-append');
    await waitRows(49);
    const last = await rowInfo(48);
    check(last && last.id === 'i313' && last.rarity === 3 && last.basePrice === 10205 && last.glyph === 'custom_icon_1' && last.nameKey === 'custom_1' && last.descKey === 'custom_2' && last.categoryId === 'cat_001' && (await info()).diff === 13,
      '增删流程：右键「插入到最后一行」→ 新行追加到末尾 index=48（i313 / 3★ / 10205 / glyph=custom_icon_1 / custom_1-2 / 默认类别 cat_001；diff 13）');
    // 再追加一行 → glyph 占位必须递增且唯一
    await page.evaluate(function () { document.querySelector('td.row-num[data-row-num="0"]').scrollIntoView({ block: 'center' }); });
    await sleep(180);
    await openRowMenu(0);
    await page.click('#ctx-row-append');
    await waitRows(50);
    const last2 = await rowInfo(49);
    check(last2 && last2.id === 'i314' && last2.rarity === 3 && last2.basePrice === 10206 && last2.glyph === 'custom_icon_2' && last2.nameKey === 'custom_3' && last2.descKey === 'custom_4' && last2.categoryId === 'cat_001' && (await info()).loc === 274 && (await info()).diff === 28,
      '增删流程：再次「插入到最后一行」→ 新行 i314 / 3★ / 10206 / glyph=custom_icon_2 递增唯一 / custom_3-4（两行 diff 28 / loc 274）', JSON.stringify(last2));
    let dlg = await reloadClean();
    check(dlg === 1 && (await info()).items === 48 && (await info()).diff === 0, '增删流程：放弃两次插入到末尾的修改并重新载入 → 回 48 件 / diff 0');

    // ===================== v0.2.9：混合修改行 + 新增行 + 删除行 → 同一 DT 网格 3 行、10 列并集、缺列 —、旧/新值 =====================
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '4670', ['input', 'change']);
    await setVal('[data-table="items"][data-index="0"][data-field="glyph"]', 'cat', ['input']);
    check((await info()).diff === 2, '增删流程（DT 混合前置）：i301 改 basePrice 4660→4670 + glyph cassette→cat → diff 2（同一行两格）');
    await page.click('#btn-add-item');
    await waitRows(49);
    check((await info()).diff === 15, '增删流程（DT 混合前置）：再新增 i313 新物品 1（9 原生 + 4 绑定）→ diff 15');
    await page.click('[data-action="delete-item"][data-index="1"]');
    await waitRows(48);
    check((await info()).diff === 28, '增删流程（DT 混合前置）：再删除 i302 蓝釉招财猫（9 原生 + 4 绑定）→ diff 28 = 3 条原生记录（修改 i301 / 新增 i313 / 删除 i302）');
    await page.click('#btn-open-commit');
    await sleep(240);
    const mixModal = await page.evaluate(function () {
      const table = document.querySelector('#commit-diff-grid table.commit-diff-table');
      const trs = table ? Array.from(table.querySelectorAll('tbody tr.commit-diff-row')) : [];
      function readRow(r) {
        const dash = Array.from(r.querySelectorAll('td.commit-diff-cell.is-empty'));
        const news = {}, olds = {};
        r.querySelectorAll('td.commit-diff-cell').forEach(function (td) {
          const n = td.querySelector('.commit-diff-new'), o = td.querySelector('.commit-diff-old');
          if (n) news[td.dataset.field] = n.textContent;
          if (o) olds[td.dataset.field] = o.textContent;
        });
        return {
          kind: r.dataset.diffKind, badge: (r.querySelector('.commit-diff-kind') || {}).textContent || '',
          label: r.querySelector('.commit-diff-rowlabel').textContent,
          cells: r.querySelectorAll('td.commit-diff-cell').length, empty: dash.length,
          dashes: dash.map(function (td) { return td.dataset.field + '=' + td.textContent.trim(); }),
          news: r.querySelectorAll('.commit-diff-new').length, olds: r.querySelectorAll('.commit-diff-old').length,
          deletedNotes: r.querySelectorAll('.commit-diff-deleted-note').length, newMap: news, oldMap: olds
        };
      }
      return {
        leftGroups: Array.from(document.querySelectorAll('#commit-table-list .commit-table-item')).map(function (g) { return g.dataset.commitGroup + ':' + g.querySelector('.commit-table-count').textContent; }).join(','),
        title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent,
        bound: document.getElementById('commit-diff-note').dataset.boundCount, note: document.getElementById('commit-diff-note').textContent,
        headers: table ? Array.from(table.querySelectorAll('thead th.commit-diff-col')).map(function (th) { return th.dataset.field; }).join(',') : '',
        rows: trs.map(readRow)
      };
    });
    check(mixModal.leftGroups === 'items:3 行 · 10 列' && mixModal.title === '物品表' && mixModal.summary === '3 行 · 10 列' && mixModal.bound === '8' &&
      mixModal.note.includes('另有 8 个绑定本地化格随表提交（不在网格重复显示）') &&
      mixModal.headers === 'id,rarity,name,nameEn,categoryId,basePrice,desc,descEn,glyph' && mixModal.rows.length === 3 &&
      mixModal.rows.map(function (r) { return r.kind + ':' + r.badge + ':' + r.label; }).join(' | ') === 'changed:修改:i301 · 复古游戏卡带 | added:新增:i313 · 新物品 1 | deleted:删除:i302 · 蓝釉招财猫',
      '增删流程（DT 混合）：同一物品表网格 3 条数据行 = 修改 i301 / 新增 i313 / 删除 i302；左栏 3 行 · 10 列；列并集 10 个原生列（categoryId 代替旧 category/categoryEn）；绑定 8 格仅 header 提示', JSON.stringify(mixModal).slice(0, 900));
    const mr = mixModal.rows;
    check(mr[0].cells === 9 && mr[0].empty === 7 && mr[0].news === 2 && mr[0].olds === 2 && mr[0].newMap.basePrice === '4670' && mr[0].oldMap.basePrice.indexOf('旧：4660') === 0 &&
      mr[0].newMap.glyph === 'cat' && mr[0].oldMap.glyph.indexOf('旧：cassette') === 0 && mr[0].dashes.indexOf('name=—') >= 0 && mr[0].dashes.indexOf('descEn=—') >= 0,
      '增删流程（DT 混合修改行）：10 列中只 2 个改动格（basePrice 旧 4660→新 4670 / glyph 旧 cassette→新 cat）；其余 8 列显示 —（含 name=— / descEn=—）', JSON.stringify(mr[0]));
    check(mr[1].cells === 9 && mr[1].news === 9 && mr[1].olds === 0 && mr[1].empty === 0 && mr[1].newMap.name === '新物品 1' && mr[1].newMap.glyph === 'custom_icon_1' && mr[1].newMap.basePrice === '10205' && mr[1].newMap.categoryId === '怀旧潮玩',
      '增删流程（DT 混合新增行）：10 列全部是新增新值（新物品 1 / custom_icon_1 / 10205 / 类别 cat_001 显示为怀旧潮玩），没有旧值或 —');
    check(mr[2].cells === 9 && mr[2].news === 0 && mr[2].olds === 9 && mr[2].deletedNotes === 9 && mr[2].empty === 0 && mr[2].oldMap.name.indexOf('旧：蓝釉招财猫') === 0 && mr[2].oldMap.id.indexOf('旧：i302') === 0,
      '增删流程（DT 混合删除行）：i302 仅 1 行 10 列，全部显示「旧：…」旧值 + 已删除（不显示新值），不再按字段拆成很多行');
    await page.keyboard.press('Escape');
    await sleep(150);
    check((await page.$eval('#commit-modal', function (el) { return el.hidden; })) === true, '增删流程（DT 混合）：Esc 关闭弹窗');
    dlg = await reloadClean();
    check(dlg === 1 && (await info()).items === 48 && (await info()).diff === 0, '增删流程（DT 混合）：放弃混合行修改重新载入 → 回 48 件 / diff 0');

    // ===================== 删除原 48 件之一 i301（操作列按钮）→ 保存 / 重载 / 弹窗「删除」标记 =====================
    await page.click('[data-action="delete-item"][data-index="0"]');
    await waitRows(47);
    inf = await info();
    check(inf.items === 47 && inf.loc === 268 && inf.bound === 110 && inf.generic === 158 && inf.valOk === true && inf.diff === 13, '增删流程：删除原 48 件之一 i301（操作列按钮）→ 47 件 / loc 270→268（清理独占名称/描述 2 条）/ 校验通过 / diff 13', JSON.stringify({ items: inf.items, loc: inf.loc, diff: inf.diff }));
    check(inf.keys.indexOf('复古游戏卡带') < 0 && inf.keys.indexOf('复古游戏卡带') < 0 && (await rowInfo(0)).id === 'i302' && (await evalText('#toast')).includes('已删除物品 i301') && (await page.evaluate(function () { return window.__configEditor.getState().categories.some(function (c) { return c.id === 'cat_001'; }); })) === true, '增删流程：i301 独占绑定词（复古游戏卡带 / 描述）被清理；类别表 cat_001 保留；下一行 i302 顶到 index 0；toast 提示');
    await page.click('#btn-open-commit');
    await sleep(220);
    const delModal = await page.evaluate(function () {
      const item = document.querySelector('#commit-table-list .commit-table-item');
      const table = document.querySelector('#commit-diff-grid table.commit-diff-table');
      const tw = Array.from(table ? table.querySelectorAll('tbody tr.commit-diff-row') : []);
      const r = tw[0];
      return {
        groups: Array.from(document.querySelectorAll('#commit-table-list .commit-table-item')).map(function (x) { return x.dataset.commitGroup; }).join(','),
        left: item ? item.querySelector('.commit-table-count').textContent.trim() : '',
        title: document.getElementById('commit-diff-title').textContent, summary: document.getElementById('commit-diff-summary').textContent,
        note: document.getElementById('commit-diff-note').textContent, bound: document.getElementById('commit-diff-note').dataset.boundCount,
        rows: tw.length, cols: table ? table.querySelectorAll('thead th.commit-diff-col').length : 0,
        kind: r ? r.dataset.diffKind : '', badge: r ? (r.querySelector('.commit-diff-kind') || {}).textContent : '',
        label: r ? r.querySelector('.commit-diff-rowlabel').textContent : '', oldCount: r ? r.querySelectorAll('.commit-diff-old').length : 0,
        newCount: r ? r.querySelectorAll('.commit-diff-new').length : 0, deletedNotes: r ? r.querySelectorAll('.commit-diff-deleted-note').length : 0,
        text: r ? r.textContent : '', oldChanges: document.querySelectorAll('#commit-modal .commit-change').length
      };
    });
    check(delModal.groups === 'items' && delModal.left === '1 行 · 10 列' && delModal.title === '物品表' && delModal.summary === '1 行 · 10 列' && delModal.bound === '4' &&
      delModal.note.includes('另有 4 个绑定本地化格随表提交（不在网格重复显示）') && delModal.rows === 1 && delModal.cols === 9 &&
      delModal.kind === 'deleted' && delModal.badge === '删除' && delModal.label === 'i301 · 复古游戏卡带' && delModal.oldCount === 9 && delModal.newCount === 0 &&
      delModal.deletedNotes === 9 && delModal.text.includes('i301') && delModal.text.includes('复古游戏卡带') && delModal.oldChanges === 0,
      '增删流程：删除 i301 后打开提交弹窗：仅物品表组 1 行 · 10 列（原生删除 10 格 + 4 格绑定随表，不重复成 14 行）；行首「删除」徽标 + 旧值 + 已删除，不出现在本地化文本组', JSON.stringify(delModal));
    await page.click('#btn-cancel-commit');
    await sleep(160);
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('物品 47') && !window.__configEditor.isDirty()); }, null, 20000);
    await sleep(220);
    check(readJson(p.catalog).items.length === 47 && readJson(p.localization).entries.length === 268, '增删流程：删除 i301 保存落盘 catalog 47 / localization 268');
    await page.click('#btn-reload');
    await waitFn(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, null, 15000);
    await sleep(220);
    inf = await info();
    check(inf.items === 47 && inf.loc === 268 && inf.valOk === true && (await evalText('#count-items')) === '47' && inf.keys.indexOf('复古游戏卡带') < 0, '增删流程：删除 i301 后重新载入 → 47 件 / 268 条 / 校验通过 / 独占绑定词已不在 localization');
    // 通过弹窗提交删除（只选 items）
    await page.click('#btn-open-commit');
    await sleep(200);
    await setVal('#commit-message', '配表更新 · 浏览器提交删除 i301', ['input']);
    await page.click('#btn-commit');
    await waitFn(function () { return document.getElementById('commit-modal').hidden === true && window.__configEditor.getDiff().count === 0; }, null, 25000);
    await sleep(250);
    const headAfterDel = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    const hCatDel = gitShowJson(repo, DATA_RELS[0]), hLocDel = gitShowJson(repo, DATA_RELS[2]);
    check(hCatDel.items.length === 47 && !hCatDel.items.some(function (it) { return it.id === 'i301'; }) && hLocDel.entries.length === 268 && !hLocDel.entries.some(function (e) { return e.key === '复古游戏卡带'; }) &&
      JSON.stringify(gitShowJson(repo, DATA_RELS[1])) === JSON.stringify(ctx.cfg), '增删流程：弹窗提交删除 i301 → HEAD catalog 47 件 / localization 301 条（独占 loc 随 items 提交删除），config 仍基线');
    check((await count('#git-table-list .git-table-btn')) === 0 && (await evalText('#git-empty')).includes('与 HEAD 一致') && (await stateInfoVal(await info())) === true, '增删流程：提交删除后侧栏「与 HEAD 一致」、diff 0、校验通过');

    // ===================== 右键「删除该行」：共享类别行 i303（保留 潮流手办）→ 保存 / 重载 =====================
    const idx303 = await page.evaluate(function () { return window.__configEditor.getState().items.findIndex(function (it) { return it.id === 'i303'; }); });
    await openRowMenu(idx303);
    await page.click('#ctx-row-delete');
    await waitRows(46);
    inf = await info();
    const row402 = await page.evaluate(function () { const s = window.__configEditor.getState(); const r = s.items.filter(function (it) { return it.id === 'i402'; })[0]; return r ? { categoryId: r.categoryId, category: window.ConfigCore.getCategoryZhForId(s, r.categoryId), cat003: window.ConfigCore.getCategoryById(s, 'cat_003') } : null; });
    check(inf.items === 46 && inf.loc === 266 && inf.valOk === true && inf.diff === 13 && inf.keys.indexOf('潮流手办') < 0 && row402 && row402.category === '潮流手办' && row402.categoryId === 'cat_003' && row402.cat003 && row402.cat003.zh === '潮流手办' && row402.cat003.en === 'Designer Toys',
      '增删流程：右键「删除该行」删 i303 → 46 件，localization 268→266（只删独占名称+描述，无类别 loc）；类别表 cat_003 潮流手办/Designer Toys 保留且 i402 categoryId 仍 cat_003；diff 13', JSON.stringify({ items: inf.items, loc: inf.loc, diff: inf.diff, row402: row402 }));
    check(inf.keys.indexOf('海盐汽水盲盒') < 0, '增删流程：被删 i303 的独占名称 海盐汽水盲盒 已清理');
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('物品 46') && !window.__configEditor.isDirty()); }, null, 20000);
    await sleep(220);
    await page.click('#btn-reload');
    await waitFn(function () { return document.getElementById('toast').textContent.includes('已重新从磁盘载入三份配置表'); }, null, 15000);
    await sleep(220);
    inf = await info();
    check(inf.items === 46 && inf.loc === 266 && inf.valOk === true && (await page.evaluate(function () { return window.__configEditor.getState().categories.some(function (c) { return c.id === 'cat_003' && c.zh === '潮流手办'; }); })) === true && inf.diff === 13, '增删流程：删除共享类别行后保存 / 重载 → 46 件 / 266 条 / 类别表 cat_003 潮流手办 仍在 / 校验通过 / diff 13');

    // ===================== 删到 3★ 为空 → 校验错误「3★ 没有任何物品」、保存/提交禁用 → 重载恢复 =====================
    let removed = 0;
    for (let z = 0; z < 10; z++) {
      const beforeCount = (await info()).items;
      const r0 = await rowInfo(0);
      if (!r0 || r0.rarity !== 3) break;
      await openRowMenu(0);
      await page.click('#ctx-row-delete');
      await waitRows(beforeCount - 1);
      removed++;
    }
    check(removed === 10 && (await info()).items === 36, '增删流程：继续右键删除剩余 10 件 3★ 物品 → 36 件（3★ 为 0 件）');
    const zeroInfo = await page.evaluate(function () {
      const v = window.__configEditor.getValidation();
      return { ok: v.ok, msgs: v.errors.map(function (e) { return e.message; }), saveDisabled: document.getElementById('btn-save').disabled, commitDisabled: document.getElementById('btn-open-commit').disabled, countText: document.getElementById('validation-count').textContent };
    });
    check(zeroInfo.ok === false && zeroInfo.msgs.some(function (m) { return m.indexOf('3★ 没有任何物品') >= 0; }) && zeroInfo.saveDisabled === true && zeroInfo.commitDisabled === true && zeroInfo.countText.includes('项错误'),
      '增删流程：删光 3★ 物品 → 校验错误「3★ 没有任何物品」，保存 / 提交按钮禁用（不可保存，直到加回或改星）', JSON.stringify({ countText: zeroInfo.countText, msgs: zeroInfo.msgs.slice(0, 2) }));
    dlg = await reloadClean();
    check(dlg === 1 && (await info()).items === 46 && (await info()).valOk === true && (await info()).diff === 13, '增删流程：放弃删空星修改并重新载入 → 恢复 46 件 / 校验通过 / diff 13');

    check(pageErrors.length === 0, '增删流程：无 pageerror / console error / 失败请求', pageErrors.slice(0, 5).join(' | '));
    notes.push('增删流程浏览器截图：browser-row-context-menu.png（共 ' + shotsCount + ' 张）');
  } catch (e) {
    check(false, '浏览器物品右键菜单流程异常', e && e.stack ? e.stack.split('\n').slice(0, 6).join(' | ') : String(e));
    try {
      if (browser) {
        const pages = await browser.pages();
        if (pages && pages[0]) { fs.mkdirSync(EVIDENCE_DIR, { recursive: true }); await pages[0].screenshot({ path: path.join(EVIDENCE_DIR, 'browser-items-failure.png') }); }
      }
    } catch (e2) { /* ignore */ }
  } finally {
    try { if (browser) await browser.close(); } catch (e) { /* ignore */ }
    await stopServer(server);
  }
}

// ======================= 5c. 无头浏览器：表级 / 单元格右键回退（v0.2.10） =======================

async function browserRevertFlow(tmpBase, ctx) {
  section('5c. 无头浏览器回退（mock AI）：侧栏逻辑表右键一键回退 / 可编辑单元格右键回退 / 新增行整行移除 / 保存与再次提交');
  if (NO_BROWSER) { skip('无头浏览器回退流程', '命令行指定 --no-browser'); return; }
  const puppeteer = loadPuppeteer();
  if (!puppeteer) { skip('无头浏览器回退流程', '找不到 puppeteer（可设置 PUPPETEER_MODULE）'); return; }
  const chromePath = findChrome();
  if (!chromePath) { skip('无头浏览器回退流程', '找不到 Chrome/Edge（可设置 CHROME_PATH）'); return; }

  const repo = makeCurrentSchemaGitRepo(tmpBase, 'browser-revert-repo');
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
    page.on('requestfailed', function (req) { pageErrors.push('requestfailed: ' + req.url()); });
    page.on('dialog', async function (dialog) { try { await dialog.accept(); } catch (e) { /* ignore */ } });

    const evalText = async function (selector) { return page.$eval(selector, function (el) { return el.textContent.trim(); }); };
    const setVal = async function (selector, value, events) {
      await page.$eval(selector, function (el, v, evs) { el.focus(); el.value = v; for (const type of evs) el.dispatchEvent(new Event(type, { bubbles: true })); }, value, events || ['input']);
      await sleep(180);
    };
    const clickTab = async function (tab, rows) {
      await page.click('#tab-' + tab);
      await page.waitForFunction(function (expected) { return document.querySelectorAll('#table-host tbody tr').length === expected; }, { timeout: 8000 }, rows);
      await sleep(150);
    };
    const waitFn = async function (fn, arg, timeout) { await page.waitForFunction(fn, { timeout: timeout || 15000 }, arg); await sleep(140); };
    const waitRows = async function (n) { await page.waitForFunction(function (expected) { return document.querySelectorAll('#table-host tbody tr').length === expected; }, { timeout: 8000 }, n); await sleep(160); };
    const stateInfo = async function () {
      return page.evaluate(function () {
        const s = window.__configEditor.getState(), d = window.__configEditor.getDiff(), gc = window.__configEditor.getLogicalGroups().groups, counts = {};
        gc.forEach(function (g) { counts[g.id] = g.count; });
        return { count: d.count, counts: counts, items: s.items.length, loc: s.loc.length, dirty: window.__configEditor.isDirty(), valOk: window.__configEditor.getValidation().ok };
      });
    };
    const sidebarTables = async function () { return page.$$eval('#git-table-list .git-table-btn', function (els) { return els.map(function (e) { return e.dataset.gitTable; }); }); };
    const snap = async function (name) {
      fs.mkdirSync(EVIDENCE_DIR, { recursive: true });
      const file = path.join(EVIDENCE_DIR, name);
      await page.screenshot({ path: file });
      browserEvidence.push(path.relative(ROOT, file).replace(/\\/g, '/'));
    };
    const openTableMenu = async function (id) { await page.click('#git-table-list .git-table-btn[data-git-table="' + id + '"]', { button: 'right' }); await sleep(180); };
    const scrollIntoCenter = async function (selector) { await page.$eval(selector, function (el) { el.scrollIntoView({ block: 'center', inline: 'center' }); }); await sleep(240); };
    const rightClickCell = async function (selector) { await scrollIntoCenter(selector); await page.click(selector, { button: 'right' }); await sleep(180); };
    const count = async function (selector) { return page.$$eval(selector, function (els) { return els.length; }); };
    const tableMenuInfo = async function () {
      return page.evaluate(function () {
        const m = document.getElementById('git-table-context-menu'), r = m.getBoundingClientRect();
        return { hidden: m.hidden, text: m.textContent, target: document.getElementById('git-table-revert-target').textContent, btn: document.getElementById('ctx-git-table-revert').textContent,
          rect: { left: r.left, top: r.top, right: r.right, bottom: r.bottom, vw: window.innerWidth, vh: window.innerHeight },
          others: { en: document.getElementById('en-context-menu').hidden, row: document.getElementById('row-context-menu').hidden, cell: document.getElementById('cell-revert-menu').hidden } };
      });
    };
    const cellMenuInfo = async function () {
      return page.evaluate(function () {
        const m = document.getElementById('cell-revert-menu'), r = m.getBoundingClientRect();
        return { hidden: m.hidden, target: document.getElementById('cell-revert-target').textContent, btn: document.getElementById('ctx-cell-revert').textContent,
          rect: { left: r.left, top: r.top, right: r.right, bottom: r.bottom, vw: window.innerWidth, vh: window.innerHeight },
          enHidden: document.getElementById('en-context-menu').hidden, rowHidden: document.getElementById('row-context-menu').hidden, gitHidden: document.getElementById('git-table-context-menu').hidden };
      });
    };

    await page.goto(server.url, { waitUntil: 'domcontentloaded', timeout: 20000 });
    await page.waitForSelector('body[data-ready="true"]', { timeout: 20000 });
    await sleep(300);
    check((await stateInfo()).count === 0 && (await stateInfo()).valOk === true && (await sidebarTables()).length === 0, '回退流程：初始 baseline diff=0、校验通过、侧栏无变更表');

    // ===================== ① 表级右键回退：改物品/强化/星级/通用 loc + 新增物品一行 =====================
    await setVal('[data-table="items"][data-index="0"][data-field="name"]', '复古游戏卡带·表回退', ['change']);
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '4677', ['input', 'change']);
    await clickTab('upgrades', 6);
    await setVal('[data-table="upgrades"][data-index="0"][data-field="name"]', '巨型钛金爪·表回退', ['change']);
    await setVal('[data-table="upgrades"][data-index="0"][data-field="step"]', '0.07', ['input']);
    await clickTab('rarities', 4);
    await setVal('[data-table="rarities"][data-index="0"][data-field="accent"]', '#aa22cc', ['input']);
    await setVal('[data-table="rarities"][data-index="0"][data-field="baseWeight"]', '80', ['input']);
    await clickTab('localization', 158);
    const startIdx = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '开始游戏'; }); });
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="zh"]', '开始游戏·表回退', ['change']);
    await setVal('[data-table="localization"][data-index="' + startIdx + '"][data-field="en"]', 'Start Game Table Revert', ['input']);
    await clickTab('items', 48);
    await page.click('#btn-add-item');
    await waitRows(49);
    const sc0 = await stateInfo();
    check(sc0.count === 23 && sc0.items === 49 && sc0.loc === 272 && sc0.counts.items === 16 && sc0.counts.upgrades === 3 && sc0.counts.rarities === 2 && sc0.counts.localization === 2 && sc0.counts.consumables === 0,
      '回退流程前置：改物品 name+basePrice、强化 name+step、星级 accent+baseWeight、通用 loc zh+en、新增物品 1 行 → diff 23（items 16 / upgrades 3 / rarities 2 / loc 2），49 件 / 272 loc', JSON.stringify(sc0));
    check((await sidebarTables()).join(',') === 'items,upgrades,rarities,localization' && (await evalText('#git-change-count')) === '23', '回退流程前置：侧栏只列有变更的 4 张逻辑表（items,upgrades,rarities,localization），计数 23');

    await openTableMenu('upgrades');
    const tm0 = await tableMenuInfo();
    check(tm0.hidden === false && tm0.btn.includes('一键回退「强化表」到 HEAD') && tm0.target.includes('强化表 · 3 项变更') && tm0.others.en && tm0.others.row && tm0.others.cell &&
      tm0.rect.left >= 4 && tm0.rect.top >= 4 && tm0.rect.right <= tm0.rect.vw && tm0.rect.bottom <= tm0.rect.vh,
      '表级右键：侧栏「强化表」→ #git-table-context-menu 显示「↩ 一键回退『强化表』到 HEAD」+ 该表 3 项变更提示；菜单在视口内且不误触其他菜单', JSON.stringify(tm0));
    await page.keyboard.press('Escape'); await sleep(120);
    check((await tableMenuInfo()).hidden === true, '表级右键：Esc 关闭 #git-table-context-menu');
    await openTableMenu('upgrades'); await page.click('#table-hint'); await sleep(140);
    check((await tableMenuInfo()).hidden === true, '表级右键：点击外部关闭 #git-table-context-menu');
    await openTableMenu('upgrades');
    await page.evaluate(function () { window.dispatchEvent(new Event('scroll')); }); await sleep(140);
    check((await tableMenuInfo()).hidden === true, '表级右键：滚动关闭 #git-table-context-menu');
    await openTableMenu('upgrades'); await page.click('#tab-rarities'); await sleep(180);
    check((await tableMenuInfo()).hidden === true && (await page.$eval('#tab-rarities', function (el) { return el.classList.contains('is-active'); })), '表级右键：切页签关闭 #git-table-context-menu');
    await clickTab('items', 49);
    // 视口右下贴边 clamp：直接派发 contextmenu 到表项
    await page.evaluate(function () {
      const btn = document.querySelector('#git-table-list .git-table-btn[data-git-table="upgrades"]');
      btn.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: window.innerWidth - 2, clientY: window.innerHeight - 2 }));
    });
    await sleep(160);
    const tmClamp = await tableMenuInfo();
    check(tmClamp.hidden === false && tmClamp.rect.left >= 4 && tmClamp.rect.top >= 4 && tmClamp.rect.right <= tmClamp.rect.vw && tmClamp.rect.bottom <= tmClamp.rect.vh,
      '表级右键：靠视口右下边缘的菜单位置被 clamp 回视口内（不溢出）', JSON.stringify(tmClamp.rect));
    await page.keyboard.press('Escape'); await sleep(120);
    await openTableMenu('upgrades');
    await snap('browser-table-revert-menu.png');
    await page.click('#ctx-git-table-revert');
    await waitFn(function () { const g = window.__configEditor.getLogicalGroups().groups.filter(function (x) { return x.id === 'upgrades'; })[0]; return g && g.count === 0; }, null, 5000);
    await sleep(200);
    const sA1 = await stateInfo();
    const a1 = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { upName: C.getZhForKey(s, '巨型钛金爪'), upEn: C.getEnForKey(s, '巨型钛金爪'), upStep: String(s.upgrades[0].step), itemName: C.getZhForKey(s, '复古游戏卡带'), itemPrice: String(s.items[0].basePrice), locLen: s.loc.length, custom1: !!C.getEntryByKey(s, 'custom_1'), gzh: C.getZhForKey(s, '开始游戏'), gen: C.getEnForKey(s, '开始游戏'), rarAccent: String(s.rarities[0].accent).toUpperCase(), rarWeight: String(s.rarities[0].baseWeight) }; });
    check(sA1.count === 20 && sA1.counts.items === 16 && sA1.counts.upgrades === 0 && sA1.counts.rarities === 2 && sA1.counts.localization === 2 && sA1.valOk === true,
      '表级回退强化表 → 仅 upgrades 3 项归零（总 diff 23→20）；items 16 / rarities 2 / localization 2 保留；校验通过', JSON.stringify(sA1));
    check(a1.upName === '巨型钛金爪' && a1.upEn === 'Giant Titanium Claw' && a1.upStep === '0.05' && a1.itemName === '复古游戏卡带·表回退' && a1.itemPrice === '4677' && a1.locLen === 272 && a1.custom1 === true &&
      a1.gzh === '开始游戏·表回退' && a1.gen === 'Start Game Table Revert' && a1.rarAccent === '#AA22CC' && a1.rarWeight === '80',
      '表级回退强化表：强化 name/nameEn 绑定 loc 与 step 全回 baseline（0.05）；物品修改 / 新增物品 / 星级 / 通用 loc 均保留', JSON.stringify(a1));
    check((await evalText('#toast')).includes('已回退 强化表 的 3 项更改到 HEAD') && (await sidebarTables()).join(',') === 'items,rarities,localization', '表级回退强化表：toast「已回退 强化表 的 3 项更改到 HEAD」；侧栏移除强化表（剩 items,rarities,localization）');
    await clickTab('upgrades', 6);
    check((await page.$eval('[data-table="upgrades"][data-index="0"][data-field="name"]', function (el) { return el.value; })) === '巨型钛金爪' && (await page.$eval('[data-table="upgrades"][data-index="0"][data-field="step"]', function (el) { return el.value; })) === '0.05',
      '表级回退强化表：重渲染后 DOM 显示 baseline（name 巨型钛金爪 / step 0.05）');
    await clickTab('items', 49);

    // ② 回退强化表后保存：只落盘该表 baseline，其他表保留；可再次提交（稍后）
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty() && document.getElementById('btn-reload').disabled === false); }, null, 20000);
    await sleep(220);
    const diskCfg1 = readJson(p.config), diskCat1 = readJson(p.catalog), diskLoc1 = readJson(p.localization);
    check(diskCfg1.upgrades[0].name === ctx.cfg.upgrades[0].name && String(diskCfg1.upgrades[0].step) === '0.05' && diskCat1.items.length === 49 && diskCat1.items[0].basePrice === 4677 && diskCat1.items[0].name === '复古游戏卡带·表回退' &&
      String(diskCfg1.rarities[0].accent).toUpperCase() === '#AA22CC' && String(diskCfg1.rarities[0].baseWeight) === '80' &&
      locEntryOf(diskLoc1, '开始游戏').en === 'Start Game Table Revert' && diskLoc1.entries.length === 272,
      '回退强化表后保存：磁盘 upgrades 回到 baseline（巨型钛金爪 / 0.05），其他表修改仍落盘（items 49 件/4677、星级 #AA22CC/80、通用 loc 修改）');
    const savedInfo = await stateInfo();
    check(savedInfo.count === 20 && savedInfo.dirty === false && (await page.$eval('#btn-open-commit', function (el) { return el.disabled; })) === false, '回退强化表后保存：diff 仍 20（未提交），与磁盘一致，提交按钮可用（可再次提交）');

    // 再回退物品表（含新增行 / 绑定 loc / 保留星级 & 通用 loc）
    await openTableMenu('items');
    const tmItems = await tableMenuInfo();
    check(tmItems.hidden === false && tmItems.btn.includes('一键回退「物品表」到 HEAD') && tmItems.target.includes('物品表 · 16 项变更'), '表级右键物品表：提示「物品表 · 16 项变更」+ 回退按钮', JSON.stringify(tmItems));
    await page.click('#ctx-git-table-revert');
    await waitFn(function () { const g = window.__configEditor.getLogicalGroups().groups.filter(function (x) { return x.id === 'items'; })[0]; return g && g.count === 0; }, null, 5000);
    await sleep(200);
    const sA2 = await stateInfo();
    const a2 = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { itemName: C.getZhForKey(s, '复古游戏卡带'), itemPrice: String(s.items[0].basePrice), id: s.items[0].id, items: s.items.length, locLen: s.loc.length, custom1: !!C.getEntryByKey(s, 'custom_1'), gzh: C.getZhForKey(s, '开始游戏'), gen: C.getEnForKey(s, '开始游戏'), rarAccent: String(s.rarities[0].accent).toUpperCase(), rarWeight: String(s.rarities[0].baseWeight), payloadAccent: C.buildPayload(s).catalog.items[0].accent }; });
    check(sA2.count === 4 && sA2.counts.items === 0 && sA2.counts.upgrades === 0 && sA2.counts.rarities === 2 && sA2.counts.localization === 2 && sA2.items === 48 && sA2.loc === 270 && sA2.valOk === true,
      '表级回退物品表 → 48 件 / 270 loc、items 16 归零；仅剩 rarities 2 + localization 2 = 4（新增行移除，items 绑定 loc 清理）', JSON.stringify(sA2));
    check(a2.itemName === '复古游戏卡带' && a2.itemPrice === '4660' && a2.id === 'i301' && a2.items === 48 && a2.locLen === 270 && a2.custom1 === false && a2.gzh === '开始游戏·表回退' && a2.gen === 'Start Game Table Revert' && a2.rarAccent === '#AA22CC' && a2.rarWeight === '80' && String(a2.payloadAccent).toUpperCase() === '#AA22CC',
      '表级回退物品表：恢复 i301 baseline name/basePrice、移除新增行与 custom_1/2；星级修改 #AA22CC/80 与通用 loc 修改保留；catalog accent 派生自当前星级 #AA22CC', JSON.stringify(a2));
    check((await evalText('#toast')).includes('已回退 物品表 的 16 项更改到 HEAD') && (await sidebarTables()).join(',') === 'rarities,localization', '表级回退物品表：toast「已回退 物品表 的 16 项更改到 HEAD」；侧栏剩 rarities,localization');
    // 再回退星级表 → 保留通用 loc
    await openTableMenu('rarities');
    const tmRar = await tableMenuInfo();
    check(tmRar.hidden === false && tmRar.btn.includes('一键回退「星级表」到 HEAD') && tmRar.target.includes('星级表 · 2 项变更'), '表级右键星级表：提示「星级表 · 2 项变更」+ 回退按钮');
    await page.click('#ctx-git-table-revert');
    await waitFn(function () { const g = window.__configEditor.getLogicalGroups().groups.filter(function (x) { return x.id === 'rarities'; })[0]; return g && g.count === 0; }, null, 5000);
    await sleep(200);
    const sA3 = await stateInfo();
    const a3 = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { accent: String(s.rarities[0].accent).toUpperCase(), weight: String(s.rarities[0].baseWeight), payloadAccent: C.buildPayload(s).catalog.items[0].accent, gzh: C.getZhForKey(s, '开始游戏'), gen: C.getEnForKey(s, '开始游戏') }; });
    check(sA3.count === 2 && sA3.counts.rarities === 0 && sA3.counts.localization === 2 && a3.accent === '#6FA8A0' && a3.weight === '64' && String(a3.payloadAccent).toUpperCase() === '#6FA8A0' && a3.gzh === '开始游戏·表回退' && a3.gen === 'Start Game Table Revert' && (await sidebarTables()).join(',') === 'localization',
      '表级回退星级表：恢复 4 行 baseline（#6FA8A0 / 64），派生 accent 同步回 #6FA8A0；diff 2 只剩 localization；通用 loc 修改保留', JSON.stringify({ sA3, a3 }));
    check((await evalText('#toast')).includes('已回退 星级表 的 2 项更改到 HEAD'), '表级回退星级表：toast「已回退 星级表 的 2 项更改到 HEAD」');
    // 再回退本地化文本 → 全部归零
    await openTableMenu('localization');
    const tmLoc = await tableMenuInfo();
    check(tmLoc.hidden === false && tmLoc.btn.includes('一键回退「本地化文本」到 HEAD') && tmLoc.target.includes('本地化文本 · 2 项变更'), '表级右键本地化文本：提示「本地化文本 · 2 项变更」+ 回退按钮');
    await page.click('#ctx-git-table-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(200);
    const sA4 = await stateInfo();
    const a4 = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { gzh: C.getZhForKey(s, '开始游戏'), gen: C.getEnForKey(s, '开始游戏'), locLen: s.loc.length, items: s.items.length }; });
    check(sA4.count === 0 && sA4.counts.localization === 0 && a4.gzh === '开始游戏' && a4.gen === 'Start Game' && a4.locLen === 270 && a4.items === 48 && sA4.dirty === true && sA4.valOk === true,
      '表级回退本地化文本：通用 loc 2 项归 baseline（开始游戏 / Start Game），diff=0、270 loc / 48 件、校验通过；磁盘仍是上次保存版本所以 dirty=true（回退不写盘）', JSON.stringify({ sA4, a4 }));
    check((await sidebarTables()).length === 0 && (await page.$eval('#git-empty', function (el) { return el.hidden; })) === false && (await evalText('#git-empty')).includes('与 HEAD 一致') && (await evalText('#git-change-count')) === '0' && (await evalText('#toast')).includes('已回退 本地化文本 的 2 项更改到 HEAD'),
      '表级回退全部完成：侧栏无变更表 → 显示「与 HEAD 一致」，计数 0，toast「已回退 本地化文本 的 2 项更改到 HEAD」');
    // 落盘 baseline，然后做一次新修改并通过弹窗提交（回退后仍可再次提交 + 自动 push 回归）
    await page.click('#btn-save');
    await waitFn(function () { const el = document.getElementById('save-summary'); return !!(el && el.textContent.includes('已保存') && !window.__configEditor.isDirty() && document.getElementById('btn-reload').disabled === false); }, null, 20000);
    await sleep(200);
    const diskCat2 = readJson(p.catalog), diskCfg2 = readJson(p.config), diskLoc2 = readJson(p.localization);
    check(diskCat2.items.length === 48 && diskCat2.items[0].name === '复古游戏卡带' && diskCat2.items[0].basePrice === 4660 && String(diskCfg2.rarities[0].accent).toUpperCase() === '#6FA8A0' &&
      locEntryOf(diskLoc2, '开始游戏').en === 'Start Game' && diskLoc2.entries.length === 270,
      '回退后保存 baseline：catalog 48 件 / i301 4660、rarities #6FA8A0、开始游戏 en Start Game、270 loc 全部落盘；isDirty=false');
    const headBeforeReCommit = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '4665', ['input', 'change']);
    check((await stateInfo()).count === 1 && (await sidebarTables()).join(',') === 'items', '回退后再次修改：i301 basePrice 4660→4665 → diff 1，侧栏 items');
    await page.click('#btn-open-commit'); await sleep(240);
    check((await evalText('#commit-diff-title')) === '物品表' && (await evalText('#commit-diff-summary')) === '1 行 · 1 列', '回退后再次提交：弹窗默认预览物品表 1 行 · 1 列（basePrice）');
    await setVal('#commit-message', '配表更新 · 回退后再次提交', ['input']);
    await page.click('#btn-commit');
    await waitFn(function () { return document.getElementById('commit-modal').hidden === true && window.__configEditor.getDiff().count === 0; }, null, 25000);
    await sleep(250);
    const headAfterReCommit = runGitText(repo, ['rev-parse', 'HEAD']).stdout;
    const reToast = await evalText('#toast');
    check(headAfterReCommit !== headBeforeReCommit && runGitText(repo, ['log', '-1', '--format=%s', 'HEAD']).stdout === '配表更新 · 回退后再次提交' &&
      gitShowJson(repo, DATA_RELS[0]).items[0].basePrice === 4665 && runGitText(bareOf(repo), ['rev-parse', 'HEAD']).stdout === headAfterReCommit && reToast.includes('已提交并推送：'),
      '回退后再次提交成功：HEAD 前进、catalog basePrice 4665、toast「已提交并推送」、临时 bare remote 同步（自动 push 回归通过）', reToast);
    check((await stateInfo()).dirty === false && (await stateInfo()).valOk === true && (await sidebarTables()).length === 0, '再次提交后：与磁盘/HEAD 一致、校验通过、侧栏与 HEAD 一致');

    // ===================== ③ 单元格右键回退 =====================
    // 修改 i301 basePrice 与 nameEn 两格
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '4677', ['input', 'change']);
    await setVal('[data-table="items"][data-index="0"][data-field="nameEn"]', 'Changed Cell Name', ['input']);
    const scCell0 = await stateInfo();
    check(scCell0.count === 3 && scCell0.counts.items === 3, '单元格回退前置：i301 改 basePrice 4665→4677 + nameEn（原生+绑定 loc.en）→ items 3 项', JSON.stringify(scCell0));
    // 先测 cell 菜单贴右下边缘 clamp
    await page.evaluate(function () {
      const el = document.querySelector('[data-table="items"][data-index="0"][data-field="basePrice"]');
      el.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: window.innerWidth - 2, clientY: window.innerHeight - 2 }));
    });
    await sleep(160);
    const cmClamp = await cellMenuInfo();
    check(cmClamp.hidden === false && cmClamp.rect.left >= 4 && cmClamp.rect.top >= 4 && cmClamp.rect.right <= cmClamp.rect.vw && cmClamp.rect.bottom <= cmClamp.rect.vh, '单元格回退菜单：靠视口右下边缘仍被 clamp 到视口内', JSON.stringify(cmClamp.rect));
    await page.keyboard.press('Escape'); await sleep(120);
    await rightClickCell('[data-table="items"][data-index="0"][data-field="basePrice"]');
    await sleep(180);
    const cm1 = await cellMenuInfo();
    check(cm1.hidden === false && cm1.btn === '↩ 一键回退该单元格到 HEAD' && cm1.target.includes('固定价值 basePrice') && cm1.target.includes('4677') && cm1.rect.left >= 0 && cm1.rect.top >= 0 && cm1.rect.right <= cm1.rect.vw && cm1.rect.bottom <= cm1.rect.vh && cm1.enHidden === true && cm1.rowHidden === true && cm1.gitHidden === true,
      '单元格右键 basePrice（已改）：#cell-revert-menu 显示「↩ 一键回退该单元格到 HEAD」+ 固定价值 basePrice 旧→当前提示；不误触 EN/行号/表级菜单；视口内', JSON.stringify(cm1));
    await snap('browser-cell-revert.png');
    await page.keyboard.press('Escape'); await sleep(120);
    check((await cellMenuInfo()).hidden === true, '单元格回退菜单：Esc 关闭');
    await rightClickCell('[data-table="items"][data-index="0"][data-field="basePrice"]');;
    await page.click('#table-hint'); await sleep(140);
    check((await cellMenuInfo()).hidden === true, '单元格回退菜单：点击外部关闭');
    await rightClickCell('[data-table="items"][data-index="0"][data-field="basePrice"]');;
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 2; }, null, 5000);
    await sleep(160);
    const afterBase = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { base: String(s.items[0].basePrice), shownBase: document.querySelector('[data-table="items"][data-index="0"][data-field="basePrice"]').value, shownEn: document.querySelector('[data-table="items"][data-index="0"][data-field="nameEn"]').value, en: C.getEnForKey(s, '复古游戏卡带') }; });
    check(afterBase.base === '4665' && afterBase.shownBase === '4665' && afterBase.shownEn === 'Changed Cell Name' && afterBase.en === 'Changed Cell Name' && (await evalText('#toast')).includes('已回退「固定价值 basePrice」到 HEAD'),
      '单元格回退 basePrice：只还原 basePrice → 4665（DOM 同步），同行的 nameEn 仍为 Changed Cell Name（items 剩 2 项）', JSON.stringify(afterBase));
    // 右键 EN 单元格 nameEn → 现有 #en-context-menu 同时保留同步项 + 条件回退项
    await rightClickCell('[data-table="items"][data-index="0"][data-field="nameEn"]');
    await sleep(180);
    const enMenu1 = await page.evaluate(function () { const m = document.getElementById('en-context-menu'), b = document.getElementById('ctx-en-revert'), s = document.getElementById('ctx-sync-en'); return { hidden: m.hidden, revertHidden: b.hidden, revertText: b.textContent, syncHidden: s.hidden, syncText: s.textContent, cellHidden: document.getElementById('cell-revert-menu').hidden }; });
    check(enMenu1.hidden === false && enMenu1.revertHidden === false && enMenu1.revertText === '↩ 一键回退该单元格到 HEAD' && enMenu1.syncHidden === false && enMenu1.syncText.includes('按中文同步英文') && enMenu1.cellHidden === true,
      'EN 单元格右键：现有 #en-context-menu 保留「↻ 按中文同步英文…」且追加可用回退项「↩ 一键回退该单元格到 HEAD」；不显示通用 #cell-revert-menu', JSON.stringify(enMenu1));
    await page.click('#ctx-en-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    const afterEn = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { en: C.getEnForKey(s, '复古游戏卡带'), shownEn: document.querySelector('[data-table="items"][data-index="0"][data-field="nameEn"]').value, base: String(s.items[0].basePrice) }; });
    check(afterEn.en === 'Retro Game Cartridge' && afterEn.shownEn === 'Retro Game Cartridge' && afterEn.base === '4665' && (await evalText('#toast')).includes('已回退「English name」到 HEAD'),
      'EN 回退项：只还原 loc.en → Retro Game Cartridge（DOM 同步），basePrice 保持 baseline 4665；diff 0；toast 已回退 English name');
    // 未改的 EN 单元格仍可弹出现有同步菜单，但回退项隐藏
    await rightClickCell('[data-table="items"][data-index="0"][data-field="nameEn"]');;
    const enMenu2 = await page.evaluate(function () { const m = document.getElementById('en-context-menu'), b = document.getElementById('ctx-en-revert'), s = document.getElementById('ctx-sync-en'); return { hidden: m.hidden, revertHidden: b.hidden, syncHidden: s.hidden }; });
    check(enMenu2.hidden === false && enMenu2.revertHidden === true && enMenu2.syncHidden === false, '未改的 EN 单元格右键：仍显示同步菜单（不丢同步功能），回退项隐藏');
    await page.keyboard.press('Escape'); await sleep(100);
    // 未改的非 EN 单元格：不出现回退菜单、不 preventDefault
    const unchangedRc = await page.evaluate(function () {
      const el = document.querySelector('[data-table="items"][data-index="0"][data-field="basePrice"]');
      const ev = new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 90, clientY: 90 });
      const notCancelled = el.dispatchEvent(ev);
      return { notCancelled: notCancelled, menuHidden: document.getElementById('cell-revert-menu').hidden };
    });
    await sleep(100);
    check(unchangedRc.notCancelled === true && unchangedRc.menuHidden === true && (await cellMenuInfo()).hidden === true, '未改的非 EN 单元格右键：不进回退菜单 / 不 preventDefault（dispatchEvent 返回 true，原生右键不被劫持）');
    // ===================== v0.2.12：类别表 / 类别下拉单格回退 / 新增类别 / 类别表整表回退 =====================
    await clickTab('categories', 50);
    await setVal('[data-table="categories"][data-index="2"][data-field="zh"]', '潮流手办·单格', ['change']);
    await sleep(260);
    let catInfo = await stateInfo();
    check(catInfo.count === 1 && catInfo.counts.categories === 1 && catInfo.counts.items === 0, '回退类别表 zh 前置：改 cat_003 zh → 仅 categories 1 项（items 0）', JSON.stringify(catInfo.counts));
    await rightClickCell('[data-table="categories"][data-index="2"][data-field="zh"]');
    const catMenu1 = await cellMenuInfo();
    check(catMenu1.hidden === false && catMenu1.btn.includes('回退该单元格') && catMenu1.target.includes('cat_003') && catMenu1.target.includes('中文名 zh') && catMenu1.target.includes('潮流手办') && catMenu1.target.includes('潮流手办·单格'),
      '类别表 zh 单格右键：菜单显示 rowLabel cat_003 / 中文名 zh / 旧 潮流手办 → 当前 潮流手办·单格', JSON.stringify(catMenu1));
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    let catAfter = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { zh: s.categories[2].zh, en: s.categories[2].en, shown: document.querySelector('[data-table="categories"][data-index="2"][data-field="zh"]').value, i303: C.buildPayload(s).catalog.items[2].category, i404: C.buildPayload(s).catalog.items[13].category }; });
    check(catAfter.zh === '潮流手办' && catAfter.en === 'Designer Toys' && catAfter.shown === '潮流手办' && catAfter.i303 === '潮流手办' && catAfter.i404 === '潮流手办' && (await evalText('#toast')).includes('已回退「中文名 zh」到 HEAD'),
      '类别表 zh 单格回退：cat_003 zh 回 潮流手办（DOM 回显），i303/i404 派生 category 同步回；en Designer Toys 未变；toast 已回退中文名 zh', JSON.stringify(catAfter));
    await setVal('[data-table="categories"][data-index="2"][data-field="en"]', 'Trendy Custom', ['input']);
    await sleep(260);
    await rightClickCell('[data-table="categories"][data-index="2"][data-field="en"]');
    const catEnMenu = await page.evaluate(function () { const m = document.getElementById('en-context-menu'), b = document.getElementById('ctx-en-revert'), s = document.getElementById('ctx-sync-en'); return { hidden: m.hidden, syncHidden: s.hidden, syncText: s.textContent, revertHidden: b.hidden, revertText: b.textContent, cellHidden: document.getElementById('cell-revert-menu').hidden }; });
    check(catEnMenu.hidden === false && catEnMenu.syncHidden === false && catEnMenu.syncText.includes('按中文同步英文') && catEnMenu.revertHidden === false && catEnMenu.revertText === '↩ 一键回退该单元格到 HEAD' && catEnMenu.cellHidden === true,
      'v0.2.13 类别表 en 修改后右键：统一 #en-context-menu 同时显示同步项与回退项「↩ 一键回退该单元格到 HEAD」；不弹通用 #cell-revert-menu', JSON.stringify(catEnMenu));
    await page.click('#ctx-en-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(); return s.categories[2].en; })) === 'Designer Toys' && (await evalText('#toast')).includes('已回退「English name en」到 HEAD'), '类别表 en 单格回退（经 #ctx-en-revert）：Trendy Custom → Designer Toys，diff 0；toast 已回退 English name en');
    check((await count('#table-host .en-cell[data-en-table="categories"]')) === 50 && (await count('#table-host [data-action="sync-en"][data-sync-table="categories"]')) === 50, '类别 en 回退后重渲染：.en-cell 仍 50 个 / ↻ 按钮仍 50 个（类别表 re-render 正常）');
    // 物品表 categoryId 下拉单格回退
    await clickTab('items', 48);
    const catSel2 = 'select[data-table="items"][data-index="0"][data-field="categoryId"]';
    await page.focus(catSel2);
    await page.select(catSel2, 'cat_002');
    await sleep(300);
    catInfo = await stateInfo();
    check(catInfo.count === 1 && catInfo.counts.items === 1 && catInfo.counts.categories === 0, '回退类别下拉前置：i301 categoryId cat_001→cat_002 → 仅 items 1 项（categories 0）');
    await rightClickCell(catSel2);
    const catMenu2 = await cellMenuInfo();
    check(catMenu2.hidden === false && catMenu2.btn.includes('回退该单元格') && catMenu2.target.includes('i301') && catMenu2.target.includes('类别') && catMenu2.target.includes('怀旧潮玩') && catMenu2.target.includes('工艺摆件') && catMenu2.target.indexOf('cat_001') < 0 && catMenu2.target.indexOf('cat_002') < 0,
      '类别下拉单格右键：菜单显示旧类别 zh 怀旧潮玩 → 当前 工艺摆件（不显示内部 id）', JSON.stringify(catMenu2));
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    const catSelBack = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { id: s.items[0].categoryId, shown: document.querySelector('select[data-table="items"][data-index="0"][data-field="categoryId"]').value, payload: C.buildPayload(s).catalog.items[0].category }; });
    check(catSelBack.id === 'cat_001' && catSelBack.shown === 'cat_001' && catSelBack.payload === '怀旧潮玩' && (await evalText('#toast')).includes('已回退「类别」到 HEAD'), '类别下拉单格回退：i301 categoryId → cat_001 / 下拉回显 / catalog category 回 怀旧潮玩；diff 0', JSON.stringify(catSelBack));
    // 新增类别任意格回退 → 移除整行（未使用）；被引用时阻止并 toast
    await clickTab('categories', 50);
    await page.click('#btn-add-category'); await sleep(280);
    await rightClickCell('[data-table="categories"][data-index="50"][data-field="zh"]');
    const catMenu3 = await cellMenuInfo();
    check(catMenu3.hidden === false && catMenu3.btn.includes('回退此新增行（移除整行）') && catMenu3.target.includes('cat_051') && catMenu3.target.includes('新增行：任意可编辑格回退会移除整行'), '新增类别任意格右键：回退按钮为「回退此新增行（移除整行）」+ cat_051 新增行说明');
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    check((await count('[data-category-row]')) === 50 && (await evalText('#toast')).includes('已回退新增行（移除整行）'), '新增类别未使用：任意格回退 → 移除整行 cat_051，类别回 50 / diff 0；toast 已回退新增行');
    // 新增类别被物品引用：回退该类别应被阻止（toast 提示仍被 N 件物品使用）
    await page.click('#btn-add-category'); await sleep(280);
    await clickTab('items', 48);
    await page.select(catSel2, 'cat_051'); await sleep(300);
    check((await stateInfo()).count === 3 && (await stateInfo()).counts.categories === 2 && (await stateInfo()).counts.items === 1, '新增类别被引用前置：cat_051 + i301.categoryId=cat_051 → diff 3（categories 2 + items 1）');
    await clickTab('categories', 51);
    await rightClickCell('[data-table="categories"][data-index="50"][data-field="en"]');
    const newCatEnMenu = await page.evaluate(function () { const m = document.getElementById('en-context-menu'), b = document.getElementById('ctx-en-revert'), s = document.getElementById('ctx-sync-en'); return { hidden: m.hidden, syncHidden: s.hidden, syncText: s.textContent, revertHidden: b.hidden, revertText: b.textContent, cellHidden: document.getElementById('cell-revert-menu').hidden }; });
    check(newCatEnMenu.hidden === false && newCatEnMenu.syncHidden === false && newCatEnMenu.syncText.includes('按中文同步英文') && newCatEnMenu.revertHidden === false && newCatEnMenu.revertText === '↩ 回退此新增行（移除整行）' && newCatEnMenu.cellHidden === true,
      'v0.2.13 新增类别 en 右键 → 统一 #en-context-menu 两项都在：同步项 + 「↩ 回退此新增行（移除整行）」；不弹通用菜单', JSON.stringify(newCatEnMenu));
    await page.click('#ctx-en-revert');
    await sleep(300);
    const catBlocked = await page.evaluate(function () { const s = window.__configEditor.getState(); return { len: s.categories.length, last: s.categories[50].id, toast: document.getElementById('toast').textContent, banner: document.getElementById('error-banner').textContent, bannerHidden: document.getElementById('error-banner').hidden, diff: window.__configEditor.getDiff().count }; });
    check(catBlocked.len === 51 && catBlocked.last === 'cat_051' && catBlocked.toast.includes('仍被 1 件物品使用，不能删除') && catBlocked.bannerHidden === false && catBlocked.banner.includes('回退失败') && catBlocked.diff === 3,
      '新增类别被引用时右键 en 回退（经 #ctx-en-revert）：阻止移除整行，toast/错误条提示「仍被 1 件物品使用，不能删除」，类别仍在 / diff 仍 3 / 不崩溃', JSON.stringify(catBlocked));
    await clickTab('items', 48);
    await rightClickCell(catSel2);
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 2; }, null, 5000);
    await sleep(160);
    await clickTab('categories', 51);
    await rightClickCell('[data-table="categories"][data-index="50"][data-field="zh"]');
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    check((await count('[data-category-row]')) === 50, '先把物品类别改回 cat_001（items.categoryId 单格回退）→ 新增类别使用件数 0，再回退类别任意格成功移除 cat_051 → diff 0');
    // 表级回退类别表：新增类别被引用时回退 categories → 校验失败提示但不崩溃，再回退物品 categoryId 修正
    await page.click('#btn-add-category'); await sleep(280);
    await clickTab('items', 48);
    await page.select(catSel2, 'cat_051'); await sleep(300);
    await openTableMenu('categories');
    const catMenuT = await tableMenuInfo();
    check(catMenuT.hidden === false && catMenuT.btn.includes('一键回退「类别表」到 HEAD') && catMenuT.target.includes('类别表 · 2 项变更'), '侧栏类别表右键：提示「类别表 · 2 项变更」+ 回退按钮（items.categoryId 1 项另归 items 组）', JSON.stringify(catMenuT));
    await page.click('#ctx-git-table-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 1; }, null, 5000);
    await sleep(200);
    const catTableBack = await page.evaluate(function () { const s = window.__configEditor.getState(); const v = window.__configEditor.getValidation(); return { len: s.categories.length, itemCat: s.items[0].categoryId, diff: window.__configEditor.getDiff().count, ok: v.ok, err: v.errors[0] && v.errors[0].message, field: v.errors[0] && v.errors[0].field, banner: document.getElementById('error-banner').textContent, bannerHidden: document.getElementById('error-banner').hidden, toast: document.getElementById('toast').textContent }; });
    check(catTableBack.len === 50 && catTableBack.itemCat === 'cat_051' && catTableBack.diff === 1 && catTableBack.ok === false && catTableBack.field === 'categoryId' && catTableBack.bannerHidden === false && catTableBack.banner.includes('校验未通过') && catTableBack.toast.includes('校验未通过'),
      '表级回退类别表：恢复 50 条基线并移除 cat_051；仍被 i301 引用的 categoryId=cat_051 → 校验失败定位 items.categoryId，banner/toast 提示先改物品类别；不崩溃', JSON.stringify(catTableBack));
    await rightClickCell(catSel2);
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(160);
    check((await stateInfo()).valOk === true && (await page.$eval('#error-banner', function (el) { return el.hidden; })) === true, '校验失败后右键物品 categoryId 下拉 → 单格回退到 cat_001，校验通过、错误条清除、diff 0');
    // 星级 accent / baseWeight 单格
    await clickTab('rarities', 4);
    await setVal('[data-table="rarities"][data-index="0"][data-field="accent"]', '#aa22cc', ['input']);
    await setVal('[data-table="rarities"][data-index="0"][data-field="baseWeight"]', '81', ['input']);
    check((await stateInfo()).count === 2, '星级单元格前置：accent + baseWeight 两格 → rarities 2 项');
    await rightClickCell('[data-table="rarities"][data-index="0"][data-field="accent"]');;
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 1; }, null, 5000);
    await sleep(150);
    const rcRar1 = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { accent: String(s.rarities[0].accent).toUpperCase(), shown: document.querySelector('[data-table="rarities"][data-index="0"][data-field="accent"]').value.toUpperCase(), weight: String(s.rarities[0].baseWeight), shownWeight: document.querySelector('[data-table="rarities"][data-index="0"][data-field="baseWeight"]').value, derived: C.itemColors(s, 3).accent }; });
    check(rcRar1.accent === '#6FA8A0' && rcRar1.shown === '#6FA8A0' && rcRar1.derived === '#6FA8A0' && rcRar1.weight === '81' && rcRar1.shownWeight === '81' && (await evalText('#toast')).includes('已回退「主色 accent」到 HEAD'),
      '星级 accent 单格回退：accent 回 baseline #6FA8A0（DOM/派生色同步）；baseWeight 81 仍保留（rarities 剩 1 项）');
    await rightClickCell('[data-table="rarities"][data-index="0"][data-field="baseWeight"]');;
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(150);
    check((await page.evaluate(function () { return String(window.__configEditor.getState().rarities[0].baseWeight); })) === '64' && (await evalText('#toast')).includes('已回退「基础权重 baseWeight」到 HEAD'), '星级 baseWeight 单格回退：回 baseline 64 → rarities diff 0；toast 已回退 baseWeight');
    // 通用 loc zh / en 单格
    await clickTab('localization', 158);
    const lIdx2 = await page.evaluate(function () { return window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '开始游戏'; }); });
    await setVal('[data-table="localization"][data-index="' + lIdx2 + '"][data-field="zh"]', '开始游戏·单格', ['change']);
    await setVal('[data-table="localization"][data-index="' + lIdx2 + '"][data-field="en"]', 'Start Game Cell', ['input']);
    check((await stateInfo()).count === 2, '通用 loc 单元格前置：开始游戏 zh+en → localization 2 项');
    await rightClickCell('[data-table="localization"][data-index="' + lIdx2 + '"][data-field="zh"]');;
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 1; }, null, 5000);
    await sleep(150);
    const rcL1 = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { zh: C.getZhForKey(s, '开始游戏'), en: C.getEnForKey(s, '开始游戏'), shownZh: document.querySelector('[data-table="localization"][data-index="' + window.__configEditor.getState().loc.findIndex(function (e) { return e.key === '开始游戏'; }) + '"][data-field="zh"]').value }; });
    check(rcL1.zh === '开始游戏' && rcL1.en === 'Start Game Cell' && rcL1.shownZh === '开始游戏' && (await evalText('#toast')).includes('已回退「中文文本 zh」到 HEAD'), '通用 loc zh 单格回退：zh 回 baseline 开始游戏；en 仍 Start Game Cell（localization 剩 1 项）');
    await rightClickCell('[data-table="localization"][data-index="' + lIdx2 + '"][data-field="en"]');;
    await page.click('#ctx-en-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(150);
    check((await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return C.getEnForKey(s, '开始游戏'); })) === 'Start Game' && (await evalText('#toast')).includes('已回退「English en」到 HEAD'), '通用 loc en 单格回退：回 baseline Start Game → diff 0；toast 已回退 English en');
    // 新增物品任意格回退 → 整行移除 + 独占 loc 清理；其他行保留
    await clickTab('items', 48);
    await setVal('[data-table="items"][data-index="0"][data-field="basePrice"]', '4677', ['input', 'change']);
    await page.click('#btn-add-item'); await waitRows(49);
    check((await stateInfo()).count === 14 && (await stateInfo()).items === 49, '新增物品任意格回退前置：i301 basePrice 4677 + 新增 1 行物品 → items 14 项 / 49 件');
    await scrollIntoCenter('[data-table="items"][data-index="48"][data-field="glyph"]');
    await rightClickCell('[data-table="items"][data-index="48"][data-field="glyph"]');;
    const cmAdd = await cellMenuInfo();
    check(cmAdd.hidden === false && cmAdd.btn.includes('回退此新增行（移除整行）') && cmAdd.target.includes('新增行：任意可编辑格回退会移除整行') && cmAdd.target.includes('i313 · 新物品 1'), '新增物品任意格右键：菜单按钮为「↩ 回退此新增行（移除整行）」+ 新增行说明', JSON.stringify(cmAdd));
    await page.click('#ctx-cell-revert');
    await waitRows(48);
    const addAfter = await stateInfo();
    const addExtra = await page.evaluate(function () { const s = window.__configEditor.getState(), C = window.ConfigCore; return { items: s.items.length, loc: s.loc.length, custom1: !!C.getEntryByKey(s, 'custom_1'), price: String(s.items[0].basePrice), valid: C.validateWorkspace(s).ok }; });
    check(addAfter.count === 1 && addAfter.counts.items === 1 && addExtra.items === 48 && addExtra.loc === 270 && addExtra.custom1 === false && addExtra.price === '4677' && addExtra.valid === true && (await evalText('#toast')).includes('已回退新增行（移除整行）'),
      '新增物品任意格回退：移除整条新增行 + 清理 custom_1/2（名称/描述；49→48 / 272→270）；i301 basePrice 4677 保留（diff 14→1），校验通过', JSON.stringify({ addAfter, addExtra }));
    await rightClickCell('[data-table="items"][data-index="0"][data-field="basePrice"]');;
    await page.click('#ctx-cell-revert');
    await waitFn(function () { return window.__configEditor.getDiff().count === 0; }, null, 5000);
    await sleep(150);
    // 新增通用 loc：任意格回退 → 移除整条
    await clickTab('localization', 158);
    await page.click('#btn-add-loc'); await sleep(300);
    const newLocIdx = await page.evaluate(function () { const s = window.__configEditor.getState(); return s.loc.length - 1; });
    await setVal('[data-table="localization"][data-index="' + newLocIdx + '"][data-field="zh"]', '新增词条', ['change']);
    await setVal('[data-table="localization"][data-index="' + newLocIdx + '"][data-field="en"]', 'New Entry', ['input']);
    const beforeAddLoc = await stateInfo();
    check(beforeAddLoc.count === 2 && beforeAddLoc.loc === 271, '新增通用词条前置：custom_1 zh/en → localization 2 项 / 271 条');
    await scrollIntoCenter('[data-table="localization"][data-index="' + newLocIdx + '"][data-field="zh"]');
    await rightClickCell('[data-table="localization"][data-index="' + newLocIdx + '"][data-field="zh"]');;
    const cmAddLoc = await cellMenuInfo();
    check(cmAddLoc.hidden === false && cmAddLoc.btn.includes('回退此新增行（移除整行）') && cmAddLoc.target.includes('key=custom_1'), '新增通用词条任意格右键：回退按钮为「↩ 回退此新增行（移除整行）」+ key=custom_1');
    await page.click('#ctx-cell-revert');
    await sleep(280);
    const addLocAfter = await stateInfo();
    const addLocExtra = await page.evaluate(function () { const s = window.__configEditor.getState(); return { loc: s.loc.length, custom1: s.loc.some(function (e) { return e.key === 'custom_1'; }) }; });
    check(addLocAfter.count === 0 && addLocAfter.loc === 270 && addLocExtra.loc === 270 && addLocExtra.custom1 === false && (await evalText('#toast')).includes('已回退新增行（移除整行）'),
      '新增通用词条任意格回退：整条 custom_1 移除（271→270），diff 0；toast 已回退新增行');
    check(pageErrors.length === 0, '回退流程：全程无 pageerror / console error / 失败请求', pageErrors.slice(0, 4).join(' | '));
  } catch (e) {
    check(false, '浏览器回退流程异常', e && e.stack ? e.stack.split('\n').slice(0, 8).join(' | ') : String(e));
    try {
      if (browser) { const pages = await browser.pages(); if (pages && pages[0]) { fs.mkdirSync(EVIDENCE_DIR, { recursive: true }); await pages[0].screenshot({ path: path.join(EVIDENCE_DIR, 'browser-revert-failure.png') }); } }
    } catch (e2) { /* ignore */ }
  } finally {
    try { if (browser) await browser.close(); } catch (e) { /* ignore */ }
    await stopServer(server);
  }
}


function stateInfoVal(inf) { return !!(inf && inf.valOk === true && inf.diff === 0); }


// ======================= 主流程 =======================

async function main() {
console.log('亿万娃娃屋 · 配表工坊验证 v0.2.16（' + new Date().toISOString() + '）');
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
    await aiHttpTests(tmpBase, ctx);
    await partialCommitTests(tmpBase, ctx);
    await pushTests(tmpBase, ctx);
    await browserSmoke(tmpBase, ctx);
    await browserItemFlow(tmpBase, ctx);
    await browserRevertFlow(tmpBase, ctx);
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
    check(realBefore.manifest === realAfter.manifest && realBefore.memory === realAfter.memory, '真实 tools/config-editor/builtin-keys.json / translation-memory.json 哈希与验证前一致');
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
    version: '0.2.16',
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
