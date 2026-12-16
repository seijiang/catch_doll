#!/usr/bin/env node
// 藏品配表工坊 · 纯逻辑验证（不启动浏览器、不依赖第三方包；Node 18+）
// 用法：
//   node tools/catalog-editor/verify-logic.cjs
//   node tools/catalog-editor/verify-logic.cjs --csharp .tools/catalog-editor-evidence/csharp-economy.json
// 可选 --csharp 会与 .NET 经济测试输出的 JSON 逐项比对（由 .tools/catalog-run.ps1 生成）。
'use strict';
const fs = require('fs');
const path = require('path');
const Core = require('./catalog-core.js');

const HERE = __dirname;
const ROOT = path.resolve(HERE, '..', '..');
const CATALOG_PATH = path.join(ROOT, 'Assets', 'Resources', 'Catalog', 'catalog.json');
const args = process.argv.slice(2);
let csharpPath = null;
for (let i = 0; i < args.length; i++) {
  if (args[i] === '--csharp' && args[i + 1]) csharpPath = args[++i];
}

let failures = 0;
let passes = 0;
function check(ok, name, detail) {
  if (ok) { passes++; console.log('通过 ' + name); }
  else { failures++; console.log('失败 ' + name + (detail ? '：' + detail : '')); }
}
function section(title) { console.log('\n== ' + title + ' =='); }

function parseCsv(text) {
  if (text.charCodeAt(0) === 0xFEFF) text = text.slice(1);
  const rows = [];
  let row = [];
  let cur = '';
  let inQuotes = false;
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (inQuotes) {
      if (ch === '"') {
        if (text[i + 1] === '"') { cur += '"'; i++; } else inQuotes = false;
      } else cur += ch;
    } else if (ch === '"') inQuotes = true;
    else if (ch === ',') { row.push(cur); cur = ''; }
    else if (ch === '\r' || ch === '\n') {
      if (ch === '\r' && text[i + 1] === '\n') i++;
      row.push(cur); cur = '';
      if (row.length > 1 || row[0] !== '') rows.push(row);
      row = [];
    } else cur += ch;
  }
  if (cur !== '' || row.length) { row.push(cur); rows.push(row); }
  return rows;
}

function countOccurrences(text, needle) {
  let n = 0; let idx = 0;
  while ((idx = text.indexOf(needle, idx)) !== -1) { n++; idx += needle.length; }
  return n;
}

