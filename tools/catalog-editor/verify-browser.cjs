#!/usr/bin/env node
// 藏品配表工坊 · 无头浏览器验证（Chrome/Edge + puppeteer；仅验证时使用，不是网站运行依赖）
// 用法：node tools/catalog-editor/verify-browser.cjs
// 依赖：本机已安装 Chrome/Edge；puppeteer 从环境变量 PUPPETEER_MODULE 或全局 mermaid-cli 中解析。
// 验证：file:// 离线模式、搜索/星级筛选、实时校验（空描述/价格带重叠）、图标预览/换图、经济面板、
//       导出 JSON/CSV 下载内容、导入 JSON 还原、本地服务器模式写回（使用临时副本，不改真实工程文件）、截图。
'use strict';
const fs = require('fs');
const path = require('path');
const os = require('os');
const http = require('http');
const { spawn, execSync } = require('child_process');
const { pathToFileURL } = require('url');
const Core = require('./catalog-core.js');

const HERE = __dirname;
const ROOT = path.resolve(HERE, '..', '..');
const EVIDENCE = path.join(ROOT, '.tools', 'catalog-editor-evidence');
const SHOTS = path.join(EVIDENCE, 'screenshots');
const DOWNLOADS = path.join(EVIDENCE, 'downloads');
const REAL_CATALOG = path.join(ROOT, 'Assets', 'Resources', 'Catalog', 'catalog.json');

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let passes = 0;
let failures = 0;
const records = [];
function check(ok, name, detail) {
  if (ok) { passes++; console.log('通过 ' + name); }
  else { failures++; console.log('失败 ' + name + (detail ? '：' + detail : '')); }
  records.push({ ok: !!ok, name: name, detail: detail || null });
}

