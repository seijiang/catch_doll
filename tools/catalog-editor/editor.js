// 藏品配表工坊 · 页面交互（纯原生 JS，无外部依赖）
(function () {
  'use strict';

  var Core = window.CatalogCore;
  var $ = function (id) { return document.getElementById(id); };
  var ATLAS_GLYPHS = [
    'cassette', 'cat', 'bottle', 'robot', 'orb', 'vinyl', 'camera', 'musicbox',
    'vase', 'gem', 'badge', 'headset', 'watch', 'mecha', 'perfume', 'synth',
    'cube', 'butterfly', 'ring', 'globe', 'mask', 'gem2', 'sneaker', 'scale',
    'bear', 'tourbillon', 'scarab', 'egg', 'console', 'sunmask', 'meteor', 'pegasus',
    'scepter', 'diamond', 'seal', 'car', 'ruby', 'dragon', 'crown', 'phoenix',
    'key', 'orrery', 'god_doll', 'starcore', 'sword', 'blackcard', 'chalice', 'escape_key'
  ];
  // 离线模式也使用同源的图像数据，避免本地文件污染画布。整个选择器共用一次解码。
  var atlas = new Image();
  atlas.src = window.CATALOG_ATLAS_DATA;
  var atlasReady = atlas.decode().then(function () { return true; }, function () { return false; });

  var state = {
    items: [],
    originalItems: [],
    originalText: '',
    sourceLabel: '',
    mode: 'file', // 'file' 离线文件模式 / 'http' 本地服务器模式
    search: '',
    rarityFilter: 'all',
    dirty: false,
    saving: false
  };
  var toastTimer = null;

  function esc(value) {
    return String(value === null || value === undefined ? '' : value)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function showToast(message, kind) {
    var el = $('toast');
    el.textContent = message;
    el.className = 'toast' + (kind ? ' ' + kind : '');
    el.hidden = false;
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { el.hidden = true; }, 4400);
  }

  // ---------- 载入 / 同步 ----------
  async function loadInitial() {
    var items = null;
    var label = '';
    if (state.mode === 'http') {
      try {
        var res = await fetch('catalog.json', { cache: 'no-store' });
        if (res.ok) {
          var text = await res.text();
          var parsed = Core.parseCatalog(text);
          if (parsed.ok) {
            items = parsed.items;
            label = 'catalog.json（本地服务器）';
            state.originalText = Core.serializeCatalog(items);
          }
        }
      } catch (e) {
        items = null;
      }
    }
    if (!items) {
      var embedded = window.CATALOG_DATA;
      if (embedded && Array.isArray(embedded.items)) {
        items = embedded.items.map(Core.normalizeItem);
        label = 'catalog-data.js（离线内嵌数据）';
        state.originalText = Core.serializeCatalog(items);
      }
    }
    if (!items) {
      showToast('无法载入藏品数据：缺少 catalog.json / catalog-data.js', 'error');
      return false;
    }
    state.items = Core.cloneItems(items);
    state.originalItems = Core.cloneItems(items);
    state.sourceLabel = label;
    state.dirty = false;
    state.saving = false;
    renderAll();
    return true;
  }

  function renderAll() {
    renderStaticUpgrades();
    renderTable();
    markDirty();
    updateValidation();
  }

  // ---------- 静态：升级成本表 ----------
  function renderStaticUpgrades() {
    var costs = Core.upgradeCosts();
    var rows = costs.map(function (d) {
      return '<tr>' +
        '<td><span class="up-name">' + esc(d.name) + '</span><span class="up-id">' + esc(d.id) + '</span></td>' +
        '<td class="num">' + Core.formatInt(d.baseCost) + '</td>' +
        '<td class="num">×' + d.costScale.toFixed(2) + '</td>' +
        '<td class="num">' + d.maxLevel + '</td>' +
        '<td class="num">' + Core.formatInt(d.total) + '</td>' +
        '</tr>';
    }).join('');
    $('upgradeBody').innerHTML = rows;
    var total = costs.reduce(function (a, d) { return a + d.total; }, 0);
    $('upgradeTotal').textContent = '全部升级总成本 = ¥' + Core.formatInt(total) + '（' + costs.length + ' 项）。校验要求：ExpectedFullClearBase ≥ 1.15 × (1 亿 + 该总成本)。';
  }

  // ---------- 表格渲染 ----------
  function matchesFilter(it) {
    if (state.rarityFilter !== 'all' && it.rarity !== Number(state.rarityFilter)) return false;
    if (!state.search) return true;
    var hay = [it.id, it.name, it.category, it.desc, it.glyph, String(it.rarity), it.accent, it.sub].join(' ').toLowerCase();
    return hay.indexOf(state.search) !== -1;
  }

  function rowHtml(it, index) {
    var validRarity = Core.RARITY_KEYS.indexOf(it.rarity) !== -1;
    var rarityOptions = '<option value=""' + (validRarity ? '' : ' selected') + '>—</option>' + Core.RARITY_KEYS.map(function (r) {
      return '<option value="' + r + '"' + (it.rarity === r ? ' selected' : '') + '>' + Core.RARITY_META[r].label + '</option>';
    }).join('');
    var accentHex = /^#[0-9a-fA-F]{6}$/.test(it.accent) ? it.accent : '#000000';
    var subHex = /^#[0-9a-fA-F]{6}$/.test(it.sub) ? it.sub : '#000000';
    var priceValue = Number.isFinite(it.basePrice) ? String(it.basePrice) : '';
    return '<tr id="row-' + index + '" class="rarity-row r' + (validRarity ? it.rarity : 0) + '" data-row="' + index + '">' +
      '<td class="col-index">' + (index + 1) + '</td>' +
      '<td class="col-id"><input class="cell-input mono" data-index="' + index + '" data-field="id" value="' + esc(it.id) + '" aria-label="第' + (index + 1) + '项 ID" spellcheck="false"></td>' +
      '<td class="col-rarity"><select class="cell-input" data-index="' + index + '" data-field="rarity" aria-label="第' + (index + 1) + '项 星级">' + rarityOptions + '</select></td>' +
      '<td class="col-name"><input class="cell-input" data-index="' + index + '" data-field="name" value="' + esc(it.name) + '" aria-label="第' + (index + 1) + '项 名称"></td>' +
      '<td class="col-category"><input class="cell-input" data-index="' + index + '" data-field="category" value="' + esc(it.category) + '" aria-label="第' + (index + 1) + '项 类别"></td>' +
      '<td class="col-price"><input class="cell-input number" type="number" min="1" step="1" data-index="' + index + '" data-field="basePrice" value="' + priceValue + '" aria-label="第' + (index + 1) + '项 固定价值"></td>' +
      '<td class="col-desc"><textarea class="cell-input desc" rows="2" data-index="' + index + '" data-field="desc" aria-label="第' + (index + 1) + '项 描述">' + esc(it.desc) + '</textarea></td>' +
      '<td class="col-icon"><div class="icon-cell"><span class="item-icon" data-glyph="' + esc(it.glyph) + '" role="img" aria-label="' + esc(it.name) + ' 图标"></span><button type="button" class="icon-action" data-action="pick-icon" data-index="' + index + '">换图</button><button type="button" class="icon-action subtle" data-action="export-icon" data-index="' + index + '">PNG</button></div></td>' +
      '<td class="col-glyph"><input class="cell-input mono" data-index="' + index + '" data-field="glyph" value="' + esc(it.glyph) + '" aria-label="第' + (index + 1) + '项 Glyph" spellcheck="false"></td>' +
      '<td class="col-color"><div class="color-cell"><input type="color" data-index="' + index + '" data-field="accent" data-kind="color" value="' + accentHex.toLowerCase() + '" aria-label="第' + (index + 1) + '项 主色取色"><input class="cell-input mono hex" data-index="' + index + '" data-field="accent" data-kind="hex" value="' + esc(it.accent) + '" aria-label="第' + (index + 1) + '项 主色值" spellcheck="false"></div></td>' +
      '<td class="col-color"><div class="color-cell"><input type="color" data-index="' + index + '" data-field="sub" data-kind="color" value="' + subHex.toLowerCase() + '" aria-label="第' + (index + 1) + '项 副色取色"><input class="cell-input mono hex" data-index="' + index + '" data-field="sub" data-kind="hex" value="' + esc(it.sub) + '" aria-label="第' + (index + 1) + '项 副色值" spellcheck="false"></div></td>' +
      '</tr>';
  }

  function renderTable() {
    var parts = [];
    state.items.forEach(function (it, index) {
      if (matchesFilter(it)) parts.push(rowHtml(it, index));
    });
    $('itemRows').innerHTML = parts.length
      ? parts.join('')
      : '<tr class="empty-row"><td colspan="11">没有匹配的藏品，试试清除搜索或切换星级筛选。</td></tr>';
    $('visibleCount').textContent = '显示 ' + parts.length + ' / ' + state.items.length + ' 件';
    document.querySelectorAll('#itemRows .item-icon').forEach(function (el) {
      paintIcon(el, el.dataset.glyph);
    });
  }

  function drawTile(canvas, index) {
    var size = atlas.naturalWidth / 8;
    var ctx = canvas.getContext('2d');
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(atlas, (index % 8) * size, Math.floor(index / 8) * size, size, size, 0, 0, canvas.width, canvas.height);
  }

  async function paintIcon(el, glyph) {
    var index = ATLAS_GLYPHS.indexOf(glyph);
    el.dataset.glyph = glyph;
    el.replaceChildren();
    var ok = index >= 0 && await atlasReady;
    if (el.dataset.glyph !== glyph) return;
    el.classList.toggle('missing', !ok);
    if (!ok) return;
    var tile = document.createElement('canvas');
    tile.width = tile.height = 144;
    drawTile(tile, index);
    el.appendChild(tile);
  }

  // ---------- 编辑 ----------
  function onTableInput(e) {
    var el = e.target;
    if (!el || !el.dataset || el.dataset.index === undefined || !el.dataset.field) return;
    var index = Number(el.dataset.index);
    var field = el.dataset.field;
    var it = state.items[index];
    if (!it) return;
    var kind = el.dataset.kind;
    if (field === 'rarity') {
      it.rarity = el.value === '' ? NaN : Number(el.value);
    } else if (field === 'basePrice') {
      var raw = String(el.value).trim();
      it.basePrice = raw === '' ? NaN : Number(raw);
    } else if (kind === 'color') {
      it[field] = String(el.value).toUpperCase();
      var hexInput = el.parentElement.querySelector('input[data-kind="hex"]');
      if (hexInput) hexInput.value = it[field];
    } else if (kind === 'hex') {
      it[field] = String(el.value).trim().toUpperCase();
      if (/^#[0-9A-F]{6}$/.test(it[field])) {
        var picker = el.parentElement.querySelector('input[data-kind="color"]');
        if (picker) picker.value = it[field].toLowerCase();
      }
    } else {
      it[field] = el.value;
      if (field === 'glyph') paintIcon(el.closest('tr').querySelector('.item-icon'), el.value);
      if (field === 'name') el.closest('tr').querySelector('.item-icon').setAttribute('aria-label', el.value + ' 图标');
    }
    markDirty();
    updateValidation();
  }

  async function exportIcon(index) {
    var it = state.items[index];
    var atlasIndex = ATLAS_GLYPHS.indexOf(it && it.glyph);
    if (!it || atlasIndex < 0) { showToast('当前 Glyph 不在游戏 8×6 图集中，无法导出 PNG', 'error'); return; }
    var name = (it.id || 'icon-' + (index + 1)) + '-' + it.glyph + '.png';
    try {
      if (!await atlasReady) throw new Error('图集解码失败');
      var size = Math.floor(atlas.naturalWidth / 8);
      var canvas = document.createElement('canvas');
      canvas.width = size; canvas.height = size;
      drawTile(canvas, atlasIndex);
      canvas.toBlob(function (blob) {
        if (!blob) { showToast('PNG 生成失败', 'error'); return; }
        downloadBlob(name, blob, 'image/png');
        showToast('已生成 ' + name + '（' + size + '×' + size + ' PNG）', 'success');
      }, 'image/png');
    } catch (e) {
      showToast('图集读取失败，请用配表工坊启动器重新同步', 'error');
    }
  }

  function openIconPicker(index) {
    var picker = $('iconPicker');
    $('iconPickerTitle').textContent = '选择图标 · ' + (state.items[index] ? state.items[index].name : '藏品');
    var html = ATLAS_GLYPHS.map(function (glyph) {
      return '<button type="button" class="icon-option" data-glyph="' + glyph + '" aria-pressed="' + (glyph === state.items[index].glyph) + '"><span class="item-icon"></span><span>' + glyph + '</span></button>';
    }).join('');
    $('iconPickerGrid').innerHTML = html;
    $('iconPickerGrid').querySelectorAll('.icon-option').forEach(function (el) { paintIcon(el.firstElementChild, el.dataset.glyph); });
    picker.dataset.itemIndex = String(index);
    picker.hidden = false;
    ($('iconPickerGrid').querySelector('[aria-pressed="true"]') || $('btnCloseIconPicker')).focus();
  }

  function closeIconPicker() { $('iconPicker').hidden = true; }

  function chooseIcon(glyph) {
    var picker = $('iconPicker');
    var index = Number(picker.dataset.itemIndex);
    if (!state.items[index]) return;
    state.items[index].glyph = glyph;
    closeIconPicker();
    renderTable();
    updateValidation();
    markDirty();
    showToast('已将「' + state.items[index].name + '」图标换为 ' + glyph, 'success');
  }

  function markDirty() {
    var dirty = Core.serializeCatalog(state.items) !== Core.serializeCatalog(state.originalItems);
    state.dirty = dirty;
    $('dirtyFlag').hidden = !dirty;
  }

  // ---------- 校验 / 经济面板 ----------
  function updateValidation() {
    var result = Core.validateItems(state.items);
    var inputs = document.querySelectorAll('#itemRows [data-index][data-field]');
    inputs.forEach(function (el) {
      var idx = Number(el.dataset.index);
      var field = el.dataset.field;
      var isBad = !!(result.bad[idx] && result.bad[idx][field]);
      el.classList.toggle('invalid', isBad);
      if (isBad) el.setAttribute('aria-invalid', 'true');
      else el.removeAttribute('aria-invalid');
    });

    var statusEl = $('validationStatus');
    var hintEl = $('validationHint');
    if (result.ok) {
      statusEl.textContent = '通过';
      statusEl.dataset.state = 'pass';
      hintEl.textContent = '48 / 48 件藏品完整：id 唯一、必填字段齐全、星级 3–6、价格带不重叠。';
    } else {
      statusEl.textContent = result.errors.length + ' 个问题';
      statusEl.dataset.state = 'fail';
      hintEl.textContent = result.errors.length ? result.errors[0].message + (result.errors.length > 1 ? ' …' : '') : '';
    }

    var errorPanel = $('errorPanel');
    if (result.ok) {
      errorPanel.hidden = true;
      $('errorList').innerHTML = '';
      $('errorCount').textContent = '';
    } else {
      errorPanel.hidden = false;
      $('errorCount').textContent = '（' + result.errors.length + ' 项）';
      $('errorList').innerHTML = result.errors.map(function (err) {
        return '<li>' + esc(err.message) + '</li>';
      }).join('');
    }

    updateEconomy();
    updateSaveButton(result);
  }

  function updateEconomy() {
    var eco = Core.economySummary(state.items);
    var efcEl = $('efcValue');
    var efcExactEl = $('efcExact');
    var reqBaseEl = $('requiredBaseValue');
    var req115El = $('required115Value');
    var marginEl = $('marginValue');
    var ratioEl = $('ratioValue');

    reqBaseEl.textContent = '¥' + Core.formatInt(eco.requiredBase);
    req115El.textContent = '1.15× = ' + Core.formatFixed(eco.required115, 2) + '（含全升级成本 ¥' + Core.formatInt(eco.totalUpgradeCost) + '）';

    if (!eco.validBands) {
      efcEl.textContent = '—';
      efcExactEl.textContent = '固定价值数据不完整（3–6★ 每档至少需要 1 件有效价格）';
      marginEl.textContent = '—';
      marginEl.dataset.state = 'fail';
      ratioEl.textContent = '无法计算：请先修复固定价值与星级';
      renderBandTable(eco);
      return;
    }

    efcEl.textContent = '¥' + Core.formatInt(eco.rounded);
    efcExactEl.textContent = '精确值 ' + Core.formatFixed(eco.exact, 2) + ' · ' + Core.INITIAL_DOLL_COUNT + ' 只 × 形态 85/12/3% 星数池（固定价值）';
    var marginRounded = Math.round(eco.margin);
    marginEl.textContent = (marginRounded >= 0 ? '+' : '−') + '¥' + Core.formatInt(Math.abs(marginRounded));
    marginEl.dataset.state = eco.passes ? 'pass' : 'fail';
    ratioEl.textContent = '比值 ' + eco.ratio.toFixed(4) + ' · ' + (eco.passes
      ? '满足 ExpectedFullClearBase ≥ 1.15 × (1 亿 + 全升级成本)'
      : '未满足 ≥ 1.15× 余量：请调整固定价值或降低升级成本');
    renderBandTable(eco);
  }

  function renderBandTable(eco) {
    var bands = eco.bands;
    var rows = Core.RARITY_KEYS.map(function (r) {
      var meta = Core.RARITY_META[r];
      var b = bands[r];
      var bandText = (b && b.min !== null && b.max !== null) ? '¥' + Core.formatInt(b.min) + ' – ¥' + Core.formatInt(b.max) : '—';
      var expectedText = (eco.validBands && eco.perRarity && eco.perRarity[r] !== null && eco.perRarity[r] !== undefined)
        ? '¥' + Core.formatInt(Math.round(eco.perRarity[r])) : '—';
      var gapText = '—';
      var gapClass = '';
      if (r < 6) {
        var next = bands[r + 1];
        if (b && b.min !== null && next && next.min !== null) {
          if (b.max < next.min) { gapText = '✓ ' + Core.formatInt(b.max) + ' < ' + Core.formatInt(next.min); gapClass = 'gap-ok'; }
          else { gapText = '✗ 重叠'; gapClass = 'gap-bad'; }
        } else { gapText = '—'; gapClass = 'gap-bad'; }
      }
      return '<tr>' +
        '<td class="star-cell" style="color:' + meta.color + '">' + meta.label + '</td>' +
        '<td class="num">' + (b ? b.count : 0) + '</td>' +
        '<td>' + bandText + '</td>' +
        '<td class="num">' + expectedText + '</td>' +
        '<td class="' + gapClass + '">' + gapText + '</td>' +
        '</tr>';
    }).join('');
    $('bandBody').innerHTML = rows;

    $('bandSummary').textContent = '期望单件面价 = 该星级固定价值（basePrice）算术平均值（同物品同价）；形态期望单件见下方；ExpectedFullClearBase 再按 85% / 12% / 3% 形态占比加权 × ' + Core.INITIAL_DOLL_COUNT + ' 只。';

    var formHtml = Core.FORMS.map(function (f) {
      var exp = '—';
      if (eco.validBands && eco.perForm) {
        var found = eco.perForm.filter(function (x) { return x.tier === f.tier; })[0];
        if (found) exp = '¥' + Core.formatInt(Math.round(found.expected));
      }
      return '<span class="form-chip"><span class="dot" style="background:' + f.accent + '"></span>' +
        esc(f.name) + ' ' + f.minRarity + '★+ <span class="muted">' + Math.round(f.weight * 100) + '% · 期望单件 ' + exp + '</span></span>';
    }).join('');
    $('formSummary').innerHTML = formHtml;
  }

  // ---------- 保存 / 导入 / 导出 ----------
  function updateSaveButton(result) {
    var btn = $('btnSave');
    var canSave = state.mode === 'http' && result.ok && !state.saving;
    btn.disabled = !canSave;
    if (state.mode !== 'http') {
      btn.title = '离线文件模式无法直接写回：请运行 python tools/catalog-editor/serve.py 后访问 http://127.0.0.1:8765/';
    } else if (!result.ok) {
      btn.title = '校验未通过，修复后再写回工程';
    } else {
      btn.title = '把当前目录写回 Assets/Resources/Catalog/catalog.json，并同步 catalog.json / catalog-data.js';
    }
  }

  function downloadBlob(filename, text, mime) {
    var blob = new Blob([text], { type: mime });
    var url = URL.createObjectURL(blob);
    var a = document.createElement('a');
    a.href = url;
    a.download = filename;
    a.style.display = 'none';
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 2000);
  }

  function exportJson() {
    var result = Core.validateItems(state.items);
    var text = Core.serializeCatalog(state.items);
    downloadBlob('catalog.json', text, 'application/json;charset=utf-8');
    showToast(result.ok
      ? '已导出 catalog.json（与工程 catalog.json 格式逐字一致）'
      : '已导出 catalog.json；注意当前有 ' + result.errors.length + ' 个校验问题，游戏加载时会回退内置目录',
      result.ok ? 'success' : 'error');
  }

  function exportCsv() {
    var result = Core.validateItems(state.items);
    downloadBlob('catalog.csv', Core.toCsv(state.items), 'text/csv;charset=utf-8');
    showToast(result.ok
      ? '已导出 catalog.csv（UTF-8 BOM + CRLF，48 行数据）'
      : '已导出 catalog.csv；注意当前有 ' + result.errors.length + ' 个校验问题',
      result.ok ? 'success' : 'error');
  }

  function onImportFile(e) {
    var input = e.target;
    var file = input.files && input.files[0];
    if (!file) return;
    var reader = new FileReader();
    reader.onload = function () {
      var parsed = Core.parseCatalog(String(reader.result));
      if (!parsed.ok) {
        showToast('导入失败：' + parsed.error, 'error');
        input.value = '';
        return;
      }
      state.items = parsed.items.map(Core.normalizeItem);
      state.search = '';
      $('searchInput').value = '';
      state.rarityFilter = 'all';
      setActiveChip('all');
      markDirty();
      renderAll();
      var v = Core.validateItems(state.items);
      showToast(v.ok
        ? '已导入 ' + state.items.length + ' 件藏品（校验通过）'
        : '已导入 ' + state.items.length + ' 件藏品；校验发现 ' + v.errors.length + ' 个问题',
        v.ok ? 'success' : 'error');
      input.value = '';
    };
    reader.onerror = function () {
      showToast('读取文件失败，请重试', 'error');
      input.value = '';
    };
    reader.readAsText(file, 'utf-8');
  }

  async function saveToProject() {
    var result = Core.validateItems(state.items);
    if (!result.ok) { showToast('校验未通过，无法写回工程；请先修复 ' + result.errors.length + ' 个问题', 'error'); return; }
    if (state.mode !== 'http') {
      showToast('离线文件模式无法直接写回：请运行 python tools/catalog-editor/serve.py 后访问 http://127.0.0.1:8765/', 'error');
      return;
    }
    if (state.saving) return;
    state.saving = true;
    updateSaveButton(result);
    try {
      var res = await fetch('api/save', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: Core.serializeCatalog(state.items)
      });
      var data = null;
      try { data = await res.json(); } catch (e) { data = null; }
      if (!res.ok || !data || !data.ok) {
        var msg = (data && data.errors && data.errors.join('\n')) || (data && data.error) || ('HTTP ' + res.status);
        throw new Error(msg);
      }
      state.originalItems = Core.cloneItems(state.items);
      state.originalText = Core.serializeCatalog(state.items);
      state.dirty = false;
      $('dirtyFlag').hidden = true;
      showToast('已写回工程 catalog.json：' + data.catalogPath + '\n并同步 catalog.json / catalog-data.js（' + data.items + ' 件，' + data.bytes + ' 字节）', 'success');
    } catch (err) {
      showToast('保存失败：' + (err && err.message ? err.message : String(err)), 'error');
    } finally {
      state.saving = false;
      updateValidation();
    }
  }

  async function reloadFromSource() {
    if (state.dirty && !window.confirm('放弃当前未保存的修改并重新载入？')) return;
    var ok = await loadInitial();
    if (ok) showToast('已重新载入：' + state.sourceLabel, 'success');
  }

  // ---------- 事件绑定 ----------
  function setActiveChip(value) {
    var chips = document.querySelectorAll('#rarityFilters .chip');
    chips.forEach(function (chip) { chip.classList.toggle('active', chip.dataset.rarity === value); });
  }

  function bindEvents() {
    $('itemRows').addEventListener('input', onTableInput);
    $('itemRows').addEventListener('change', onTableInput);
    $('itemRows').addEventListener('click', function (e) {
      var action = e.target && e.target.dataset ? e.target.dataset.action : '';
      if (action === 'pick-icon') openIconPicker(Number(e.target.dataset.index));
      if (action === 'export-icon') exportIcon(Number(e.target.dataset.index));
    });
    $('iconPickerGrid').addEventListener('click', function (e) {
      var option = e.target.closest ? e.target.closest('.icon-option') : null;
      if (option) chooseIcon(option.dataset.glyph);
    });
    $('btnCloseIconPicker').addEventListener('click', closeIconPicker);
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !$('iconPicker').hidden) closeIconPicker(); });
    $('iconPicker').addEventListener('click', function (e) { if (e.target === $('iconPicker')) closeIconPicker(); });

    $('searchInput').addEventListener('input', function (e) {
      state.search = e.target.value.trim().toLowerCase();
      renderTable();
      updateValidation();
    });
    $('rarityFilters').addEventListener('click', function (e) {
      var btn = e.target.closest ? e.target.closest('button[data-rarity]') : null;
      if (!btn) return;
      state.rarityFilter = btn.dataset.rarity;
      setActiveChip(state.rarityFilter);
      renderTable();
      updateValidation();
    });

    $('btnExportJson').addEventListener('click', exportJson);
    $('btnExportCsv').addEventListener('click', exportCsv);
    $('btnImport').addEventListener('click', function () { $('fileImport').click(); });
    $('fileImport').addEventListener('change', onImportFile);
    $('btnReload').addEventListener('click', reloadFromSource);
    $('btnSave').addEventListener('click', saveToProject);
  }

  async function init() {
    state.mode = (location.protocol === 'http:' || location.protocol === 'https:') ? 'http' : 'file';
    var badge = $('modeBadge');
    if (state.mode === 'http') {
      badge.textContent = '本地服务器模式 · 可写回工程';
      badge.classList.add('server');
    } else {
      badge.textContent = '离线文件模式 · 下载/导入可用';
      badge.classList.remove('server');
    }
    bindEvents();
    var ok = await loadInitial();
    window.__editorReady = !!ok;
    window.__editor = {
      getItems: function () { return state.items; },
      snapshot: function () { return JSON.parse(JSON.stringify(state.items)); },
      validate: function () { return Core.validateItems(state.items); },
      economy: function () { return Core.economySummary(state.items); }
    };
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
