// 亿万娃娃屋 · 配表工坊 · 纯逻辑核心（浏览器与 Node 共用；零第三方依赖，不发网络请求）
// 负责：数据规范化 / 校验（物品、强化、道具、本地化）/ 统一 JSON 序列化 / 编辑状态辅助 / 中文键改名联动。
// 与 serve.py 的服务端校验规则保持一致；serve.py 是保存时唯一权威校验。
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.ConfigCore = factory();
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var ITEM_COUNT = 48;
  var RARITIES = [3, 4, 5, 6];
  var ITEM_FIELDS = ['id', 'rarity', 'name', 'category', 'basePrice', 'desc', 'glyph', 'accent', 'sub'];
  var ITEM_EN_PAIRS = [
    { zh: 'name', en: 'nameEn', label: 'name' },
    { zh: 'category', en: 'categoryEn', label: 'category' },
    { zh: 'desc', en: 'descEn', label: 'description' }
  ];
  var UPGRADE_IDS = ['clawSize', 'valueMult', 'clawGrip', 'luck', 'clawSpeed', 'critSell'];
  var CONSUMABLE_IDS = ['fever_charm', 'gold_bless'];
  var UPGRADE_FIELDS = ['id', 'name', 'tag', 'desc', 'maxLevel', 'baseCost', 'costScale', 'step'];
  var CONSUMABLE_FIELDS = ['id', 'name', 'tag', 'desc', 'baseCost'];
  var UPGRADE_EN_PAIRS = [
    { zh: 'name', en: 'nameEn', label: 'name' },
    { zh: 'desc', en: 'descEn', label: 'description' }
  ];
  var CONSUMABLE_EN_PAIRS = UPGRADE_EN_PAIRS;

  // 每级效果类型的展示文案（按 id 固定；step 由表格配置，不是游戏逻辑常量）。
  // mult=true 表示数值公式为「基础 ×(1 + 等级×step)」；percent=true 表示 step 以百分比显示。
  var UPGRADE_EFFECTS = {
    clawSize: { label: '爪径', percent: false, mult: true },
    valueMult: { label: '售价', percent: true, mult: false },
    clawGrip: { label: '夹持力', percent: false, mult: true },
    luck: { label: '幸运权重', percent: false, mult: false },
    clawSpeed: { label: '速度', percent: false, mult: true },
    critSell: { label: '整批加价概率', percent: true, mult: false }
  };

  var HEX_COLOR_RE = /^#[0-9A-Fa-f]{6}$/;
  var NUM_RE = /^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$/;
  var MAX_SAFE_INT = 9007199254740991;

  var TABLE_KEYS = ['items', 'upgrades', 'consumables'];
  var TABLE_LABELS = { items: '物品表', upgrades: '强化表', consumables: '道具表', localization: '本地化表' };

  // ================= 基础类型 =================

  function text(value) {
    return value === null || value === undefined ? '' : String(value);
  }

  function isBlank(value) {
    return text(value).trim() === '';
  }

  // 数字字符串/数字 → 有限 number；其它（空串、NaN、布尔、Infinity、非十进制写法）→ NaN。
  function toNumber(value) {
    if (typeof value === 'number') return isFinite(value) ? value : NaN;
    if (typeof value === 'string') {
      var s = value.trim();
      if (!s || !NUM_RE.test(s)) return NaN;
      var n = Number(s);
      return isFinite(n) ? n : NaN;
    }
    return NaN;
  }

  // 整数（允许 "12" / 12.0 写法）→ 安全整数；否则 NaN。
  function toInt(value) {
    var n = toNumber(value);
    if (!Number.isSafeInteger(n)) return NaN;
    return n === 0 ? 0 : n;
  }

  function round6(n) {
    return Math.round(n * 1e6) / 1e6;
  }

  function trimNum(n) {
    if (!isFinite(n)) return '—';
    var s = String(round6(n));
    return s;
  }

  // ================= 规范化（写盘格式） =================

  function normalizeItem(raw) {
    raw = raw || {};
    return {
      id: text(raw.id),
      rarity: toInt(raw.rarity),
      name: text(raw.name),
      category: text(raw.category),
      basePrice: toInt(raw.basePrice),
      desc: text(raw.desc),
      glyph: text(raw.glyph),
      accent: text(raw.accent).toUpperCase(),
      sub: text(raw.sub).toUpperCase()
    };
  }

  function normalizeUpgrade(raw) {
    raw = raw || {};
    return {
      id: text(raw.id),
      name: text(raw.name),
      tag: text(raw.tag),
      desc: text(raw.desc),
      maxLevel: toInt(raw.maxLevel),
      baseCost: toInt(raw.baseCost),
      costScale: toNumber(raw.costScale),
      step: toNumber(raw.step)
    };
  }

  function normalizeConsumable(raw) {
    raw = raw || {};
    return {
      id: text(raw.id),
      name: text(raw.name),
      tag: text(raw.tag),
      desc: text(raw.desc),
      baseCost: toInt(raw.baseCost)
    };
  }

  function canonicalConfig(upgrades, consumables) {
    return {
      upgrades: (upgrades || []).map(normalizeUpgrade),
      consumables: (consumables || []).map(normalizeConsumable)
    };
  }

  function canonicalLocalization(entries) {
    return { entries: (entries || []).map(function (e) { return { zh: text(e.zh), en: text(e.en) }; }) };
  }

  // ---- 统一 JSON 文本（2 空格缩进 + 末尾换行；与服务端逐字一致） ----

  function serializeCatalog(items) {
    return JSON.stringify({ items: (items || []).map(normalizeItem) }, null, 2) + '\n';
  }

  function serializeConfig(config) {
    var c = config || {};
    return JSON.stringify(canonicalConfig(c.upgrades, c.consumables), null, 2) + '\n';
  }

  function serializeLocalization(stateOrLoc) {
    var entries = Array.isArray(stateOrLoc) ? stateOrLoc : (stateOrLoc && stateOrLoc.loc) || [];
    return JSON.stringify(canonicalLocalization(entries), null, 2) + '\n';
  }

  // ================= 编辑状态 <-> 数据 =================

  function copyItemForEdit(raw) {
    raw = raw || {};
    return {
      id: text(raw.id),
      rarity: raw.rarity === null || raw.rarity === undefined ? '' : raw.rarity,
      name: text(raw.name),
      category: text(raw.category),
      basePrice: raw.basePrice === null || raw.basePrice === undefined ? '' : raw.basePrice,
      desc: text(raw.desc),
      glyph: text(raw.glyph),
      accent: text(raw.accent),
      sub: text(raw.sub)
    };
  }

  function copyUpgradeForEdit(raw) {
    raw = raw || {};
    return {
      id: text(raw.id),
      name: text(raw.name),
      tag: text(raw.tag),
      desc: text(raw.desc),
      maxLevel: raw.maxLevel === null || raw.maxLevel === undefined ? '' : raw.maxLevel,
      baseCost: raw.baseCost === null || raw.baseCost === undefined ? '' : raw.baseCost,
      costScale: raw.costScale === null || raw.costScale === undefined ? '' : raw.costScale,
      step: raw.step === null || raw.step === undefined ? '' : raw.step
    };
  }

  function copyConsumableForEdit(raw) {
    raw = raw || {};
    return {
      id: text(raw.id),
      name: text(raw.name),
      tag: text(raw.tag),
      desc: text(raw.desc),
      baseCost: raw.baseCost === null || raw.baseCost === undefined ? '' : raw.baseCost
    };
  }

  function copyLocForEdit(raw) {
    raw = raw || {};
    return { zh: text(raw.zh), en: text(raw.en) };
  }

  // 把 GET /api/data 的返回（或原始三份 JSON 的合并对象）转成可编辑状态。
  // meta 可传 { builtinKeys, requiredBuiltinKeys, paths }；省略时按 builtinKeys 与当前 loc 推算。
  function hydrateWorkspace(data, meta) {
    data = data || {};
    var catalog = data.catalog || {};
    var config = data.config || {};
    var localization = data.localization || {};
    var items = (Array.isArray(catalog.items) ? catalog.items : []).map(copyItemForEdit);
    var upgrades = (Array.isArray(config.upgrades) ? config.upgrades : []).map(copyUpgradeForEdit);
    var consumables = (Array.isArray(config.consumables) ? config.consumables : []).map(copyConsumableForEdit);
    var loc = (Array.isArray(localization.entries) ? localization.entries : []).map(copyLocForEdit);

    meta = meta || {};
    var builtinKeys = Array.isArray(meta.builtinKeys) ? meta.builtinKeys.map(text) : [];
    var locKeys = {};
    loc.forEach(function (e) { locKeys[e.zh] = true; });
    var required = Array.isArray(meta.requiredBuiltinKeys)
      ? meta.requiredBuiltinKeys.map(text)
      : builtinKeys.filter(function (k) { return locKeys[k]; });

    return {
      items: items,
      upgrades: upgrades,
      consumables: consumables,
      loc: loc,
      meta: {
        builtinKeys: builtinKeys,
        requiredBuiltinKeys: required,
        renamedBuiltin: [],
        paths: meta.paths || {}
      }
    };
  }

  // 构造 POST /api/save 的负载：表行附带由本地化表派生的 *En 字段（不写进 catalog/config）。
  function buildPayload(state) {
    var locMap = buildLocMap(state.loc);
    function en(zh) { return Object.prototype.hasOwnProperty.call(locMap, zh) ? locMap[zh] : ''; }
    return {
      catalog: {
        items: (state.items || []).map(function (raw) {
          var it = normalizeItem(raw);
          return {
            id: it.id, rarity: it.rarity, name: it.name, category: it.category, basePrice: it.basePrice,
            desc: it.desc, glyph: it.glyph, accent: it.accent, sub: it.sub,
            nameEn: en(it.name), categoryEn: en(it.category), descEn: en(it.desc)
          };
        })
      },
      config: {
        upgrades: (state.upgrades || []).map(function (raw) {
          var u = normalizeUpgrade(raw);
          return {
            id: u.id, name: u.name, tag: u.tag, desc: u.desc, maxLevel: u.maxLevel,
            baseCost: u.baseCost, costScale: u.costScale, step: u.step,
            nameEn: en(u.name), descEn: en(u.desc)
          };
        }),
        consumables: (state.consumables || []).map(function (raw) {
          var c = normalizeConsumable(raw);
          return {
            id: c.id, name: c.name, tag: c.tag, desc: c.desc, baseCost: c.baseCost,
            nameEn: en(c.name), descEn: en(c.desc)
          };
        })
      },
      localization: { entries: (state.loc || []).map(function (e) { return { zh: text(e.zh), en: text(e.en) }; }) }
    };
  }

  // 用于「未保存修改」比较：不改值、按当前编辑态（含原始数字/字符串）稳定序列化。
  function stateSnapshot(state) {
    return JSON.stringify({
      catalog: { items: (state.items || []).map(copyItemForEdit) },
      config: {
        upgrades: (state.upgrades || []).map(copyUpgradeForEdit),
        consumables: (state.consumables || []).map(copyConsumableForEdit)
      },
      localization: { entries: (state.loc || []).map(function (e) { return { zh: text(e.zh), en: text(e.en) }; }) }
    });
  }

  // ================= 本地化表辅助 =================

  function buildLocMap(entries) {
    var map = {};
    (entries || []).forEach(function (raw) {
      var zh = text(raw && raw.zh);
      if (!Object.prototype.hasOwnProperty.call(map, zh)) map[zh] = text(raw && raw.en);
    });
    return map;
  }

  function findLocIndex(state, zh) {
    for (var i = 0; i < state.loc.length; i++) if (text(state.loc[i].zh) === zh) return i;
    return -1;
  }

  function getLocEn(state, zh) {
    var idx = findLocIndex(state, zh);
    return idx < 0 ? '' : text(state.loc[idx].en);
  }

  function isBuiltinKey(state, zh) {
    var keys = (state.meta && state.meta.builtinKeys) || [];
    return keys.indexOf(zh) >= 0;
  }

  // 当前所有表文本（中文）的引用计数；空串不计。
  function locUsage(state) {
    var usage = {};
    function add(zh) {
      if (zh === '') return;
      usage[zh] = (usage[zh] || 0) + 1;
    }
    ITEM_EN_PAIRS.forEach(function (p) { (state.items || []).forEach(function (r) { add(text(r[p.zh])); }); });
    UPGRADE_EN_PAIRS.forEach(function (p) { (state.upgrades || []).forEach(function (r) { add(text(r[p.zh])); }); });
    CONSUMABLE_EN_PAIRS.forEach(function (p) { (state.consumables || []).forEach(function (r) { add(text(r[p.zh])); }); });
    return usage;
  }

  function isZhUsedByTables(state, zh) {
    if (zh === '') return false;
    return (locUsage(state)[zh] || 0) > 0;
  }

  function _syncRenamedBookkeeping(state) {
    var locKeys = {};
    state.loc.forEach(function (e) { locKeys[text(e.zh)] = true; });
    var renamed = (state.meta && state.meta.renamedBuiltin) || [];
    state.meta.renamedBuiltin = renamed.filter(function (k) { return !locKeys[k]; });
  }

  // 某个内置键因「表内中文改名 / 删除」而不再被任何表引用时，允许它从本地化表中消失。
  function _allowDropBuiltin(state, zh) {
    if (zh === '' || isZhUsedByTables(state, zh)) return;
    var required = (state.meta && state.meta.requiredBuiltinKeys) || [];
    if (required.indexOf(zh) >= 0 && state.meta.renamedBuiltin.indexOf(zh) < 0) {
      state.meta.renamedBuiltin.push(zh);
    }
  }

  // 表格「中文文本」列提交（change 事件）：联动本地化表，把旧中文键替换为新键。
  // 规则：
  //   * 旧键不再被任何表引用 → 本地化条目原地改名为新键（新键已存在则合并，英文以已存在的新键为准）；
  //   * 旧键仍被其他表引用 → 旧条目保留，并为新键补一条同英文的条目；
  //   * 新中文为空 → 仅当旧键不再被引用时移除旧条目（校验会提示中文不能为空）。
  function setTableCellZh(state, table, index, field, newZhRaw) {
    var rows = state[table];
    if (!Array.isArray(rows) || !rows[index]) return;
    var row = rows[index];
    var newZh = text(newZhRaw);
    var oldZh = text(row[field]);
    if (oldZh === newZh) return;

    var en = getLocEn(state, oldZh);
    row[field] = newZh;

    var oldIdx = findLocIndex(state, oldZh);
    var newIdx = findLocIndex(state, newZh);
    var oldUsed = isZhUsedByTables(state, oldZh);

    if (newZh === '') {
      if (oldIdx >= 0 && !oldUsed) {
        state.loc.splice(oldIdx, 1);
        _allowDropBuiltin(state, oldZh);
      }
      _syncRenamedBookkeeping(state);
      return;
    }

    if (oldIdx >= 0 && !oldUsed) {
      if (newIdx >= 0) {
        // 新键已存在：合并到新键（英文取新键现有值，保持「同一 zh 同一 en」）。
        if (newIdx !== oldIdx) state.loc.splice(oldIdx, 1);
      } else {
        state.loc[oldIdx].zh = newZh;
      }
      _allowDropBuiltin(state, oldZh);
    } else if (newIdx < 0) {
      // 旧键仍被别处使用（或旧键原本无词条）：为新键补一条。
      state.loc.push({ zh: newZh, en: en });
    }
    _syncRenamedBookkeeping(state);
  }

  // 本地化表新增行（空行，等待填写）。返回新行索引。
  function addLocEntry(state) {
    state.loc.push({ zh: '', en: '' });
    return state.loc.length - 1;
  }

  // 内置键、以及仍被物品/强化/道具表引用的行不可删除；只允许删除自定义且未被表引用的新增行。
  function canDeleteLocEntry(state, index) {
    var entry = state.loc[index];
    if (!entry) return false;
    var zh = text(entry.zh);
    if (isBuiltinKey(state, zh)) return false;
    if (isZhUsedByTables(state, zh)) return false;
    return true;
  }

  function deleteLocEntry(state, index) {
    if (!canDeleteLocEntry(state, index)) return false;
    state.loc.splice(index, 1);
    _syncRenamedBookkeeping(state);
    return true;
  }

  // 本地化表「中文原文」列（仅自定义行可改）：修改时把表中引用旧中文的位置一并改到新中文。
  function setLocZh(state, index, newZhRaw) {
    var entry = state.loc[index];
    if (!entry) return false;
    var oldZh = text(entry.zh);
    var newZh = text(newZhRaw);
    if (oldZh === newZh) return true;
    if (isBuiltinKey(state, oldZh)) return false; // 内置键的中文原文只读
    entry.zh = newZh;
    if (oldZh !== '') {
      TABLE_KEYS.forEach(function (table) {
        var pairs = table === 'items' ? ITEM_EN_PAIRS : (table === 'upgrades' ? UPGRADE_EN_PAIRS : CONSUMABLE_EN_PAIRS);
        (state[table] || []).forEach(function (row) {
          pairs.forEach(function (p) {
            if (text(row[p.zh]) === oldZh) row[p.zh] = newZh;
          });
        });
      });
    }
    _syncRenamedBookkeeping(state);
    return true;
  }

  // 表内 English 列编辑：写回本地化表中对应 zh 的 en（不存在则追加）；所有引用同一 zh 的行共享同一英文。
  function setTableEn(state, table, index, enField, value) {
    var rows = state[table];
    if (!Array.isArray(rows) || !rows[index]) return;
    var row = rows[index];
    var pairs = table === 'items' ? ITEM_EN_PAIRS : (table === 'upgrades' ? UPGRADE_EN_PAIRS : CONSUMABLE_EN_PAIRS);
    var pair = null;
    for (var i = 0; i < pairs.length; i++) if (pairs[i].en === enField) pair = pairs[i];
    if (!pair) return;
    var zh = text(row[pair.zh]);
    if (zh === '') return; // 表格里中文原文为空时禁止写英文（先填中文）
    var en = text(value);
    var idx = findLocIndex(state, zh);
    if (idx >= 0) state.loc[idx].en = en;
    else state.loc.push({ zh: zh, en: en });
  }

  // 本地化表 English 列编辑。
  function setLocEn(state, index, value) {
    if (!state.loc[index]) return;
    state.loc[index].en = text(value);
  }

  // 每级效果的展示文案，例如「爪径 +0.05/级 · 倍率 = 1 + 等级 × step」。
  function effectHint(id, step) {
    var meta = UPGRADE_EFFECTS[id];
    if (!meta) return '—';
    var n = toNumber(step);
    if (!isFinite(n) || n <= 0) return meta.label + '：step 无效';
    var shown = meta.percent ? trimNum(n * 100) + '%' : trimNum(n);
    var hint = meta.label + ' +' + shown + '/级';
    if (meta.mult) hint += ' · 倍率 = 1 + 等级 × step';
    return hint;
  }

  // ================= 校验 =================

  function makeEmptyBad() {
    return { items: {}, upgrades: {}, consumables: {}, localization: {} };
  }

  function markBad(bad, table, index, field) {
    if (!bad[table]) return;
    if (index === null || index === undefined || index < 0) return;
    if (!bad[table][index]) bad[table][index] = {};
    if (field) bad[table][index][field] = true;
  }

  function validateWorkspace(state) {
    var errors = [];
    var bad = makeEmptyBad();
    state = state || {};
    var items = Array.isArray(state.items) ? state.items : [];
    var upgrades = Array.isArray(state.upgrades) ? state.upgrades : [];
    var consumables = Array.isArray(state.consumables) ? state.consumables : [];
    var loc = Array.isArray(state.loc) ? state.loc : [];

    function add(table, index, field, message) {
      errors.push({ table: table, index: index === undefined ? null : index, field: field || null, message: message });
      if (table && index !== null && index !== undefined) markBad(bad, table, index, field);
    }

    // ---------- 物品表 ----------
    if (items.length !== ITEM_COUNT) {
      add('items', null, null, '物品表必须恰好 ' + ITEM_COUNT + ' 条，当前 ' + items.length + ' 条');
    }
    var seenItemIds = {};
    var bands = {};
    RARITIES.forEach(function (r) { bands[r] = { min: null, max: null, minIndex: -1, maxIndex: -1, count: 0 }; });

    items.forEach(function (raw, i) {
      raw = raw || {};
      var id = text(raw.id).trim();
      var label = '第 ' + (i + 1) + ' 行' + (id ? '（' + id + '）' : '');
      if (!id) add('items', i, 'id', label + '：缺少 id');
      else if (Object.prototype.hasOwnProperty.call(seenItemIds, id)) {
        var first = seenItemIds[id];
        add('items', i, 'id', 'id 重复：' + id + '（第 ' + (first + 1) + ' 行与第 ' + (i + 1) + ' 行）');
        markBad(bad, 'items', first, 'id');
      } else seenItemIds[id] = i;

      if (isBlank(raw.name)) add('items', i, 'name', label + '：中文名不能为空');
      if (isBlank(raw.category)) add('items', i, 'category', label + '：类别中文不能为空');
      if (isBlank(raw.desc)) add('items', i, 'desc', label + '：中文描述不能为空');
      if (isBlank(raw.glyph)) add('items', i, 'glyph', label + '：glyph 不能为空');

      var rarity = toInt(raw.rarity);
      var price = toInt(raw.basePrice);
      if (RARITIES.indexOf(rarity) < 0) add('items', i, 'rarity', label + '：星级必须为 3–6 的整数');
      if (!Number.isSafeInteger(price) || price <= 0) add('items', i, 'basePrice', label + '：固定价值 basePrice 必须为正整数');

      var accent = text(raw.accent).toUpperCase();
      var sub = text(raw.sub).toUpperCase();
      if (!HEX_COLOR_RE.test(accent)) add('items', i, 'accent', label + '：accent 必须为 #RRGGBB 颜色');
      if (!HEX_COLOR_RE.test(sub)) add('items', i, 'sub', label + '：sub 必须为 #RRGGBB 颜色');

      if (RARITIES.indexOf(rarity) >= 0 && Number.isSafeInteger(price) && price > 0) {
        var b = bands[rarity];
        b.count++;
        if (b.min === null || price < b.min) { b.min = price; b.minIndex = i; }
        if (b.max === null || price > b.max) { b.max = price; b.maxIndex = i; }
      }
    });

    RARITIES.forEach(function (r) {
      if (bands[r].count === 0) {
        add('items', null, null, r + '★ 没有任何物品（每个星级至少 1 件）');
        return;
      }
      if (r < 6 && bands[r + 1].count > 0 && bands[r].max >= bands[r + 1].min) {
        add('items', bands[r].maxIndex, 'basePrice',
          '价格带重叠：' + r + '★ 上限 ' + bands[r].max + ' 不低于 ' + (r + 1) + '★ 下限 ' + bands[r + 1].min);
        markBad(bad, 'items', bands[r].minIndex, 'basePrice');
        markBad(bad, 'items', bands[r].maxIndex, 'basePrice');
        markBad(bad, 'items', bands[r + 1].minIndex, 'basePrice');
        markBad(bad, 'items', bands[r + 1].maxIndex, 'basePrice');
      }
    });

    // ---------- 强化表 ----------
    if (upgrades.length !== UPGRADE_IDS.length) {
      add('upgrades', null, null, '强化表必须恰好 ' + UPGRADE_IDS.length + ' 条，当前 ' + upgrades.length + ' 条');
    }
    var seenUpgradeIds = {};
    upgrades.forEach(function (raw, i) {
      raw = raw || {};
      var id = text(raw.id);
      var label = '第 ' + (i + 1) + ' 行' + (id ? '（' + id + '）' : '');
      if (id === '') add('upgrades', i, 'id', label + '：缺少 id');
      else if (UPGRADE_IDS.indexOf(id) < 0) add('upgrades', i, 'id', label + '：不可新增 id「' + id + '」（只允许六项强化）');
      else if (Object.prototype.hasOwnProperty.call(seenUpgradeIds, id)) {
        add('upgrades', i, 'id', '强化表 id 重复：' + id + '（第 ' + (seenUpgradeIds[id] + 1) + ' 行与第 ' + (i + 1) + ' 行）');
        markBad(bad, 'upgrades', seenUpgradeIds[id], 'id');
      } else seenUpgradeIds[id] = i;

      if (isBlank(raw.name)) add('upgrades', i, 'name', label + '：中文名不能为空');
      if (isBlank(raw.tag)) add('upgrades', i, 'tag', label + '：tag 不能为空');
      if (isBlank(raw.desc)) add('upgrades', i, 'desc', label + '：中文描述不能为空');

      var maxLevel = toInt(raw.maxLevel);
      var baseCost = toInt(raw.baseCost);
      var costScale = toNumber(raw.costScale);
      var step = toNumber(raw.step);
      if (!Number.isInteger(maxLevel) || maxLevel < 1 || maxLevel > 99) {
        add('upgrades', i, 'maxLevel', label + '：最大等级 maxLevel 必须为 1–99 的整数');
      }
      if (!Number.isSafeInteger(baseCost) || baseCost <= 0) {
        add('upgrades', i, 'baseCost', label + '：初始成本 baseCost 必须为正整数');
      }
      if (!isFinite(costScale) || costScale < 1 || costScale > 3) {
        add('upgrades', i, 'costScale', label + '：成本倍率 costScale 必须在 1–3 之间');
      }
      if (!isFinite(step) || step <= 0 || step > 1) {
        add('upgrades', i, 'step', label + '：每级数值 step 必须大于 0 且不超过 1');
      }
    });
    UPGRADE_IDS.forEach(function (id) {
      if (!Object.prototype.hasOwnProperty.call(seenUpgradeIds, id)) {
        add('upgrades', null, 'id', '强化表缺少 id：' + id + '（六项不可新增或删除）');
      }
    });

    // ---------- 道具表 ----------
    if (consumables.length !== CONSUMABLE_IDS.length) {
      add('consumables', null, null, '道具表必须恰好 ' + CONSUMABLE_IDS.length + ' 条，当前 ' + consumables.length + ' 条');
    }
    var seenConsumableIds = {};
    consumables.forEach(function (raw, i) {
      raw = raw || {};
      var id = text(raw.id);
      var label = '第 ' + (i + 1) + ' 行' + (id ? '（' + id + '）' : '');
      if (id === '') add('consumables', i, 'id', label + '：缺少 id');
      else if (CONSUMABLE_IDS.indexOf(id) < 0) add('consumables', i, 'id', label + '：不可新增 id「' + id + '」（只允许两项道具）');
      else if (Object.prototype.hasOwnProperty.call(seenConsumableIds, id)) {
        add('consumables', i, 'id', '道具表 id 重复：' + id + '（第 ' + (seenConsumableIds[id] + 1) + ' 行与第 ' + (i + 1) + ' 行）');
        markBad(bad, 'consumables', seenConsumableIds[id], 'id');
      } else seenConsumableIds[id] = i;

      if (isBlank(raw.name)) add('consumables', i, 'name', label + '：中文名不能为空');
      if (isBlank(raw.tag)) add('consumables', i, 'tag', label + '：tag 不能为空');
      if (isBlank(raw.desc)) add('consumables', i, 'desc', label + '：中文描述不能为空');
      var baseCost = toInt(raw.baseCost);
      if (!Number.isSafeInteger(baseCost) || baseCost <= 0) {
        add('consumables', i, 'baseCost', label + '：基础成本 baseCost 必须为正整数');
      }
    });
    CONSUMABLE_IDS.forEach(function (id) {
      if (!Object.prototype.hasOwnProperty.call(seenConsumableIds, id)) {
        add('consumables', null, 'id', '道具表缺少 id：' + id + '（两项不可新增或删除）');
      }
    });

    // ---------- 本地化表 ----------
    var locMap = {};
    loc.forEach(function (raw, i) {
      raw = raw || {};
      var zh = text(raw.zh);
      var en = text(raw.en);
      var label = '本地化表第 ' + (i + 1) + ' 行';
      if (isBlank(zh)) add('localization', i, 'zh', label + '：中文原文不能为空');
      if (isBlank(en)) add('localization', i, 'en', label + '：English 不能为空');
      if (!isBlank(zh)) {
        if (Object.prototype.hasOwnProperty.call(locMap, zh)) {
          add('localization', i, 'zh', '中文原文重复：' + JSON.stringify(zh) + '（本地化表第 ' + (locMap[zh] + 1) + ' 行与第 ' + (i + 1) + ' 行）');
          markBad(bad, 'localization', locMap[zh], 'zh');
        } else locMap[zh] = i;
      }
    });

    // 内置键保护：加载时存在的内置键，不能从本地化表直接删掉；因表内中文改名被替换掉的除外。
    var requiredBuiltin = (state.meta && Array.isArray(state.meta.requiredBuiltinKeys)) ? state.meta.requiredBuiltinKeys : [];
    var renamedBuiltin = (state.meta && Array.isArray(state.meta.renamedBuiltin)) ? state.meta.renamedBuiltin : [];
    requiredBuiltin.forEach(function (zh) {
      if (!Object.prototype.hasOwnProperty.call(locMap, zh) && renamedBuiltin.indexOf(zh) < 0) {
        add('localization', null, 'zh', '内置词条不可删除：' + JSON.stringify(zh) + '（只能修改英文；如需改中文原文，请在物品/强化/道具表内改名）');
      }
    });

    // ---------- 表文本 → 本地化英文绑定 ----------
    function checkBinding(table, i, zhField, zhRaw, enField, enLabel, rowLabel) {
      var zh = text(zhRaw);
      if (isBlank(zh)) return; // 中文为空的错误已在上面报过
      if (!Object.prototype.hasOwnProperty.call(locMap, zh)) {
        add(table, i, enField, rowLabel + '：缺少 English ' + enLabel + '（本地化表中没有中文「' + zh + '」的词条）');
        return;
      }
      var en = text(loc[locMap[zh]].en);
      if (isBlank(en)) {
        add(table, i, enField, rowLabel + '：English ' + enLabel + ' 不能为空（本地化表「' + zh + '」的英文为空）');
      }
    }

    items.forEach(function (raw, i) {
      raw = raw || {};
      var id = text(raw.id).trim();
      var rowLabel = '第 ' + (i + 1) + ' 行' + (id ? '（' + id + '）' : '');
      ITEM_EN_PAIRS.forEach(function (p) {
        checkBinding('items', i, p.zh, raw[p.zh], p.en, p.label, rowLabel);
      });
    });
    upgrades.forEach(function (raw, i) {
      raw = raw || {};
      var id = text(raw.id);
      var rowLabel = '第 ' + (i + 1) + ' 行' + (id ? '（' + id + '）' : '');
      UPGRADE_EN_PAIRS.forEach(function (p) {
        checkBinding('upgrades', i, p.zh, raw[p.zh], p.en, p.label, rowLabel);
      });
    });
    consumables.forEach(function (raw, i) {
      raw = raw || {};
      var id = text(raw.id);
      var rowLabel = '第 ' + (i + 1) + ' 行' + (id ? '（' + id + '）' : '');
      CONSUMABLE_EN_PAIRS.forEach(function (p) {
        checkBinding('consumables', i, p.zh, raw[p.zh], p.en, p.label, rowLabel);
      });
    });

    return { ok: errors.length === 0, errors: errors, bad: bad };
  }

  return {
    ITEM_COUNT: ITEM_COUNT,
    RARITIES: RARITIES,
    ITEM_FIELDS: ITEM_FIELDS,
    ITEM_EN_PAIRS: ITEM_EN_PAIRS,
    UPGRADE_IDS: UPGRADE_IDS,
    CONSUMABLE_IDS: CONSUMABLE_IDS,
    UPGRADE_FIELDS: UPGRADE_FIELDS,
    CONSUMABLE_FIELDS: CONSUMABLE_FIELDS,
    UPGRADE_EN_PAIRS: UPGRADE_EN_PAIRS,
    CONSUMABLE_EN_PAIRS: CONSUMABLE_EN_PAIRS,
    UPGRADE_EFFECTS: UPGRADE_EFFECTS,
    TABLE_KEYS: TABLE_KEYS,
    TABLE_LABELS: TABLE_LABELS,
    text: text,
    isBlank: isBlank,
    toNumber: toNumber,
    toInt: toInt,
    normalizeItem: normalizeItem,
    normalizeUpgrade: normalizeUpgrade,
    normalizeConsumable: normalizeConsumable,
    canonicalConfig: canonicalConfig,
    canonicalLocalization: canonicalLocalization,
    serializeCatalog: serializeCatalog,
    serializeConfig: serializeConfig,
    serializeLocalization: serializeLocalization,
    hydrateWorkspace: hydrateWorkspace,
    buildPayload: buildPayload,
    stateSnapshot: stateSnapshot,
    buildLocMap: buildLocMap,
    findLocIndex: findLocIndex,
    getLocEn: getLocEn,
    isBuiltinKey: isBuiltinKey,
    locUsage: locUsage,
    isZhUsedByTables: isZhUsedByTables,
    setTableCellZh: setTableCellZh,
    addLocEntry: addLocEntry,
    canDeleteLocEntry: canDeleteLocEntry,
    deleteLocEntry: deleteLocEntry,
    setLocZh: setLocZh,
    setTableEn: setTableEn,
    setLocEn: setLocEn,
    effectHint: effectHint,
    validateWorkspace: validateWorkspace
  };
});