function loadPuppeteer() {
  const candidates = [];
  if (process.env.PUPPETEER_MODULE) candidates.push(process.env.PUPPETEER_MODULE);
  candidates.push('puppeteer');
  try {
    const globalRoot = execSync('npm root -g', { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim();
    if (globalRoot) {
      candidates.push(path.join(globalRoot, 'puppeteer'));
      candidates.push(path.join(globalRoot, '@mermaid-js', 'mermaid-cli', 'node_modules', 'puppeteer'));
    }
  } catch (e) { /* ignore */ }
  for (const c of candidates) {
    try { return require(c); } catch (e) { /* next */ }
  }
  throw new Error('找不到 puppeteer。可设置 PUPPETEER_MODULE 指向 puppeteer 模块；纯逻辑验证请运行 verify-logic.cjs');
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
  throw new Error('找不到 Chrome/Edge，可设置 CHROME_PATH');
}

function freePort() {
  return new Promise((resolve, reject) => {
    const s = http.createServer();
    s.on('error', reject);
    s.listen(0, '127.0.0.1', () => {
      const port = s.address().port;
      s.close(() => resolve(port));
    });
  });
}

async function waitFor(fn, timeoutMs, label, intervalMs) {
  const start = Date.now();
  let lastErr = null;
  while (Date.now() - start < timeoutMs) {
    try { const v = await fn(); if (v) return v; } catch (e) { lastErr = e; }
    await sleep(intervalMs || 100);
  }
  throw new Error('等待超时：' + label + (lastErr ? '（' + lastErr.message + '）' : ''));
}

async function clickAndWaitDownload(page, dir, filename, selector, timeoutMs) {
  for (const f of fs.readdirSync(dir)) {
    if (f === filename || f.startsWith(filename + '.')) fs.rmSync(path.join(dir, f), { force: true });
  }
  const target = path.join(dir, filename);
  await page.click(selector);
  const start = Date.now();
  let lastSize = -1;
  let stable = 0;
  while (Date.now() - start < (timeoutMs || 10000)) {
    if (fs.existsSync(target)) {
      const size = fs.statSync(target).size;
      if (size > 0 && size === lastSize) { stable++; if (stable >= 2) return target; }
      else { stable = 0; lastSize = size; }
    }
    await sleep(120);
  }
  throw new Error('等待下载超时：' + filename);
}

function parseCsv(text) {
  if (text.charCodeAt(0) === 0xFEFF) text = text.slice(1);
  const rows = []; let row = []; let cur = ''; let inQuotes = false;
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (inQuotes) {
      if (ch === '"') { if (text[i + 1] === '"') { cur += '"'; i++; } else inQuotes = false; }
      else cur += ch;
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

function copyDirFiles(srcDir, dstDir, names) {
  fs.mkdirSync(dstDir, { recursive: true });
  for (const name of names) fs.copyFileSync(path.join(srcDir, name), path.join(dstDir, name));
}

async function main() {
  fs.mkdirSync(SHOTS, { recursive: true });
  fs.mkdirSync(DOWNLOADS, { recursive: true });

  const realCatalogText = fs.readFileSync(REAL_CATALOG, 'utf8');
  const originalItems = JSON.parse(realCatalogText).items;
  const puppeteer = loadPuppeteer();
  const chromePath = findChrome();

  // 临时副本：用于本地服务器模式的真实写回验证，避免改动正式工程 catalog.json。
  const tempDir = fs.mkdtempSync(path.join(os.tmpdir(), 'catalog-editor-verify-'));
  const toolFiles = ['index.html', 'editor.css', 'editor.js', 'catalog-core.js', 'catalog.json', 'catalog-data.js', 'catalog-atlas.js', 'serve.py'];
  copyDirFiles(HERE, tempDir, toolFiles);
  const tempCatalog = path.join(tempDir, 'project-catalog.json');
  fs.copyFileSync(REAL_CATALOG, tempCatalog);
  // 确保临时副本的镜像/内嵌数据与临时工程目录一致（serve.py 启动时也会同步）。
  fs.copyFileSync(REAL_CATALOG, path.join(tempDir, 'catalog.json'));

  const port = await freePort();
  const serverLog = [];
  const server = spawn('python', [path.join(tempDir, 'serve.py'), '--port', String(port), '--catalog', tempCatalog], {
    cwd: tempDir,
    env: Object.assign({}, process.env, { PYTHONIOENCODING: 'utf-8' }),
    stdio: ['ignore', 'pipe', 'pipe']
  });
  server.stdout.on('data', (d) => serverLog.push(String(d)));
  server.stderr.on('data', (d) => serverLog.push(String(d)));

  const browser = await puppeteer.launch({
    executablePath: chromePath,
    headless: true,
    args: ['--no-sandbox', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', '--lang=zh-CN'],
    defaultViewport: { width: 1440, height: 1000 }
  });

  const pageErrors = [];
  const consoleErrors = [];
  let page = null;
  try {
    await waitFor(async () => {
      try {
        const r = await fetch('http://127.0.0.1:' + port + '/api/health');
        return r.ok;
      } catch (e) { return false; }
    }, 10000, '本地服务器启动');
    check(true, '本地服务器（临时副本）启动成功：http://127.0.0.1:' + port + '/');

    page = await browser.newPage();
    page.on('pageerror', (e) => pageErrors.push(String(e)));
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('dialog', (d) => d.accept());
    const cdp = await page.createCDPSession();
    try {
      await cdp.send('Browser.setDownloadBehavior', { behavior: 'allow', downloadPath: DOWNLOADS, eventsEnabled: true });
    } catch (e) {
      await cdp.send('Page.setDownloadBehavior', { behavior: 'allow', downloadPath: DOWNLOADS });
    }

    const text = async (sel) => page.$eval(sel, (el) => el.textContent.trim());
    const setInput = async (selector, value) => {
      await page.$eval(selector, (el, v) => {
        el.value = v;
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }, value);
      await sleep(90);
    };

    // ================= file:// 离线模式 =================
    console.log('\n== file:// 离线文件模式 ==');
    const fileUrl = pathToFileURL(path.join(HERE, 'index.html')).href;
    await page.goto(fileUrl, { waitUntil: 'load' });
    await page.waitForFunction('window.__editorReady === true', { timeout: 12000 });
    check((await text('#modeBadge')).indexOf('离线文件模式') !== -1, '徽标显示离线文件模式', await text('#modeBadge'));
    check(await page.$eval('#btnSave', (el) => el.disabled), '离线模式「保存回工程」禁用');
    check((await text('#validationStatus')) === '通过', '初始校验状态=通过', await text('#validationStatus'));
    check((await text('#efcValue')) === '¥166,153,129', 'ExpectedFullClearBase 显示 ¥166,153,129', await text('#efcValue'));
    check((await text('#requiredBaseValue')) === '¥139,504,887', '1亿+全升级成本 显示 ¥139,504,887', await text('#requiredBaseValue'));
    check((await text('#required115Value')).indexOf('160,430,620.05') !== -1, '1.15× 需求显示 160,430,620.05', await text('#required115Value'));
    check((await text('#marginValue')).indexOf('5,722,509') !== -1 && (await text('#marginValue')).indexOf('+') !== -1, '余量显示 +¥5,722,509', await text('#marginValue'));
    check((await text('#ratioValue')).indexOf('1.1910') !== -1 && (await text('#ratioValue')).indexOf('满足') !== -1, '比值 1.1910 且提示满足', await text('#ratioValue'));
    check((await page.$$eval('#itemRows tr', (rows) => rows.length)) === 48, '表格渲染 48 行');
    check((await page.$$eval('#itemTable thead th', (ths) => ths.length)) === 11 && (await text('#itemTable thead')).indexOf('图标') !== -1, '编辑表含图标预览列（共 11 列）');
    const checkThumbnails = async (selector) => {
      await page.waitForFunction((s) => document.querySelectorAll(s).length === 48, { timeout: 8000 }, selector);
      return page.$$eval(selector, (tiles) => tiles.every((tile) => {
        const bytes = tile.getContext('2d').getImageData(0, 0, tile.width, tile.height).data;
        let opaque = 0;
        for (let i = 3; i < bytes.length; i += 4) if (bytes[i] > 160) opaque++;
        return tile.clientWidth > 0 && opaque > 1000;
      }));
    };
    check(await checkThumbnails('#itemRows .item-icon canvas'), '表格中 48 件藏品均有可见图像像素');
    await page.click('#itemRows button[data-action="pick-icon"][data-index="0"]');
    check(await checkThumbnails('#iconPickerGrid canvas'), '换图面板的 48 幅游戏图标均有可见图像像素');
    await page.click('#iconPickerGrid .icon-option[data-glyph="cat"]');
    check((await page.evaluate(() => window.__editor.getItems()[0].glyph)) === 'cat', '点击图标后同步更新当前物品 Glyph');
    const pngFile = await clickAndWaitDownload(page, DOWNLOADS, 'i301-cat.png', '#itemRows button[data-action="export-icon"][data-index="0"]');
    const png = fs.readFileSync(pngFile);
    check(png.toString('hex',0,8)==='89504e470d0a1a0a' && png.readUInt32BE(16)===384 && png.readUInt32BE(20)===384, '已下载 384×384 的图标 PNG');
    await page.click('#itemRows button[data-action="pick-icon"][data-index="0"]');
    await page.click('#iconPickerGrid .icon-option[data-glyph="cassette"]');
    check((await page.$$eval('#bandBody tr', (rows) => rows.length)) === 4, '固定价值区间表 4 行');
    check((await page.$$eval('#upgradeBody tr', (rows) => rows.length)) === 6, '升级成本表 6 行');
    const bandText = await text('#bandBody');
    check(bandText.indexOf('¥4,660 – ¥10,204') !== -1 && bandText.indexOf('¥25,250 – ¥51,738') !== -1 && bandText.indexOf('¥141,423 – ¥290,803') !== -1 && bandText.indexOf('¥1,049,348 – ¥2,419,948') !== -1, '固定价值区间显示 3★[4,660,10,204] / 4★[25,250,51,738] / 5★[141,423,290,803] / 6★[1,049,348,2,419,948]', bandText.replace(/\s+/g, ' '));
    check(bandText.indexOf('✓ 10,204 < 25,250') !== -1 && bandText.indexOf('✓ 51,738 < 141,423') !== -1 && bandText.indexOf('✓ 290,803 < 1,049,348') !== -1, '严格星级区间缝隙校验显示通过', bandText.replace(/\s+/g, ' '));
    const bandSummaryText = await text('#bandSummary');
    check(bandSummaryText.indexOf('固定价值') !== -1 && bandSummaryText.indexOf('成色') === -1 && bandSummaryText.indexOf('抖动') === -1, '价格带说明已改为固定价值口径（不再提成色/抖动）', bandSummaryText);
    const formSummaryText = await text('#formSummary');
    check(formSummaryText.indexOf('普通 3★+') !== -1 && formSummaryText.indexOf('优质 4★+') !== -1 && formSummaryText.indexOf('稀有 5★+') !== -1 && formSummaryText.indexOf('67,107') !== -1, '三形态（普通/优质/稀有）期望与占比展示', formSummaryText);
    const firstDesc = await page.$eval('#itemRows textarea[data-index="0"][data-field="desc"]', (el) => el.value);
    check(firstDesc.length >= 15 && firstDesc.slice(-1) === '。', '编辑表格展示 i301 完整描述', firstDesc);
    await page.screenshot({ path: path.join(SHOTS, '01-offline-overview.png') });
    await page.screenshot({ path: path.join(SHOTS, '02-offline-fullpage.png'), fullPage: true });

    console.log('\n== 搜索与星级筛选 ==');
    await setInput('#searchInput', '黄金');
    const searchRows = await page.$$eval('#itemRows tr', (rows) => rows.length);
    check(searchRows > 0 && searchRows < 48 && (await text('#visibleCount')) === '显示 ' + searchRows + ' / 48 件', '搜索「黄金」过滤并更新计数', 'rows=' + searchRows + ' / ' + (await text('#visibleCount')));
    await setInput('#searchInput', '');
    check((await page.$$eval('#itemRows tr', (rows) => rows.length)) === 48, '清空搜索恢复 48 行');
    await page.click('#rarityFilters button[data-rarity="6"]');
    await sleep(120);
    const sixRows = await page.$$eval('#itemRows tr', (rows) => rows.length);
    check(sixRows === 12 && (await text('#visibleCount')) === '显示 12 / 48 件', '6★ 筛选显示 12 件', 'rows=' + sixRows);
    await page.click('#rarityFilters button[data-rarity="all"]');
    await sleep(120);

    console.log('\n== 实时校验：空描述与价格带重叠 ==');
    await setInput('#itemRows textarea[data-index="0"][data-field="desc"]', '');
    check((await text('#validationStatus')).indexOf('问题') !== -1, '清空描述后校验状态报错', await text('#validationStatus'));
    check(await page.$eval('#errorPanel', (el) => !el.hidden), '错误面板显示');
    check((await text('#errorList')).indexOf('缺少描述 desc') !== -1, '错误列表包含「缺少描述 desc」');
    check(await page.$eval('#itemRows textarea[data-index="0"][data-field="desc"]', (el) => el.classList.contains('invalid')), '问题字段标红（invalid）');
    await page.screenshot({ path: path.join(SHOTS, '03-validation-error.png') });

    await setInput('#itemRows textarea[data-index="0"][data-field="desc"]', originalItems[0].desc);
    check((await text('#validationStatus')) === '通过' && await page.$eval('#errorPanel', (el) => el.hidden), '恢复描述后校验重新通过');

    await setInput('#itemRows input[data-index="0"][data-field="basePrice"]', '30000');
    check((await text('#errorList')).indexOf('价格带重叠') !== -1, 'i301 固定价值改为 30000 触发价格带重叠');
    check((await text('#bandBody')).indexOf('重叠') !== -1, '固定价值区间表标出重叠');
    await page.screenshot({ path: path.join(SHOTS, '04-band-overlap.png') });

    await setInput('#itemRows input[data-index="0"][data-field="basePrice"]', '10204');
    check((await text('#validationStatus')) === '通过' && (await text('#bandBody')).indexOf('¥5,045 – ¥10,204') !== -1, '把 i301 固定价值改为 3★ 上限后校验通过且区间实时更新为 [5,045, 10,204]', await text('#bandBody'));
    await setInput('#itemRows input[data-index="0"][data-field="basePrice"]', String(originalItems[0].basePrice));
    check((await text('#validationStatus')) === '通过' && (await text('#bandBody')).indexOf('¥4,660 – ¥10,204') !== -1, '恢复 i301 固定价值后区间回到 [4,660, 10,204]');

    console.log('\n== 导出 JSON / CSV 下载 ==');
    // 确保恢复为原始目录（与工程一致）。
    const restored = await page.evaluate(() => window.__editor.snapshot());
    check(Core.serializeCatalog(restored) === realCatalogText, '页面恢复后的目录与工程 catalog.json 逐字一致');
    const exportedJson = await clickAndWaitDownload(page, DOWNLOADS, 'catalog.json', '#btnExportJson');
    const exportedText = fs.readFileSync(exportedJson, 'utf8');
    check(exportedText === realCatalogText, '导出 JSON 下载内容与工程 catalog.json 逐字一致', '下载 ' + Buffer.byteLength(exportedText) + ' 字节 vs 工程 ' + Buffer.byteLength(realCatalogText));
    fs.copyFileSync(exportedJson, path.join(DOWNLOADS, 'catalog-exported-canonical.json'));
    check((await text('#toast')).indexOf('已导出 catalog.json') !== -1, '导出 JSON 有 toast 反馈', await text('#toast'));

    const exportedCsv = await clickAndWaitDownload(page, DOWNLOADS, 'catalog.csv', '#btnExportCsv');
    const csvText = fs.readFileSync(exportedCsv, 'utf8');
    const csvRows = parseCsv(csvText);
    check(csvText.charCodeAt(0) === 0xFEFF && csvRows.length === 49 && csvRows[0].join(',') === 'id,rarity,name,category,basePrice,desc,glyph,accent,sub', '导出 CSV：UTF-8 BOM、表头正确、49 行（表头+48 件）', 'rows=' + csvRows.length);
    check(csvRows[1][0] === 'i301' && csvRows[1][2] === '复古游戏卡带' && csvRows[1][4] === '4660' && csvRows[1][5].length > 20, '导出 CSV 首行包含 i301 固定价值 4660 与完整描述');

    // 修改后再导出，验证导出的是当前编辑内容。
    await setInput('#itemRows input[data-index="0"][data-field="name"]', '复古游戏卡带·导出验证');
    const exportedEdited = await clickAndWaitDownload(page, DOWNLOADS, 'catalog.json', '#btnExportJson');
    const editedItems = JSON.parse(realCatalogText).items;
    editedItems[0].name = '复古游戏卡带·导出验证';
    const editedExportText = fs.readFileSync(exportedEdited, 'utf8');
    check(editedExportText === Core.serializeCatalog(editedItems.map(Core.normalizeItem)), '修改名称后导出 JSON 反映当前编辑内容');
    fs.renameSync(exportedEdited, path.join(DOWNLOADS, 'catalog-edited-export.json'));
    check(await page.$eval('#dirtyFlag', (el) => !el.hidden), '编辑后显示「有未保存修改」');

    console.log('\n== 导入 JSON 还原 ==');
    const importItems = JSON.parse(realCatalogText).items;
    importItems[0].name = '复古游戏卡带·导入验证';
    importItems[0].desc = '这是导入验证用的完整描述，包含逗号, 引号"与句号。';
    const importPath = path.join(EVIDENCE, 'import-test.json');
    fs.writeFileSync(importPath, Core.serializeCatalog(importItems.map(Core.normalizeItem)), 'utf8');
    let fileInput = await page.$('#fileImport');
    await fileInput.uploadFile(importPath);
    await waitFor(async () => (await page.evaluate(() => window.__editor.getItems()[0].name)) === '复古游戏卡带·导入验证', 5000, '导入生效');
    check((await page.$eval('#itemRows input[data-index="0"][data-field="name"]', (el) => el.value)) === '复古游戏卡带·导入验证', '导入后表格名称输入框更新');
    check((await page.$eval('#itemRows textarea[data-index="0"][data-field="desc"]', (el) => el.value)) === importItems[0].desc, '导入后描述（含逗号/引号）完整还原');
    check((await text('#validationStatus')) === '通过' && (await text('#toast')).indexOf('已导入') !== -1, '导入后校验通过并提示', await text('#toast'));
    await page.screenshot({ path: path.join(SHOTS, '05-imported-json.png') });
    // 上传原始 catalog.json 还原
    fileInput = await page.$('#fileImport');
    await fileInput.uploadFile(REAL_CATALOG);
    await waitFor(async () => (await page.evaluate(() => window.__editor.getItems()[0].name)) === '复古游戏卡带', 5000, '还原原始目录');
    check((await page.evaluate(() => window.CatalogCore.serializeCatalog(window.__editor.getItems()))) === realCatalogText && await page.$eval('#dirtyFlag', (el) => el.hidden), '导入原始 catalog.json 后恢复且不再脏标记');

    // ================= 本地服务器模式 + 写回 =================
    console.log('\n== 本地服务器模式：保存回工程（临时副本）==');
    await page.goto('http://127.0.0.1:' + port + '/', { waitUntil: 'load' });
    await page.waitForFunction('window.__editorReady === true', { timeout: 12000 });
    check((await text('#modeBadge')).indexOf('本地服务器模式') !== -1, '徽标显示本地服务器模式', await text('#modeBadge'));
    check(!(await page.$eval('#btnSave', (el) => el.disabled)), '服务器模式且校验通过时「保存回工程」可用');
    check((await text('#efcValue')) === '¥166,153,129', '服务器模式载入的目录经济值一致（¥166,153,129）');

    const savedName = '复古游戏卡带·网页保存验证';
    await setInput('#itemRows input[data-index="0"][data-field="name"]', savedName);
    await setInput('#itemRows textarea[data-index="0"][data-field="desc"]', '晴空游园会换图验证');
    await page.click('#itemRows button[data-action="pick-icon"][data-index="0"]');
    check(await checkThumbnails('#iconPickerGrid canvas'), '服务器模式下 48 个选项均已绘制');
    await page.screenshot({ path: path.join(SHOTS, '07-picker.png') });
    await page.click('#iconPickerGrid .icon-option[data-glyph="cat"]');
    check(await page.$eval('#dirtyFlag', (el) => !el.hidden), '修改后出现未保存标记');
    await page.click('#btnSave');
    await waitFor(async () => {
      const t = await page.$eval('#toast', (el) => el.textContent);
      return t.indexOf('已写回工程') !== -1;
    }, 8000, '写回成功 toast');
    await sleep(150);
    check(await page.$eval('#dirtyFlag', (el) => el.hidden), '写回成功后未保存标记消失');
    const savedText = fs.readFileSync(tempCatalog, 'utf8');
    const expectedSaved = JSON.parse(realCatalogText).items;
    expectedSaved[0].name = savedName;
    expectedSaved[0].desc = '晴空游园会换图验证';
    expectedSaved[0].glyph = 'cat';
    fs.writeFileSync(path.join(EVIDENCE, 'saved-test.json'), savedText);
    const expectedSavedText = Core.serializeCatalog(expectedSaved.map(Core.normalizeItem));
    check(savedText === expectedSavedText, '写回的工程 catalog.json（临时副本）内容与格式正确（逐字）', '写入 ' + Buffer.byteLength(savedText) + ' 字节');
    check(fs.readFileSync(path.join(tempDir, 'catalog.json'), 'utf8') === expectedSavedText, '写回同时同步 tools/catalog-editor/catalog.json 镜像');
    const dataJsAfter = fs.readFileSync(path.join(tempDir, 'catalog-data.js'), 'utf8');
    check(dataJsAfter.indexOf(savedName) !== -1, '写回同时同步离线内嵌 catalog-data.js');
    await page.screenshot({ path: path.join(SHOTS, '06-server-saved.png') });
    console.log('服务器日志（片段）：' + serverLog.join('').split('\n').slice(0, 3).join(' | ').replace(/\s+/g, ' ').slice(0, 300));

    await page.reload({ waitUntil: 'load' });
    await page.waitForFunction('window.__editorReady === true', { timeout: 12000 });
    check((await page.$eval('#itemRows input[data-index="0"][data-field="name"]', (el) => el.value)) === savedName, '刷新页面后服务器返回的 catalog.json 保留写回内容');
    check((await text('#validationStatus')) === '通过', '写回并刷新后校验仍通过');

    // 服务端校验：直接 POST 非法目录必须 400 且不改写文件。
    const badResp = await page.evaluate(async () => {
      const res = await fetch('api/save', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ items: [] })
      });
      return { status: res.status, body: await res.json() };
    });
    check(badResp.status === 400 && badResp.body && badResp.body.ok === false && badResp.body.errors && badResp.body.errors.some((m) => m.indexOf('目录应为 48 件藏品') !== -1), '服务端拒绝非法目录（400 + 错误列表）', JSON.stringify(badResp).slice(0, 200));
    check(fs.readFileSync(tempCatalog, 'utf8') === expectedSavedText, '非法保存请求没有改动临时工程 catalog.json');

    // 校验失败时 UI 保存按钮禁用。
    await setInput('#itemRows input[data-index="0"][data-field="basePrice"]', '999999');
    check(await page.$eval('#btnSave', (el) => el.disabled), '校验失败时「保存回工程」按钮禁用');
    await setInput('#itemRows input[data-index="0"][data-field="basePrice"]', String(originalItems[0].basePrice));

    check(pageErrors.length === 0, '页面无未捕获 JS 异常', pageErrors.join(' | '));
    // 上面故意 POST 了非法目录来验证服务端 400 校验，浏览器会为这次请求记录一条 "status of 400" 资源日志；其余 console error 均视为失败。
    const unexpectedConsoleErrors = consoleErrors.filter((m) => m.indexOf('status of 400') === -1);
    check(unexpectedConsoleErrors.length === 0, '页面控制台无 error（除故意触发的 400 校验请求）', unexpectedConsoleErrors.join(' | '));

    // 真实工程 catalog.json 未被验证过程修改。
    check(fs.readFileSync(REAL_CATALOG, 'utf8') === realCatalogText, '验证过程未改动真实工程 Assets/Resources/Catalog/catalog.json');
    check(fs.readFileSync(path.join(HERE, 'catalog.json'), 'utf8') === realCatalogText, '验证过程未改动 tools/catalog-editor/catalog.json 镜像');
  } catch (err) {
    failures++;
    console.log('失败 浏览器验证异常：' + (err && err.stack ? err.stack : err));
    records.push({ ok: false, name: '浏览器验证异常', detail: String(err && err.message ? err.message : err) });
  } finally {
    try { if (page) await page.close(); } catch (e) { /* ignore */ }
    try { await browser.close(); } catch (e) { /* ignore */ }
    try { server.kill(); } catch (e) { /* ignore */ }
    await sleep(300);
    try { fs.rmSync(tempDir, { recursive: true, force: true }); } catch (e) { /* ignore */ }
  }

  const summary = { when: new Date().toISOString(), passes: passes, failures: failures, checks: records };
  fs.writeFileSync(path.join(EVIDENCE, 'browser-verify-summary.json'), JSON.stringify(summary, null, 2) + '\n', 'utf8');
  console.log('\n汇总：通过 ' + passes + '，失败 ' + failures + '；截图目录：' + SHOTS);
  process.exitCode = failures === 0 ? 0 : 1;
}

main().catch((err) => { console.error(err); process.exit(1); });
