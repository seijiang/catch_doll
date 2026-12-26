// 亿万娃娃屋 · 配表工坊 · 页面交互
// 依赖：config-core.js（window.ConfigCore）；数据与保存全部通过同源本地服务器（serve.py）。
// 设计：状态只在内存中改；输入时实时校验；「保存回工程」POST 整份工作区，全部校验通过才原子写三份文件。
(function () {
  'use strict';

  var Core = window.ConfigCore;
  var $ = function (id) { return document.getElementById(id); };

  var TABLE_NAMES = { items: '物品表', upgrades: '强化表', consumables: '道具表', localization: '本地化表' };

  var TAB_META = {
    items: {
      title: '物品表',
      hint: '48 件藏品 · 全部字段可直接改。改中文名 / 类别 / 描述会联动替换本地化旧键；改 English 会同步本地化同一条目（同一中文的行共用英文）。',
      footnote: '规则：恰好 48 条；id 唯一非空；rarity 3–6；basePrice 正整数；每个星级至少 1 件；相邻星级价格带 max[r] < min[r+1]；accent / sub 为 #RRGGBB；中英文文本非空。'
    },
    upgrades: {
      title: '强化表',
      hint: '6 项强化 · id 只读，不可新增 / 删除；step 为每级数值步进（如 0.05 = 每级 +0.05）。「每级效果」列随 step 实时更新。',
      footnote: '规则：恰好 6 条且 id 固定为 clawSize、valueMult、clawGrip、luck、clawSpeed、critSell；maxLevel 1–99；baseCost 正整数；costScale 1–3；step > 0 且 ≤ 1；中英文与 tag 非空。'
    },
    consumables: {
      title: '道具表',
      hint: '2 项道具 · id 只读，不可新增 / 删除；基础成本为正整数；中英文与 tag 非空。',
      footnote: '规则：恰好 2 条且 id 固定为 fever_charm、gold_bless；baseCost 正整数；中英文与 tag 非空。'
    },
    localization: {
      title: '本地化文本表',
      hint: '代码精确词条（内置）的中文原文只读、不可删除；可改英文、新增自定义词条并删除新增行。物品 / 强化 / 道具表的 English 列与本表共用同一条目。',
      footnote: '规则：中文原文非空且唯一、English 非空；内置键不可删除（表内中文改名除外）；被表引用的自定义行需先在对应表改名后才能删除。'
    }
  };

  var els = {};
  var state = null;
  var savedSnapshot = '';
  var loaded = false;
  var loading = false;
  var saving = false;
  var offline = false;
  var currentTab = 'items';
  var validation = { ok: false, errors: [], bad: {} };
  var serverErrors = [];
  var saveSummary = null;
  var locFilter = '';
  var locShownCount = 0;
  var toastTimer = null;

  // ===================== 小工具 =====================

  function esc(value) {
    return String(value === null || value === undefined ? '' : value)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function text(value) { return Core.text(value); }

  function nf(n) {
    var s = String(n === null || n === undefined ? 0 : n);
    return s.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  }

  function pad2(n) { return (n < 10 ? '0' : '') + n; }

  function formatClock(iso) {
    try {
      var d = new Date(iso);
      if (isNaN(d.getTime())) return '';
      return pad2(d.getHours()) + ':' + pad2(d.getMinutes()) + ':' + pad2(d.getSeconds());
    } catch (e) { return ''; }
  }

  function formatSummary(s) {
    if (!s) return '';
    var clock = formatClock(s.savedAt);
    var parts = [];
    parts.push('已保存' + (clock ? ' ' + clock : ''));
    parts.push('物品 ' + s.items);
    parts.push('强化 ' + s.upgrades);
    parts.push('道具 ' + s.consumables);
    parts.push('本地化 ' + s.localizationEntries + ' 条');
    parts.push(nf(s.totalBytes) + ' 字节');
    if (s.renamedOldKeys && s.renamedOldKeys.length) parts.push('替换旧中文键 ' + s.renamedOldKeys.length + ' 个');
    if (s.addedFromTables && s.addedFromTables.length) parts.push('表文本补入本地化 ' + s.addedFromTables.length + ' 条');
    return parts.join(' · ');
  }

  // ===================== 状态与提示 =====================

  function isDirty() {
    return !!(loaded && state && Core.stateSnapshot(state) !== savedSnapshot);
  }

  function updateTabCounts() {
    if (!state) return;
    els.countItems.textContent = String(state.items.length);
    els.countUpgrades.textContent = String(state.upgrades.length);
    els.countConsumables.textContent = String(state.consumables.length);
    els.countLocalization.textContent = String(state.loc.length);
  }

  function updateStatuses() {
    var badge = els.modeBadge;
    var btnSave = els.btnSave;
    var btnReload = els.btnReload;

    if (offline) {
      badge.textContent = '离线打开 · 需要本地服务器';
      badge.className = 'badge badge-offline';
      btnSave.disabled = true;
      btnReload.disabled = true;
      return;
    }

    if (loading && !loaded) {
      badge.textContent = '正在连接本地服务器…';
      badge.className = 'badge badge-loading';
      btnSave.disabled = true;
      btnReload.disabled = true;
      els.loadState.textContent = '正在加载三份配置表…';
      els.dirtyState.textContent = '尚未加载';
      els.dirtyState.className = 'status-item status-neutral';
      return;
    }

    if (!loaded) {
      badge.textContent = '未连接本地服务器';
      badge.className = 'badge badge-offline';
      btnSave.disabled = true;
      btnReload.disabled = true;
      return;
    }

    if (saving) {
      badge.textContent = '正在保存回工程…';
      badge.className = 'badge badge-loading';
    } else if (loading) {
      badge.textContent = '正在重新载入…';
      badge.className = 'badge badge-loading';
    } else {
      badge.textContent = '本地服务器 · 可写回工程';
      badge.className = 'badge badge-ok';
    }

    els.loadState.textContent = '已加载：物品 ' + state.items.length + ' · 强化 ' + state.upgrades.length +
      ' · 道具 ' + state.consumables.length + ' · 本地化 ' + state.loc.length + ' 条';

    var dirty = isDirty();
    if (saving) {
      els.dirtyState.textContent = '保存中…';
      els.dirtyState.className = 'status-item status-neutral';
    } else if (dirty) {
      els.dirtyState.textContent = '● 有未保存修改';
      els.dirtyState.className = 'status-item status-dirty';
    } else {
      els.dirtyState.textContent = '与磁盘一致';
      els.dirtyState.className = 'status-item status-saved';
    }

    els.saveSummary.textContent = saveSummary ? formatSummary(saveSummary) : '';

    btnSave.disabled = !!(loading || saving || !validation.ok || (validation.errors && validation.errors.length));
    btnReload.disabled = !!(loading || saving);
    btnSave.classList.toggle('is-busy', saving);
    btnSave.textContent = saving ? '保存中…' : '保存回工程';

    document.title = (dirty ? '● ' : '') + '亿万娃娃屋 · 配表工坊';
  }

  function showToast(message, kind) {
    els.toast.textContent = message;
    els.toast.className = 'toast' + (kind === 'error' ? ' toast-error' : (kind === 'ok' ? ' toast-ok' : ''));
    els.toast.hidden = false;
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { els.toast.hidden = true; }, 3600);
  }

  function showErrorBanner(message) {
    els.errorBanner.textContent = message;
    els.errorBanner.hidden = false;
  }

  function hideErrorBanner() {
    els.errorBanner.hidden = true;
    els.errorBanner.textContent = '';
  }

  function fatalInstructionsHtml() {
    return [
      '<ol>',
      '<li>在工程根目录双击 <code>tools/config-editor/打开配表工坊.cmd</code>，或在本机执行：</li>',
      '</ol>',
      '<pre>python tools/config-editor/serve.py --open</pre>',
      '<p>然后从终端显示的地址打开（默认 <code>http://127.0.0.1:8766/</code>）。若端口被占用，可用 <code>--port 0</code> 自动选择空闲端口。</p>',
      '<p>本页面必须通过本地服务器打开：直接用 <code>file://</code> 打开时浏览器不允许写回工程文件，也读不到工程数据。</p>'
    ].join('');
  }

  function showOffline() {
    offline = true;
    els.loadingPanel.hidden = true;
    els.workspace.hidden = true;
    els.fatalPanel.hidden = false;
    els.fatalPanel.innerHTML = '<h2>请通过本地服务器打开配表工坊</h2>' +
      '<p class="fatal-detail">当前页面是直接以 file:// 打开的，无法读取工程数据或保存回工程。</p>' +
      fatalInstructionsHtml();
    updateStatuses();
    document.body.dataset.ready = 'offline';
  }

  function showFatal(title, detail) {
    els.loadingPanel.hidden = true;
    els.workspace.hidden = true;
    els.fatalPanel.hidden = false;
    els.fatalPanel.innerHTML = '<h2>' + esc(title) + '</h2>' +
      '<p class="fatal-detail">' + esc(detail || '未知错误') + '</p>' +
      fatalInstructionsHtml();
    updateStatuses();
  }

  // ===================== 加载 / 应用数据 =====================

  function applyLoaded(resp) {
    state = Core.hydrateWorkspace(resp, resp.meta || {});
    savedSnapshot = Core.stateSnapshot(state);
    serverErrors = [];
    loaded = true;
    loading = false;
    offline = false;
    validation = Core.validateWorkspace(state);
    locFilter = '';
  }

  function loadFromServer(isReload) {
    if (loading) return;
    loading = true;
    if (!loaded) {
      els.loadingPanel.hidden = false;
      els.fatalPanel.hidden = true;
      els.loadingText.textContent = '正在从本地服务器读取三份配置表…';
    }
    hideErrorBanner();
    updateStatuses();

    fetch('/api/data', { cache: 'no-store', headers: { 'Accept': 'application/json' } })
      .then(function (res) {
        return res.json().catch(function () { return {}; }).then(function (body) { return { res: res, body: body }; });
      })
      .then(function (r) {
        if (!r.res.ok || !r.body || !r.body.ok) {
          throw new Error((r.body && r.body.error) || ('HTTP ' + r.res.status));
        }
        applyLoaded(r.body);
        renderAll();
        hideErrorBanner();
        if (isReload) showToast('已重新从磁盘载入三份配置表', 'ok');
      })
      .catch(function (err) {
        loading = false;
        var message = err && err.message ? err.message : String(err);
        if (!loaded) {
          showFatal('加载失败', message);
        } else {
          showErrorBanner('重新载入失败：' + message + '。当前页面仍显示上次载入的内容，未丢失你的修改。');
          updateStatuses();
        }
      });
  }

  // ===================== 校验展示 =====================

  function currentBad() {
    var base = validation.bad || {};
    var out = { items: {}, upgrades: {}, consumables: {}, localization: {} };
    Object.keys(out).forEach(function (t) {
      if (base[t]) Object.keys(base[t]).forEach(function (idx) { out[t][idx] = Object.assign({}, base[t][idx]); });
    });
    (serverErrors || []).forEach(function (e) {
      if (e && e.table && out[e.table] && e.index !== null && e.index !== undefined && e.field) {
        if (!out[e.table][e.index]) out[e.table][e.index] = {};
        out[e.table][e.index][e.field] = true;
      }
    });
    return out;
  }

  function applyBadMarks() {
    if (!els.tableHost) return;
    var bad = currentBad();
    var nodes = els.tableHost.querySelectorAll('[data-table][data-index][data-field]');
    for (var i = 0; i < nodes.length; i++) {
      var n = nodes[i];
      var t = n.dataset.table;
      var idx = n.dataset.index;
      var f = n.dataset.field;
      var isBad = !!(bad[t] && bad[t][idx] && bad[t][idx][f]);
      n.classList.toggle('is-invalid', isBad);
      if (isBad) n.setAttribute('aria-invalid', 'true');
      else n.removeAttribute('aria-invalid');
    }
  }

  function renderValidation() {
    var errs = (validation.errors || []).concat(serverErrors || []);
    var hasErr = errs.length > 0;
    els.validationPanel.classList.toggle('is-error', hasErr);
    els.validationPanel.classList.toggle('is-ok', !hasErr);
    if (!loaded) {
      els.validationCount.textContent = '—';
      els.validationList.hidden = true;
      els.validationOk.hidden = true;
      return;
    }
    els.validationCount.textContent = hasErr ? errs.length + ' 项错误' : '通过';
    els.validationList.hidden = !hasErr;
    els.validationOk.hidden = hasErr || !validation.ok;
    if (!hasErr) {
      els.validationList.innerHTML = '';
      return;
    }
    els.validationList.innerHTML = errs.map(function (e) {
      var msg = e && e.message ? e.message : String(e);
      var clickable = !!(e && e.table && TAB_META[e.table]);
      if (!clickable) {
        return '<li class="validation-item"><span class="validation-text">' + esc(msg) + '</span></li>';
      }
      var idxAttr = (e.index === null || e.index === undefined) ? '' : String(e.index);
      return '<li class="validation-item"><button type="button" class="validation-link" data-err-table="' + esc(e.table) +
        '" data-err-index="' + esc(idxAttr) + '" data-err-field="' + esc(e.field || '') +
        '" title="点击跳转到对应单元格">' + esc(msg) + '</button></li>';
    }).join('');
  }

  function focusError(table, indexStr, field) {
    if (!state || !TAB_META[table]) return;
    if (table === 'localization' && locFilter) locFilter = '';
    if (currentTab !== table) switchTab(table);
    else if (table === 'localization' && locFilter === '') { /* no-op */ }
    var index = (indexStr === '' || indexStr === undefined) ? null : Number(indexStr);
    var target = null;
    if (index !== null && !isNaN(index)) {
      if (field) target = els.tableHost.querySelector('[data-table="' + table + '"][data-index="' + index + '"][data-field="' + field + '"]');
      if (!target) {
        var nodes = els.tableHost.querySelectorAll('[data-table="' + table + '"][data-index="' + index + '"]');
        target = nodes.length ? nodes[0] : null;
      }
    }
    if (target) {
      if (target.scrollIntoView) target.scrollIntoView({ block: 'center', inline: 'center' });
      try { target.focus({ preventScroll: true }); } catch (e2) { target.focus(); }
    } else {
      els.tableScroll.scrollTop = 0;
      els.tableScroll.scrollLeft = 0;
    }
  }

  function recompute() {
    if (!state) return;
    serverErrors = [];
    validation = Core.validateWorkspace(state);
    updateTabCounts();
    renderValidation();
    applyBadMarks();
    updateStatuses();
  }

  // ===================== 表格 HTML 构造 =====================

  function colHeader(cols) {
    var width = 0;
    var colgroup = '<colgroup>';
    cols.forEach(function (c) { width += c.w; colgroup += '<col style="width:' + c.w + 'px">'; });
    colgroup += '</colgroup>';
    var head = '<thead><tr>' + cols.map(function (c) {
      return '<th' + (c.cls ? ' class="' + c.cls + '"' : '') + (c.title ? ' title="' + esc(c.title) + '"' : '') + '>' +
        (c.html !== undefined ? c.html : esc(c.label)) + '</th>';
    }).join('') + '</tr></thead>';
    return { html: colgroup + head, width: width };
  }

  function inputHtml(table, i, field, value, opts) {
    opts = opts || {};
    var cls = ['cell-input'];
    if (opts.numeric) cls.push('num');
    if (opts.code) cls.push('mono');
    var attrs = ' data-table="' + table + '" data-index="' + i + '" data-field="' + field + '"';
    if (opts.commit === 'change') attrs += ' data-commit="change"';
    if (opts.enZh !== undefined) attrs += ' data-en-zh="' + esc(opts.enZh) + '"';
    if (opts.readOnly) attrs += ' readonly';
    if (opts.disabled) attrs += ' disabled';
    if (opts.placeholder) attrs += ' placeholder="' + esc(opts.placeholder) + '"';
    var v = value === null || value === undefined ? '' : String(value);
    var label = TABLE_NAMES[table] + '第 ' + (i + 1) + ' 行 ' + (opts.label || field);
    return '<input type="text" class="' + cls.join(' ') + '"' + attrs + ' value="' + esc(v) +
      '" aria-label="' + esc(label) + '" autocomplete="off" spellcheck="false">';
  }

  function textareaHtml(table, i, field, value, opts) {
    opts = opts || {};
    var attrs = ' data-table="' + table + '" data-index="' + i + '" data-field="' + field + '"';
    if (opts.commit === 'change') attrs += ' data-commit="change"';
    if (opts.enZh !== undefined) attrs += ' data-en-zh="' + esc(opts.enZh) + '"';
    if (opts.readOnly) attrs += ' readonly';
    if (opts.disabled) attrs += ' disabled';
    if (opts.placeholder) attrs += ' placeholder="' + esc(opts.placeholder) + '"';
    var v = value === null || value === undefined ? '' : String(value);
    var label = TABLE_NAMES[table] + '第 ' + (i + 1) + ' 行 ' + (opts.label || field);
    return '<textarea rows="1" class="cell-textarea"' + attrs + ' aria-label="' + esc(label) + '" spellcheck="false">' + esc(v) + '</textarea>';
  }

  // English 单元格：值来自本地化表（同 zh 共用同一 en）；zh 为空时禁用并提示先填中文。
  function enFieldHtml(table, i, zhValue, enField, opts) {
    opts = opts || {};
    var zh = text(zhValue);
    var blank = zh.trim() === '';
    var en = blank ? '' : Core.getLocEn(state, zh);
    var base = {
      enZh: zh,
      disabled: blank,
      label: opts.label || enField,
      placeholder: blank ? '先填中文原文' : (en.trim() === '' ? '缺少英文，请填写' : '')
    };
    if (opts.textarea) return textareaHtml(table, i, enField, en, base);
    return inputHtml(table, i, enField, en, base);
  }

  function buildItemsTable() {
    var cols = [
      { label: '#', w: 40 },
      { label: 'id', w: 84, title: '物品 id：唯一非空；建议保留原 id，避免影响旧存档图鉴' },
      { label: '星级', w: 62, title: '3–6 的整数；每个星级至少 1 件' },
      { label: '中文名', w: 150, title: '中文原文；改名会联动替换本地化旧键' },
      { label: 'English name', w: 196, title: '与本地化表共用同一条目；同一中文名共用英文' },
      { label: '类别中文', w: 116, title: '中文原文；改名会联动本地化表' },
      { label: 'English category', w: 150, title: '与本地化表共用同一条目' },
      { label: '固定价值 basePrice', w: 102, title: '正整数；相邻星级价格带不重叠：3★ < 4★ < 5★ < 6★' },
      { label: '中文描述', w: 340, title: '中文原文；改名会联动本地化表' },
      { label: 'English description', w: 360, title: '与本地化表共用同一条目' },
      { label: 'glyph', w: 104, title: '缺字图标名（非空）' },
      { label: 'accent', w: 88, title: '#RRGGBB' },
      { label: 'sub', w: 88, title: '#RRGGBB' }
    ];
    var layout = colHeader(cols);
    var rows = state.items.map(function (row, i) {
      var name = text(row.name);
      var category = text(row.category);
      var desc = text(row.desc);
      return '<tr>' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('items', i, 'id', row.id, { code: true, label: 'id' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'rarity', row.rarity, { numeric: true, label: '星级 rarity' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'name', row.name, { commit: 'change', label: '中文名' }) + '</td>' +
        '<td>' + enFieldHtml('items', i, name, 'nameEn', { label: 'English name' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'category', row.category, { commit: 'change', label: '类别中文' }) + '</td>' +
        '<td>' + enFieldHtml('items', i, category, 'categoryEn', { label: 'English category' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'basePrice', row.basePrice, { numeric: true, label: '固定价值 basePrice' }) + '</td>' +
        '<td>' + textareaHtml('items', i, 'desc', row.desc, { commit: 'change', label: '中文描述' }) + '</td>' +
        '<td>' + enFieldHtml('items', i, desc, 'descEn', { textarea: true, label: 'English description' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'glyph', row.glyph, { code: true, label: 'glyph' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'accent', row.accent, { code: true, label: 'accent' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'sub', row.sub, { code: true, label: 'sub' }) + '</td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-items" data-grid="items" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  function buildUpgradesTable() {
    var cols = [
      { label: '#', w: 40 },
      { label: 'id（只读）', w: 96, title: '不可新增 / 删除；固定六项' },
      { label: '中文名', w: 150, title: '中文原文；改名会联动替换本地化旧键' },
      { label: 'English name', w: 188, title: '与本地化表共用同一条目' },
      { label: 'tag', w: 76, title: '英文标签，六项共用英文；非空' },
      { label: '中文描述', w: 360, title: '中文原文；改名会联动本地化表' },
      { label: 'English description', w: 380, title: '与本地化表共用同一条目' },
      { label: '最大等级 maxLevel', w: 92, title: '1–99 的整数' },
      { label: '初始成本 baseCost', w: 96, title: '正整数' },
      { label: '成本倍率 costScale', w: 96, title: '1–3 之间的数字' },
      { label: '每级数值 step', w: 96, title: '大于 0 且不超过 1 的数字（如 0.05 / 0.26 / 0.035）' },
      { label: '每级效果', w: 250, title: '按当前 step 实时生成的效果说明（只读）' }
    ];
    var layout = colHeader(cols);
    var rows = state.upgrades.map(function (row, i) {
      return '<tr>' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'id', row.id, { code: true, readOnly: true, label: 'id（只读）' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'name', row.name, { commit: 'change', label: '中文名' }) + '</td>' +
        '<td>' + enFieldHtml('upgrades', i, row.name, 'nameEn', { label: 'English name' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'tag', row.tag, { code: true, label: 'tag' }) + '</td>' +
        '<td>' + textareaHtml('upgrades', i, 'desc', row.desc, { commit: 'change', label: '中文描述' }) + '</td>' +
        '<td>' + enFieldHtml('upgrades', i, row.desc, 'descEn', { textarea: true, label: 'English description' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'maxLevel', row.maxLevel, { numeric: true, label: '最大等级 maxLevel' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'baseCost', row.baseCost, { numeric: true, label: '初始成本 baseCost' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'costScale', row.costScale, { numeric: true, label: '成本倍率 costScale' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'step', row.step, { numeric: true, label: '每级数值 step' }) + '</td>' +
        '<td class="effect-cell"><span class="effect-hint" data-effect-index="' + i + '">' + esc(Core.effectHint(row.id, row.step)) + '</span></td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-upgrades" data-grid="upgrades" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  function buildConsumablesTable() {
    var cols = [
      { label: '#', w: 40 },
      { label: 'id（只读）', w: 106, title: '不可新增 / 删除；固定两项' },
      { label: '中文名', w: 170, title: '中文原文；改名会联动替换本地化旧键' },
      { label: 'English name', w: 196, title: '与本地化表共用同一条目' },
      { label: 'tag', w: 78, title: '英文标签；非空' },
      { label: '中文描述', w: 360, title: '中文原文；改名会联动本地化表' },
      { label: 'English description', w: 390, title: '与本地化表共用同一条目' },
      { label: '基础成本 baseCost', w: 108, title: '正整数' }
    ];
    var layout = colHeader(cols);
    var rows = state.consumables.map(function (row, i) {
      return '<tr>' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'id', row.id, { code: true, readOnly: true, label: 'id（只读）' }) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'name', row.name, { commit: 'change', label: '中文名' }) + '</td>' +
        '<td>' + enFieldHtml('consumables', i, row.name, 'nameEn', { label: 'English name' }) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'tag', row.tag, { code: true, label: 'tag' }) + '</td>' +
        '<td>' + textareaHtml('consumables', i, 'desc', row.desc, { commit: 'change', label: '中文描述' }) + '</td>' +
        '<td>' + enFieldHtml('consumables', i, row.desc, 'descEn', { textarea: true, label: 'English description' }) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'baseCost', row.baseCost, { numeric: true, label: '基础成本 baseCost' }) + '</td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-consumables" data-grid="consumables" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  function isBuiltinRow(zh) {
    if (zh === '') return false;
    return Core.isBuiltinKey(state, zh) || state.meta.requiredBuiltinKeys.indexOf(zh) >= 0;
  }

  function buildLocRows() {
    var usage = Core.locUsage(state);
    var q = locFilter.trim().toLowerCase();
    var out = [];
    var shown = 0;
    state.loc.forEach(function (entry, i) {
      var zh = text(entry.zh);
      var en = text(entry.en);
      if (q && zh.toLowerCase().indexOf(q) < 0 && en.toLowerCase().indexOf(q) < 0) return;
      shown++;
      var builtin = isBuiltinRow(zh);
      var used = zh !== '' && (usage[zh] || 0) > 0;
      var deletable = Core.canDeleteLocEntry(state, i);
      var tag;
      if (builtin) tag = '<span class="tag tag-builtin" title="来自代码精确词条：中文原文只读，只能改英文；不可删除">内置</span>';
      else if (used) tag = '<span class="tag tag-used" title="被物品 / 强化 / 道具表引用；请先在对应表改名或替换后再删除">表引用</span>';
      else tag = '<span class="tag tag-custom" title="新增的自定义词条">新增</span>';
      var delTitle = builtin ? '内置词条不可删除；只能修改英文' :
        (used ? '被物品 / 强化 / 道具表引用，请先在对应表修改中文原文后再删除' : '删除这条新增词条');
      out.push('<tr data-loc-row="' + i + '">' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + textareaHtml('localization', i, 'zh', zh, {
          commit: 'change', readOnly: builtin,
          label: '中文原文' + (builtin ? '（内置只读）' : '（新增可改）')
        }) + '</td>' +
        '<td>' + textareaHtml('localization', i, 'en', en, { label: 'English' }) + '</td>' +
        '<td class="loc-badge-cell">' + tag + '</td>' +
        '<td class="loc-action-cell"><button type="button" class="row-btn" data-action="delete-loc" data-index="' + i + '"' +
        (deletable ? '' : ' disabled') + ' title="' + esc(delTitle) + '">删除</button></td>' +
        '</tr>');
    });
    locShownCount = shown;
    return out.join('');
  }

  function buildLocalizationTable() {
    var cols = [
      { label: '#', w: 44 },
      { label: '中文原文（zh）', w: 386, title: '本地化键：内置词条只读；新增词条可编辑；改名会同步物品 / 强化 / 道具表里的中文引用' },
      { label: 'English（en）', w: 448, title: '不能为空；与物品 / 强化 / 道具表的 English 列共用同一条目' },
      { label: '类型', w: 88 },
      { label: '操作', w: 74 }
    ];
    var layout = colHeader(cols);
    return '<table class="grid grid-localization" data-grid="localization" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody id="loc-tbody">' + buildLocRows() + '</tbody></table>';
  }

  function autoGrow(el) {
    if (!el || el.tagName !== 'TEXTAREA') return;
    el.style.height = 'auto';
    var h = el.scrollHeight;
    el.style.height = Math.max(h + 2, 32) + 'px';
  }

  function autoGrowAll() {
    if (!els.tableHost) return;
    var tas = els.tableHost.querySelectorAll('textarea.cell-textarea');
    for (var i = 0; i < tas.length; i++) autoGrow(tas[i]);
  }

  function updateLocFilterCount() {
    var node = $('loc-filter-count');
    if (!node || !state) return;
    node.textContent = '显示 ' + locShownCount + ' / ' + state.loc.length + ' 条' + (locFilter.trim() ? '（已筛选）' : '');
  }

  function setActiveTabUI() {
    Object.keys(TAB_META).forEach(function (tab) {
      var btn = $('tab-' + tab);
      if (!btn) return;
      var on = tab === currentTab;
      btn.classList.toggle('is-active', on);
      btn.setAttribute('aria-selected', on ? 'true' : 'false');
      btn.tabIndex = on ? 0 : -1;
    });
  }

  function renderCurrentTab(preserveScroll) {
    if (!state) return;
    var meta = TAB_META[currentTab];
    els.tableTitle.textContent = meta.title;
    els.tableHint.textContent = meta.hint;
    els.tableFootnote.textContent = meta.footnote || '';
    els.tablePanel.setAttribute('aria-labelledby', 'tab-' + currentTab);

    var scroll = els.tableScroll;
    var left = preserveScroll === false ? 0 : scroll.scrollLeft;
    var top = preserveScroll === false ? 0 : scroll.scrollTop;

    if (currentTab === 'localization') {
      els.tableTools.hidden = false;
      els.tableTools.innerHTML = '<button type="button" class="btn btn-small" id="btn-add-loc" title="在本地化表末尾新增一条自定义词条">＋ 新增词条</button>' +
        '<label class="filter-label">筛选 <input type="search" id="loc-filter" class="filter-input" placeholder="中文 / English 关键字…" value="' + esc(locFilter) + '" autocomplete="off"></label>' +
        '<span class="filter-count" id="loc-filter-count"></span>';
    } else {
      els.tableTools.hidden = true;
      els.tableTools.innerHTML = '';
    }

    var html;
    if (currentTab === 'items') html = buildItemsTable();
    else if (currentTab === 'upgrades') html = buildUpgradesTable();
    else if (currentTab === 'consumables') html = buildConsumablesTable();
    else html = buildLocalizationTable();

    els.tableHost.innerHTML = html;
    scroll.scrollLeft = left;
    scroll.scrollTop = top;

    autoGrowAll();
    applyBadMarks();
    updateLocFilterCount();
  }

  function renderAll() {
    els.loadingPanel.hidden = true;
    els.fatalPanel.hidden = true;
    els.workspace.hidden = false;
    document.body.dataset.ready = 'true';
    updateTabCounts();
    setActiveTabUI();
    renderValidation();
    renderFooter();
    renderCurrentTab(false);
    updateStatuses();
  }

  function renderFooter() {
    var p = (state && state.meta && state.meta.paths) || {};
    var parts = [];
    if (p.catalog) parts.push('<code>' + esc(p.catalog) + '</code>');
    if (p.config) parts.push('<code>' + esc(p.config) + '</code>');
    if (p.localization) parts.push('<code>' + esc(p.localization) + '</code>');
    els.pathsText.innerHTML = parts.length ? parts.join('   ·   ') : '—';
  }

  // ===================== 编辑行为 =====================

  function switchTab(tab) {
    if (!TAB_META[tab] || tab === currentTab) return;
    currentTab = tab;
    setActiveTabUI();
    renderCurrentTab(false);
  }

  function updateEffectHint(index) {
    var row = state.upgrades[index];
    if (!row) return;
    var node = els.tableHost.querySelector('[data-effect-index="' + index + '"]');
    if (node) node.textContent = Core.effectHint(row.id, row.step);
  }

  function syncSharedEnInputs(source) {
    var zh = source.dataset.enZh;
    if (!zh) return;
    var en = Core.getLocEn(state, zh);
    var nodes = els.tableHost.querySelectorAll('[data-en-zh]');
    for (var i = 0; i < nodes.length; i++) {
      var n = nodes[i];
      if (n === source) continue;
      if ((n.dataset.enZh || '') === zh && n.value !== en) n.value = en;
    }
  }

  function onHostInput(e) {
    var el = e.target;
    if (!el || !el.dataset || !el.dataset.field) return;
    if (el.dataset.commit === 'change') return; // 中文键在 change 时统一提交
    var table = el.dataset.table;
    var index = parseInt(el.dataset.index, 10);
    var field = el.dataset.field;
    if (!state || isNaN(index)) return;

    if (table === 'localization') {
      if (field !== 'en') return;
      Core.setLocEn(state, index, el.value);
    } else if (field === 'nameEn' || field === 'categoryEn' || field === 'descEn') {
      Core.setTableEn(state, table, index, field, el.value);
      syncSharedEnInputs(el);
    } else {
      state[table][index][field] = el.value;
      if (table === 'upgrades' && field === 'step') updateEffectHint(index);
    }
    if (el.tagName === 'TEXTAREA') autoGrow(el);
    recompute();
  }

  function onHostChange(e) {
    var el = e.target;
    if (!el || !el.dataset || !el.dataset.field) return;
    if (el.dataset.commit !== 'change') return;
    var table = el.dataset.table;
    var index = parseInt(el.dataset.index, 10);
    var field = el.dataset.field;
    if (!state || isNaN(index)) return;

    if (table === 'localization' && field === 'zh') {
      if (Core.isBuiltinKey(state, text(state.loc[index] && state.loc[index].zh))) {
        // 内置键中文原文只读；防止 DOM 被改写后误提交。
        var ro = els.tableHost.querySelector('[data-table="localization"][data-index="' + index + '"][data-field="zh"]');
        if (ro) ro.value = text(state.loc[index].zh);
        return;
      }
      Core.setLocZh(state, index, el.value);
    } else {
      Core.setTableCellZh(state, table, index, field, el.value);
    }
    recompute();
    renderCurrentTab(true);
  }

  function handleAddLoc() {
    if (!state) return;
    locFilter = '';
    var idx = Core.addLocEntry(state);
    recompute();
    renderCurrentTab(true);
    requestAnimationFrame(function () {
      var el = els.tableHost.querySelector('[data-table="localization"][data-index="' + idx + '"][data-field="zh"]');
      if (el) {
        if (el.scrollIntoView) el.scrollIntoView({ block: 'center' });
        el.focus();
      }
    });
  }

  function handleDeleteLoc(index) {
    if (!Core.canDeleteLocEntry(state, index)) {
      showToast('这条词条不可删除：内置键只能改英文；被表引用的词条需先在对应表改名。', 'error');
      return;
    }
    Core.deleteLocEntry(state, index);
    recompute();
    renderCurrentTab(true);
    updateStatuses();
  }

  function handleFilterInput(value) {
    locFilter = value;
    locShownCount = 0;
    var tbody = $('loc-tbody');
    if (tbody) {
      tbody.innerHTML = buildLocRows();
      autoGrowAll();
      applyBadMarks();
    }
    updateLocFilterCount();
  }

  function onHostClick(e) {
    var target = e.target && e.target.closest ? e.target.closest('[data-action="delete-loc"]') : null;
    if (!target) return;
    var index = parseInt(target.dataset.index, 10);
    if (isNaN(index)) return;
    handleDeleteLoc(index);
  }

  // ===================== 保存 / 重载 =====================

  function save() {
    if (!state || !loaded || saving || loading) return;
    if (!validation.ok) {
      showErrorBanner('校验未通过：' + validation.errors.length + ' 项问题，未提交、未写入任何文件。');
      showToast('校验未通过，未保存', 'error');
      return;
    }
    saving = true;
    serverErrors = [];
    hideErrorBanner();
    renderValidation();
    applyBadMarks();
    updateStatuses();

    var payload;
    try {
      payload = Core.buildPayload(state);
    } catch (err) {
      saving = false;
      updateStatuses();
      showErrorBanner('构造保存数据失败：' + (err && err.message ? err.message : err));
      return;
    }

    fetch('/api/save', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
      body: JSON.stringify(payload)
    }).then(function (res) {
      return res.json().catch(function () { return {}; }).then(function (body) { return { res: res, body: body }; });
    }).then(function (r) {
      saving = false;
      if (r.res.ok && r.body && r.body.ok) {
        var summary = r.body.summary || null;
        applyLoaded(r.body);
        saveSummary = summary;
        renderAll();
        hideErrorBanner();
        showToast('已保存回工程：' + (summary ? (summary.items + ' 物品 · ' + summary.upgrades + ' 强化 · ' + summary.consumables + ' 道具 · ' + summary.localizationEntries + ' 本地化 · ' + nf(summary.totalBytes) + ' 字节') : '写入成功'), 'ok');
      } else {
        serverErrors = (r.body && Array.isArray(r.body.errors) && r.body.errors.length)
          ? r.body.errors.map(function (e) { return typeof e === 'string' ? { message: e } : e; })
          : [{ message: (r.body && r.body.error) || ('HTTP ' + r.res.status) }];
        renderValidation();
        applyBadMarks();
        updateStatuses();
        var why = (r.body && r.body.error) ? r.body.error : ('HTTP ' + r.res.status);
        showErrorBanner('保存失败：' + why + '（' + serverErrors.length + ' 项问题）。三份文件均未写入。');
        showToast('保存失败：校验未通过，未写入任何文件', 'error');
      }
    }).catch(function (err) {
      saving = false;
      updateStatuses();
      showErrorBanner('保存失败：无法连接本地服务器（' + (err && err.message ? err.message : err) + '）。未写入任何文件，请确认 serve.py 仍在运行后重试。');
      showToast('保存失败：无法连接本地服务器', 'error');
    });
  }

  function reload() {
    if (!loaded || loading || saving) return;
    if (isDirty() && !window.confirm('有未保存的修改，确定放弃并重新从磁盘载入三份配置表吗？')) return;
    loadFromServer(true);
  }

  // ===================== 事件绑定与初始化 =====================

  function cacheElements() {
    els = {
      modeBadge: $('mode-badge'),
      btnReload: $('btn-reload'),
      btnSave: $('btn-save'),
      loadState: $('load-state'),
      dirtyState: $('dirty-state'),
      saveSummary: $('save-summary'),
      errorBanner: $('error-banner'),
      loadingPanel: $('loading-panel'),
      loadingText: $('loading-text'),
      fatalPanel: $('fatal-panel'),
      workspace: $('workspace'),
      tabs: document.querySelector('.tabs'),
      validationPanel: $('validation-panel'),
      validationCount: $('validation-count'),
      validationList: $('validation-list'),
      validationOk: $('validation-ok'),
      tablePanel: $('table-panel'),
      tableTitle: $('table-title'),
      tableHint: $('table-hint'),
      tableTools: $('table-tools'),
      tableScroll: $('table-scroll'),
      tableHost: $('table-host'),
      tableFootnote: $('table-footnote'),
      pathsText: $('paths-text'),
      toast: $('toast'),
      countItems: $('count-items'),
      countUpgrades: $('count-upgrades'),
      countConsumables: $('count-consumables'),
      countLocalization: $('count-localization')
    };
  }

  function bindEvents() {
    els.btnSave.addEventListener('click', save);
    els.btnReload.addEventListener('click', reload);

    Array.prototype.forEach.call(document.querySelectorAll('.tab'), function (btn) {
      btn.addEventListener('click', function () { switchTab(btn.dataset.tab); });
    });

    els.tableHost.addEventListener('input', onHostInput);
    els.tableHost.addEventListener('change', onHostChange);
    els.tableHost.addEventListener('click', onHostClick);

    els.tableTools.addEventListener('input', function (e) {
      if (e.target && e.target.id === 'loc-filter') handleFilterInput(e.target.value);
    });
    els.tableTools.addEventListener('click', function (e) {
      if (e.target && e.target.id === 'btn-add-loc') handleAddLoc();
    });

    els.validationList.addEventListener('click', function (e) {
      var btn = e.target && e.target.closest ? e.target.closest('.validation-link') : null;
      if (!btn) return;
      focusError(btn.dataset.errTable, btn.dataset.errIndex, btn.dataset.errField);
    });

    document.addEventListener('keydown', function (e) {
      if ((e.ctrlKey || e.metaKey) && !e.altKey && (e.key === 's' || e.key === 'S')) {
        e.preventDefault();
        if (loaded && validation.ok && !saving && !loading) save();
      }
    });

    window.addEventListener('beforeunload', function (e) {
      if (isDirty()) {
        e.preventDefault();
        e.returnValue = '';
        return '';
      }
    });
  }

  function init() {
    cacheElements();
    bindEvents();
    // 测试/调试只读钩子（不参与业务逻辑）。
    window.__configEditor = {
      getState: function () { return state; },
      getValidation: function () { return validation; },
      isDirty: isDirty
    };

    if (location.protocol === 'file:' || location.protocol === 'null') {
      showOffline();
      return;
    }
    loadFromServer(false);
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