function main() {
  const catalogText = fs.readFileSync(CATALOG_PATH, 'utf8');
  const parsed = Core.parseCatalog(catalogText);
  check(parsed.ok, '工程 catalog.json 可解析（' + CATALOG_PATH + '）', parsed.error);
  const items = parsed.items || [];
  check(items.length === 48, 'catalog.json 含 48 件藏品', '实际 ' + items.length);

  section('目录与导出格式');
  const validation = Core.validateItems(items);
  check(validation.ok, 'catalog.json 通过全部校验', validation.errors.map(e => e.message).join('；'));
  check(Core.serializeCatalog(items) === catalogText, 'serializeCatalog 与工程 catalog.json 逐字一致');
  const mirrorPath = path.join(HERE, 'catalog.json');
  check(fs.existsSync(mirrorPath) && fs.readFileSync(mirrorPath, 'utf8') === catalogText, 'tools/catalog-editor/catalog.json 镜像与工程一致');
  const dataJs = fs.readFileSync(path.join(HERE, 'catalog-data.js'), 'utf8');
  check(dataJs.indexOf('window.CATALOG_DATA = ') !== -1 && dataJs.indexOf('"id": "i301"') !== -1, 'catalog-data.js 已内嵌当前目录（离线 file:// 可用）');
  const embeddedStart = dataJs.indexOf('window.CATALOG_DATA = ') + 'window.CATALOG_DATA = '.length;
  const embeddedJson = dataJs.slice(embeddedStart).replace(/;\s*$/, '').trim();
  check(embeddedJson === catalogText.trim(), 'catalog-data.js 内嵌 JSON 与工程 catalog.json 一致');
  check(dataJs.indexOf('复古游戏卡带') !== -1 && dataJs.indexOf('\uFFFD') === -1, 'catalog-data.js 为有效 UTF-8 中文（含 i301 名称、无替换符）');

  section('校验规则（对照 C# ValidateCatalog）');
  const baseline = Core.serializeCatalog(items);
  const validateJson = (text) => {
    const p = Core.parseCatalog(text);
    if (!p.ok) return [p.error];
    return Core.validateItems(p.items).errors.map(e => e.message);
  };
  const hasError = (text, needle, name) => {
    const errs = validateJson(text);
    check(errs.some(m => m.indexOf(needle) !== -1), name, errs.join('；'));
  };
  hasError(baseline.replace('"id": "i302"', '"id": "i301"'), '重复 id：i301', '重复 id 被拦截');
  hasError(baseline.replace(/"desc": "[^"]*"/, '"desc": ""'), '缺少描述 desc', '空描述被拦截');
  hasError(baseline.replace('"glyph": "cassette"', '"glyph": ""'), '缺少 glyph', '空 glyph（缺字）被拦截');
  hasError(baseline.replace('"rarity": 3', '"rarity": 7'), '星级必须为 3–6', '星级越界被拦截');
  hasError(baseline.replace('"basePrice": 4660', '"basePrice": 25250'), '价格带重叠', '价格带重叠被拦截');
  hasError(baseline.replace('"basePrice": 4660', '"basePrice": 0'), 'basePrice 必须为正整数', '非正价格被拦截');
  hasError(baseline.replace('"accent": "#6FA8A0"', '"accent": "red"'), 'accent 颜色应为 #RRGGBB', '非法颜色被拦截');
  hasError(baseline.replace('"name": "复古游戏卡带"', '"name": ""'), '缺少名称 name', '空名称被拦截');
  const shortItems = JSON.parse(baseline); shortItems.items.pop();
  const shortErrs = Core.validateItems(shortItems.items.map(Core.normalizeItem)).errors.map(e => e.message);
  check(shortErrs.some(m => m.indexOf('目录应为 48 件藏品') !== -1), '物品数量不为 48 被拦截', shortErrs.join('；'));
  const badJsonErrs = validateJson('{bad json');
  check(badJsonErrs.some(m => m.indexOf('JSON 解析失败') !== -1), '坏 JSON 被拒绝', badJsonErrs.join('；'));
  const noItemsErrs = validateJson('{}');
  check(noItemsErrs.length > 0 && noItemsErrs[0].indexOf('items 数组') !== -1, '缺少 items 数组被拒绝', noItemsErrs.join('；'));

  section('固定价值与严格星级区间');
  const bands = Core.computeBands(items);
  Core.RARITY_KEYS.forEach(r => {
    check(bands[r].min !== null && bands[r].max >= bands[r].min, r + '★ 固定价值区间有效：' + bands[r].min + '–' + bands[r].max);
  });
  for (let r = 3; r < 6; r++) {
    check(bands[r].max < bands[r + 1].min, r + '★ 上限 ' + bands[r].max + ' < ' + (r + 1) + '★ 下限 ' + bands[r + 1].min);
  }
  check(bands[3].min === 4660 && bands[3].max === 10204, '3★ 固定价值区间 = [4660, 10204]', bands[3].min + '–' + bands[3].max);
  check(bands[4].min === 25250 && bands[4].max === 51738, '4★ 固定价值区间 = [25250, 51738]', bands[4].min + '–' + bands[4].max);
  check(bands[5].min === 141423 && bands[5].max === 290803, '5★ 固定价值区间 = [141423, 290803]', bands[5].min + '–' + bands[5].max);
  check(bands[6].min === 1049348 && bands[6].max === 2419948, '6★ 固定价值区间 = [1049348, 2419948]', bands[6].min + '–' + bands[6].max);
  check(bands[3].count === 12 && bands[4].count === 12 && bands[5].count === 12 && bands[6].count === 12, '每个星级 12 件');
  check(items.every(it => Number.isInteger(it.basePrice) && it.basePrice > 0), '48 件 basePrice 均为正整数固定价值（同物品同价）');
  check(items.every(it => it.desc && it.desc.length >= 15 && it.desc.slice(-1) === '。'), '48 件描述完整（1–2 句，以句号结尾）');

  section('形态与固定价值期望经济');
  check(Core.FORMS.length === 3 && Core.FORMS[0].name === '普通' && Core.FORMS[1].name === '优质' && Core.FORMS[2].name === '稀有', '三形态名称：普通/优质/稀有');
  check(Core.FORMS[0].minRarity === 3 && Core.FORMS[1].minRarity === 4 && Core.FORMS[2].minRarity === 5, '三形态星数下限：3/4/5');
  check(Math.abs(Core.FORMS.reduce((a, f) => a + f.weight, 0) - 1) < 1e-12, '形态生成占比合计 100%');
  const eco = Core.economySummary(items);
  check(eco.validBands, '固定价值区间完整，可计算经济');
  check(eco.rounded === 166153129, 'ExpectedFullClearBase = 166,153,129', '实际 ' + eco.rounded);
  check(Math.abs(eco.exact - 166153129.1772727) < 0.01, 'ExpectedFullClearValue 精确值 ≈ 166,153,129.18', '实际 ' + eco.exact);
  check(eco.totalUpgradeCost === 39504887, '全部升级总成本 = 39,504,887', '实际 ' + eco.totalUpgradeCost);
  check(eco.requiredBase === 139504887, '1 亿 + 全部升级成本 = 139,504,887', '实际 ' + eco.requiredBase);
  check(Math.abs(eco.required115 - 160430620.05) < 0.01, '1.15× 需求 = 160,430,620.05', '实际 ' + eco.required115);
  check(eco.passes === true, '满足 ≥ 1.15× 余量');
  check(Math.abs(eco.ratio - 1.19102013) < 0.00001, '比值 ≈ 1.1910', '实际 ' + eco.ratio);
  // 固定价值口径：每星期望单件 = 该星 basePrice 平均值（不是旧的位置/成色/抖动映射）。
  const meanExpect = { 3: 7252.333333333333, 4: 38019.166666666664, 5: 213674.66666666666, 6: 1686523 };
  Core.RARITY_KEYS.forEach(r => {
    const vals = items.filter(it => it.rarity === r).map(it => it.basePrice);
    const avg = vals.reduce((a, b) => a + b, 0) / vals.length;
    check(Math.abs(avg - meanExpect[r]) < 0.001, r + '★ 固定价值均值 = ' + meanExpect[r], '实际 ' + avg);
    check(Math.abs(eco.perRarity[r] - avg) < 1e-9, r + '★ 期望单件 = 固定价值均值');
  });
  const expectedUpgradeTotals = { clawSize: 5779156, valueMult: 16578106, clawGrip: 6501551, luck: 7223946, clawSpeed: 511675, critSell: 2910453 };
  eco.upgradeCosts.forEach(u => {
    check(u.total === expectedUpgradeTotals[u.id], u.id + ' 升级总成本 = ' + expectedUpgradeTotals[u.id], '实际 ' + u.total);
  });
  const formExpected = eco.perForm.map(f => f.expected);
  check(formExpected.every(v => v > 0), '三形态期望单件均为正');
  check(formExpected[0] < formExpected[1] && formExpected[1] < formExpected[2], '形态单件期望随星数下限递增');
  check(Math.abs(formExpected[0] - 67107.465) < 0.01, '普通形态期望单件 ≈ 67,107.47', '实际 ' + formExpected[0]);
  check(Math.abs(formExpected[1] - 173516.588) < 0.01, '优质形态期望单件 ≈ 173,516.59', '实际 ' + formExpected[1]);
  check(Math.abs(formExpected[2] - 481465.273) < 0.01, '稀有形态期望单件 ≈ 481,465.27', '实际 ' + formExpected[2]);
  // 银行家舍入与 C# 一致
  check(Core.csRound(0.5) === 0 && Core.csRound(1.5) === 2 && Core.csRound(2.5) === 2 && Core.csRound(3.5) === 4, 'csRound 采用 ToEven（与 C# Math.Round 一致）');

  if (csharpPath) {
    section('与 C# 纯逻辑输出交叉比对（' + csharpPath + '）');
    const cs = JSON.parse(fs.readFileSync(csharpPath, 'utf8').replace(/^\uFEFF/, ''));
    check(eco.rounded === cs.expectedFullClearBase, 'EFC 取整值与 C# 一致', 'JS ' + eco.rounded + ' vs C# ' + cs.expectedFullClearBase);
    check(Math.abs(eco.exact - cs.expectedFullClearExact) < 0.02, 'EFC 精确值与 C# 一致', 'JS ' + eco.exact + ' vs C# ' + cs.expectedFullClearExact);
    check(eco.totalUpgradeCost === cs.totalUpgradeCost, '升级总成本与 C# 一致', 'JS ' + eco.totalUpgradeCost + ' vs C# ' + cs.totalUpgradeCost);
    check(Math.abs(eco.ratio - cs.ratio) < 1e-9, '覆盖比值与 C# 一致', 'JS ' + eco.ratio + ' vs C# ' + cs.ratio);
    check(cs.validateCatalog === '' && cs.validateEconomy === '', 'C# ValidateCatalog / ValidateEconomy 均通过');
    check(cs.fixedValueMode === true && cs.neutralConditionId === 'fixed', 'C# 输出标记固定价值模式与中性成色占位（condition.id=fixed）');
    check(cs.goal === Core.GOAL_MONEY && cs.initialDollCount === Core.INITIAL_DOLL_COUNT, 'C# 目标金额/初始娃娃数与网站一致');
    Core.RARITY_KEYS.forEach(r => {
      const cb = cs.bands.filter(b => b.rarity === r)[0];
      check(cb && cb.min === bands[r].min && cb.max === bands[r].max, r + '★ 价格带与 C# 一致');
    });
    cs.forms.forEach(f => {
      const js = eco.perForm.filter(x => x.tier === f.tier)[0];
      check(js && Math.abs(js.expected - f.expectedBasePrice) < 1e-6, '形态 ' + f.name + ' 期望单件与 C# 一致', 'JS ' + (js && js.expected) + ' vs C# ' + f.expectedBasePrice);
      check(js && js.minRarity === f.minRarity, '形态 ' + f.name + ' 下限与 C# 一致');
    });
    cs.upgradeDefs.forEach(def => {
      const js = eco.upgradeCosts.filter(x => x.id === def.id)[0];
      check(js && js.total === def.totalCost && js.baseCost === def.baseCost && js.maxLevel === def.maxLevel && Math.abs(js.costScale - def.costScale) < 1e-12, '升级项 ' + def.id + ' 常量与 C# 一致');
    });
  }

  section('CSV / JSON 导入导出');
  const csv = Core.toCsv(items);
  check(csv.charCodeAt(0) === 0xFEFF, 'CSV 以 UTF-8 BOM 开头');
  const rows = parseCsv(csv);
  check(rows.length === 49, 'CSV 共 49 行（表头 + 48 件）', '实际 ' + rows.length);
  check(rows[0].join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', 'CSV 表头字段完整');
  check(rows.every(r => r.length === 9), 'CSV 每行 9 列（含逗号/引号的描述正确转义）');
  check(rows[1][0] === 'i301' && rows[1][2] === '复古游戏卡带' && rows[1][3] === '怀旧潮玩' && rows[1][4] === '4660', 'CSV 第一行数据正确（i301 固定价值 4660）');
  check(rows[1][5].indexOf('八位机时代') !== -1 && rows[1][5].length > 20, 'CSV 描述完整');
  const tricky = Core.toCsv([{ id: 't1', rarity: 3, name: '名称,带逗号', category: '类别"带引号', basePrice: 100, desc: '第一行\n第二行', glyph: 'g', accent: '#112233', sub: '#445566' }]);
  const trickyRows = parseCsv(tricky);
  check(trickyRows.length === 2 && trickyRows[1][2] === '名称,带逗号' && trickyRows[1][3] === '类别"带引号' && trickyRows[1][5] === '第一行\n第二行', 'CSV 对逗号/引号/换行正确加引号与转义');

  const roundTrip = Core.parseCatalog(Core.serializeCatalog(items));
  check(roundTrip.ok && JSON.stringify(roundTrip.items) === JSON.stringify(items), 'JSON 导出→导入往返一致');
  const edited = Core.cloneItems(items);
  edited[0].name = '复古游戏卡带·校验';
  edited[0].desc = '这是用于导入验证的完整描述，包含逗号, 引号"与句号。';
  const editedText = Core.serializeCatalog(edited);
  const reimported = Core.parseCatalog(editedText);
  check(reimported.ok && reimported.items[0].name === '复古游戏卡带·校验' && reimported.items[0].desc === edited[0].desc, '修改后导出→导入还原（特殊字符不丢）');
  check(Core.validateItems(reimported.items).ok, '导入后的修改目录仍通过校验');
  check(Core.parseCatalog('{bad').ok === false, '坏 JSON 导入被拒绝');
  check(Core.parseCatalog('{"foo":1}').ok === false, '缺少 items 的 JSON 导入被拒绝');

  console.log('\n汇总：通过 ' + passes + '，失败 ' + failures);
  process.exitCode = failures === 0 ? 0 : 1;
}

main();
