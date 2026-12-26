// 亿万娃娃屋 · 配表工坊 · 纯逻辑核心（v0.2.5；浏览器与 Node 共用；零第三方依赖，不发网络请求）
// 数据模型：
//   localization.json = { entries: [{ key, zh, en }] } —— key 稳定；zh 可编辑；en 可编辑。
//   物品 / 强化 / 道具表不存文本，只用 *Key 绑定到 localization 条目；catalog.json / game-config.json 写盘时中文取绑定 zh。
//   绑定关系不写入 catalog/game-config：加载时按「表内中文 == localization.zh」匹配回 key（服务端完成）。
// 负责：校验、编辑辅助、翻译记忆同步、payload、统一序列化、相对 HEAD 的逐格 diff。
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.ConfigCore = factory();
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var SCHEMA_VERSION = 2;
  var ITEM_COUNT = 48;
  var RARITIES = [3, 4, 5, 6];
  var ITEM_FIELDS = ['id', 'rarity', 'name', 'category', 'basePrice', 'desc', 'glyph', 'accent', 'sub'];
  var UPGRADE_IDS = ['clawSize', 'valueMult', 'clawGrip', 'luck', 'clawSpeed', 'critSell'];
  var CONSUMABLE_IDS = ['fever_charm', 'gold_bless'];
  var UPGRADE_FIELDS = ['id', 'name', 'tag', 'desc', 'maxLevel', 'baseCost', 'costScale', 'step'];
  var CONSUMABLE_FIELDS = ['id', 'name', 'tag', 'desc', 'baseCost'];

  // 表内文本字段 ↔ 绑定 key 字段 ↔ 英文列（DOM 字段名）
  var ITEM_PAIRS = [
    { keyField: 'nameKey', zhField: 'name', enField: 'nameEn', zhLabel: '中文名', enLabel: 'English name', zhRequired: '中文名不能为空' },
    { keyField: 'categoryKey', zhField: 'category', enField: 'categoryEn', zhLabel: '类别中文', enLabel: 'English category', zhRequired: '类别中文不能为空' },
    { keyField: 'descKey', zhField: 'desc', enField: 'descEn', zhLabel: '中文描述', enLabel: 'English description', zhRequired: '中文描述不能为空' }
  ];
  var UPGRADE_PAIRS = [
    { keyField: 'nameKey', zhField: 'name', enField: 'nameEn', zhLabel: '中文名', enLabel: 'English name', zhRequired: '中文名不能为空' },
    { keyField: 'descKey', zhField: 'desc', enField: 'descEn', zhLabel: '中文描述', enLabel: 'English description', zhRequired: '中文描述不能为空' }
  ];
  var CONSUMABLE_PAIRS = UPGRADE_PAIRS;
  var EN_PAIRS_BY_TABLE = { items: ITEM_PAIRS, upgrades: UPGRADE_PAIRS, consumables: CONSUMABLE_PAIRS };
  var TABLES = ['items', 'upgrades', 'consumables'];
  var TABLE_LABELS = { items: '物品表', upgrades: '强化表', consumables: '道具表', localization: '本地化表' };
  var LOCALIZATION_LABEL = '本地化表';

  // 每级效果类型的展示文案（按 id 固定；step 由表格配置）。
  var UPGRADE_EFFECTS = {
    clawSize: { label: '爪径', percent: false, mult: true },
    valueMult: { label: '售价', percent: true, mult: false },
    clawGrip: { label: '夹持力', percent: false, mult: true },
    luck: { label: '幸运权重', percent: false, mult: false },
    clawSpeed: { label: '速度', percent: false, mult: true },
    critSell: { label: '整批加价概率', percent: true, mult: false }
  };

  // 图集映射（8 列 × 6 行；与 tools/catalog-editor 的 ATLAS_GLYPHS 及 Treasures.png 一致）。服务端也会返回 glyphMap。
  var DEFAULT_GLYPH_MAP = {
    glyphs: [
      'cassette', 'cat', 'bottle', 'robot', 'orb', 'vinyl', 'camera', 'musicbox',
      'vase', 'gem', 'badge', 'headset', 'watch', 'mecha', 'perfume', 'synth',
      'cube', 'butterfly', 'ring', 'globe', 'mask', 'gem2', 'sneaker', 'scale',
      'bear', 'tourbillon', 'scarab', 'egg', 'console', 'sunmask', 'meteor', 'pegasus',
      'scepter', 'diamond', 'seal', 'car', 'ruby', 'dragon', 'crown', 'phoenix',
      'key', 'orrery', 'god_doll', 'starcore', 'sword', 'blackcard', 'chalice', 'escape_key'
    ],
    columns: 8,
    rows: 6,
    tile: 384,
    atlasUrl: '/api/atlas.png'
  };

  var HEX_COLOR_RE = /^#[0-9A-Fa-f]{6}$/;
  var NUM_RE = /^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$/;
  var MAX_SAFE_INT = 9007199254740991;

  var DIFF_FIELDS = {
    items: [
      { field: 'id', label: 'id' }, { field: 'rarity', label: '星级" rarity"' }, { field: 'name', label: '中文名' },
      { field: 'nameEn', label: 'English name' }, { field: 'category', label: '类别中文' }, { field: 'categoryEn', label: 'English category' },
      { field: 'basePrice', label: '固定价值 basePrice' }, { field: 'desc', label: '中文描述' }, { field: 'descEn', label: 'English description' },
      { field: 'glyph', label: 'glyph' }, { field: 'accent', label: 'accent' }, { field: 'sub', label: 'sub' }
    ],
    upgrades: [
      { field: 'id', label: 'id' }, { field: 'name', label: '中文名' }, { field: 'nameEn', label: 'English name' },
      { field: 'tag', label: 'tag' }, { field: 'desc', label: '中文描述' }, { field: 'descEn', label: 'English description' },
      { field: 'maxLevel', label: '最大等级 maxLevel' }, { field: 'baseCost', label: '初始成本 baseCost' },
      { field: 'costScale', label: '成本倍率 costScale' }, { field: 'step', label: '每级数值 step' }
    ],
    consumables: [
      { field: 'id', label: 'id' }, { field: 'name', label: '中文名' }, { field: 'nameEn', label: 'English name' },
      { field: 'tag', label: 'tag' }, { field: 'desc', label: '中文描述' }, { field: 'descEn', label: 'English description' },
      { field: 'baseCost', label: '基础成本 baseCost' }
    ]
  };
  // 修正 items.rarity 的显示标签（避免上面字符串里的多余字符）
  DIFF_FIELDS.items[1].label = '星级 rarity';

  // ===================== 基础类型 =====================

  function text(value) { return value === null || value === undefined ? '' : String(value); }
  function isBlank(value) { return text(value).trim() === ''; }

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
  function toInt(value) {
    var n = toNumber(value);
    if (!Number.isSafeInteger(n)) return NaN;
    return n === 0 ? 0 : n;
  }
  function round6(n) { return Math.round(n * 1e6) / 1e6; }
  function trimNum(n) { return isFinite(n) ? String(round6(n)) : '—'; }
  function nf(n) { return String(n === null || n === undefined ? 0 : n).replace(/\B(?=(\d{3})+(?!\d))/g, ','); }

  // ===================== 本地化条目辅助 =====================

  // 兼容旧结构与新结构：缺 key 的旧条目把 zh 当 key。
  function normalizeLocEntry(raw) {
    raw = raw || {};
    var zh = text(raw.zh);
    var key = Object.prototype.hasOwnProperty.call(raw, 'key') && raw.key !== null && raw.key !== undefined ? text(raw.key) : zh;
    return { key: key, zh: zh, en: text(raw.en) };
  }

  function normalizeLocEntries(entries) {
    return (Array.isArray(entries) ? entries : []).map(normalizeLocEntry);
  }

  function buildLocMaps(loc) {
    var byKey = {};
    var byZh = {};
    var locKeyCounts = {};
    var locZhCounts = {};
    (loc || []).forEach(function (e) {
      var key = text(e && e.key);
      var zh = text(e && e.zh);
      locKeyCounts[key] = (locKeyCounts[key] || 0) + 1;
      locZhCounts[zh] = (locZhCounts[zh] || 0) + 1;
      if (!Object.prototype.hasOwnProperty.call(byKey, key)) byKey[key] = e;
      if (!Object.prototype.hasOwnProperty.call(byZh, zh)) byZh[zh] = e;
    });
    return { byKey: byKey, byZh: byZh, locKeyCounts: locKeyCounts, locZhCounts: locZhCounts };
  }

  function findLocIndexByKey(state, key) {
    for (var i = 0; i < state.loc.length; i++) if (text(state.loc[i].key) === key) return i;
    return -1;
  }
  function getEntryByKey(state, key) {
    var i = findLocIndexByKey(state, key);
    return i < 0 ? null : state.loc[i];
  }
  function getZhForKey(state, key) {
    var e = getEntryByKey(state, key);
    return e ? text(e.zh) : '';
  }
  function getEnForKey(state, key) {
    var e = getEntryByKey(state, key);
    return e ? text(e.en) : '';
  }
  function getZh(state, table, row, pair) {
    return row ? getZhForKey(state, row[pair.keyField]) : '';
  }
  function getEn(state, table, row, pair) {
    return row ? getEnForKey(state, row[pair.keyField]) : '';
  }

  // 某 key 被物品/强化/道具表引用的次数（文本字段级）。
  function locUsage(state) {
    var usage = {};
    TABLES.forEach(function (table) {
      (state[table] || []).forEach(function (row) {
        EN_PAIRS_BY_TABLE[table].forEach(function (p) {
          var k = text(row && row[p.keyField]);
          if (k !== '') usage[k] = (usage[k] || 0) + 1;
        });
      });
    });
    return usage;
  }

  // 每个 key 被哪些表格字段引用：{ key: [{table, index, field, keyField}] }（field 为中文列 DOM 字段名）。
  // 用于共享 key 提示（同 key 共 N 处引用，如 items[2].category / items[13].category）。
  function locRefs(state) {
    var refs = {};
    TABLES.forEach(function (table) {
      (state[table] || []).forEach(function (row, i) {
        EN_PAIRS_BY_TABLE[table].forEach(function (p) {
          var k = text(row && row[p.keyField]);
          if (k === '') return;
          if (!refs[k]) refs[k] = [];
          refs[k].push({ table: table, index: i, field: p.zhField, keyField: p.keyField });
        });
      });
    });
    return refs;
  }

  // 本地化「可见性」统计（本地化文本页只展示未被三表引用的通用词条）：
  //   total = localization 总条数；bound = 被三表引用、在本地化页隐藏的条数；generic = 可见通用条数；
  //   visibleIndexes = 可见条目在 state.loc 中的原始索引（隐藏行不渲染，但索引不压缩）。
  function locStats(state) {
    var usage = locUsage(state);
    var loc = Array.isArray(state && state.loc) ? state.loc : [];
    var visibleIndexes = [];
    var bound = 0;
    loc.forEach(function (e, i) {
      if ((usage[text(e && e.key)] || 0) > 0) bound++;
      else visibleIndexes.push(i);
    });
    return { total: loc.length, bound: bound, generic: loc.length - bound, visibleIndexes: visibleIndexes, usage: usage };
  }

  function isBuiltinKey(state, key) {
    return !!(state.meta && Array.isArray(state.meta.builtinKeys) && state.meta.builtinKeys.indexOf(key) >= 0);
  }

  function isZhUsedByTables(state, zh) {
    if (zh === '') return false;
    return state.loc.some(function (e) { return e.zh === zh && (locUsage(state)[e.key] || 0) > 0; });
  }

  // ===================== 规范化（写盘格式） =====================

  function canonicalItemFromState(state, row) {
    return {
      id: text(row.id),
      rarity: toInt(row.rarity),
      name: getZhForKey(state, row.nameKey),
      category: getZhForKey(state, row.categoryKey),
      basePrice: toInt(row.basePrice),
      desc: getZhForKey(state, row.descKey),
      glyph: text(row.glyph),
      accent: text(row.accent).toUpperCase(),
      sub: text(row.sub).toUpperCase()
    };
  }
  function canonicalUpgradeFromState(state, row) {
    return {
      id: text(row.id),
      name: getZhForKey(state, row.nameKey),
      tag: text(row.tag),
      desc: getZhForKey(state, row.descKey),
      maxLevel: toInt(row.maxLevel),
      baseCost: toInt(row.baseCost),
      costScale: toNumber(row.costScale),
      step: toNumber(row.step)
    };
  }
  function canonicalConsumableFromState(state, row) {
    return {
      id: text(row.id),
      name: getZhForKey(state, row.nameKey),
      tag: text(row.tag),
      desc: getZhForKey(state, row.descKey),
      baseCost: toInt(row.baseCost)
    };
  }

  function serializeCatalog(state) {
    return JSON.stringify({ items: state.items.map(function (r) { return canonicalItemFromState(state, r); }) }, null, 2) + '\n';
  }
  function serializeConfig(state) {
    return JSON.stringify({
      upgrades: state.upgrades.map(function (r) { return canonicalUpgradeFromState(state, r); }),
      consumables: state.consumables.map(function (r) { return canonicalConsumableFromState(state, r); })
    }, null, 2) + '\n';
  }
  function serializeLocalization(state) {
    return JSON.stringify({ entries: state.loc.map(function (e) { return { key: text(e.key), zh: text(e.zh), en: text(e.en) }; }) }, null, 2) + '\n';
  }

  // ===================== 工作区状态 =====================

  function copyItemForEdit(raw, byKey, byZh) {
    raw = raw || {};
    function bind(keyField, zhField, enField) {
      var k = raw[keyField];
      if (typeof k === 'string' && Object.prototype.hasOwnProperty.call(byKey, k)) return k;
      var zh = text(raw[zhField]);
      if (zh !== '' && Object.prototype.hasOwnProperty.call(byZh, zh)) return text(byZh[zh].key);
      return null;
    }
    return {
      id: text(raw.id),
      rarity: raw.rarity === null || raw.rarity === undefined ? '' : raw.rarity,
      basePrice: raw.basePrice === null || raw.basePrice === undefined ? '' : raw.basePrice,
      glyph: text(raw.glyph),
      accent: text(raw.accent),
      sub: text(raw.sub),
      nameKey: bind('nameKey', 'name', 'nameEn'),
      categoryKey: bind('categoryKey', 'category', 'categoryEn'),
      descKey: bind('descKey', 'desc', 'descEn')
    };
  }

  function copyUpgradeForEdit(raw, byKey, byZh) {
    raw = raw || {};
    function bind(keyField, zhField) {
      var k = raw[keyField];
      if (typeof k === 'string' && Object.prototype.hasOwnProperty.call(byKey, k)) return k;
      var zh = text(raw[zhField]);
      if (zh !== '' && Object.prototype.hasOwnProperty.call(byZh, zh)) return text(byZh[zh].key);
      return null;
    }
    return {
      id: text(raw.id),
      tag: text(raw.tag),
      maxLevel: raw.maxLevel === null || raw.maxLevel === undefined ? '' : raw.maxLevel,
      baseCost: raw.baseCost === null || raw.baseCost === undefined ? '' : raw.baseCost,
      costScale: raw.costScale === null || raw.costScale === undefined ? '' : raw.costScale,
      step: raw.step === null || raw.step === undefined ? '' : raw.step,
      nameKey: bind('nameKey', 'name', 'nameEn'),
      descKey: bind('descKey', 'desc', 'descEn')
    };
  }

  function copyConsumableForEdit(raw, byKey, byZh) {
    raw = raw || {};
    function bind(keyField, zhField) {
      var k = raw[keyField];
      if (typeof k === 'string' && Object.prototype.hasOwnProperty.call(byKey, k)) return k;
      var zh = text(raw[zhField]);
      if (zh !== '' && Object.prototype.hasOwnProperty.call(byZh, zh)) return text(byZh[zh].key);
      return null;
    }
    return {
      id: text(raw.id),
      tag: text(raw.tag),
      baseCost: raw.baseCost === null || raw.baseCost === undefined ? '' : raw.baseCost,
      nameKey: bind('nameKey', 'name', 'nameEn'),
      descKey: bind('descKey', 'desc', 'descEn')
    };
  }

  function normalizeGlyphMap(raw) {
    raw = raw || {};
    var glyphs = Array.isArray(raw.glyphs) && raw.glyphs.length ? raw.glyphs.map(text) : DEFAULT_GLYPH_MAP.glyphs;
    return {
      glyphs: glyphs,
      columns: Number.isInteger(raw.columns) && raw.columns > 0 ? raw.columns : 8,
      rows: Number.isInteger(raw.rows) && raw.rows > 0 ? raw.rows : 6,
      tile: Number.isFinite(Number(raw.tile)) && Number(raw.tile) > 0 ? Number(raw.tile) : 384,
      atlasUrl: text(raw.atlasUrl) || '/api/atlas.png'
    };
  }

  function normalizeMemory(raw) {
    var list = [];
    if (Array.isArray(raw)) list = raw;
    else if (raw && Array.isArray(raw.entries)) list = raw.entries;
    else if (raw && typeof raw === 'object') list = Object.keys(raw).map(function (k) { return { zh: k, en: raw[k] }; });
    return list.filter(function (e) { return e && typeof e.zh === 'string' && typeof e.en === 'string'; })
      .map(function (e) { return { zh: e.zh, en: e.en }; });
  }

  // 把 /api/data 返回（或原始三份 JSON + 绑定 key）转成可编辑状态。
  // resp 形状：{catalog:{items}, config:{upgrades,consumables}, localization:{entries}, meta:{builtinKeys,paths},
  //            glyphMap?, translationMemory?}；表行可带 *Key；旧数据（无 *Key）会自动按 zh 匹配。
  function hydrateWorkspace(resp) {
    resp = resp || {};
    var catalog = resp.catalog || {};
    var config = resp.config || {};
    var localization = resp.localization || {};
    var loc = normalizeLocEntries(localization.entries);
    var maps = buildLocMaps(loc);
    var byKey = maps.byKey;
    var byZh = maps.byZh;
    var items = (Array.isArray(catalog.items) ? catalog.items : []).map(function (raw) { return copyItemForEdit(raw, byKey, byZh); });
    var upgrades = (Array.isArray(config.upgrades) ? config.upgrades : []).map(function (raw) { return copyUpgradeForEdit(raw, byKey, byZh); });
    var consumables = (Array.isArray(config.consumables) ? config.consumables : []).map(function (raw) { return copyConsumableForEdit(raw, byKey, byZh); });
    var meta = resp.meta || {};
    var builtinKeys = Array.isArray(meta.builtinKeys) ? meta.builtinKeys.map(text) : [];
    return {
      items: items,
      upgrades: upgrades,
      consumables: consumables,
      loc: loc,
      meta: { builtinKeys: builtinKeys, paths: meta.paths || {} },
      glyphMap: normalizeGlyphMap(resp.glyphMap),
      translationMemory: normalizeMemory(resp.translationMemory)
    };
  }

  // 供测试/离线纯逻辑用：从原始 catalog/config/localization（旧或新 schema）+ builtinKeys 构造状态。
  function hydrateRaw(catalog, config, localization, builtinKeys, glyphMap, translationMemory) {
    return hydrateWorkspace({
      catalog: catalog, config: config, localization: localization,
      meta: { builtinKeys: builtinKeys || [] }, glyphMap: glyphMap, translationMemory: translationMemory || []
    });
  }

  // POST /api/save 的负载：表行带绑定的 *Key、中文/英文（由 localization 派生）、数值。
  function buildPayload(state) {
    var maps = buildLocMaps(state.loc);
    function zh(k) { var e = maps.byKey[k]; return e ? text(e.zh) : ''; }
    function en(k) { var e = maps.byKey[k]; return e ? text(e.en) : ''; }
    return {
      schemaVersion: SCHEMA_VERSION,
      catalog: {
        items: (state.items || []).map(function (row) {
          return {
            id: text(row.id), rarity: toInt(row.rarity), name: zh(row.nameKey), category: zh(row.categoryKey),
            basePrice: toInt(row.basePrice), desc: zh(row.descKey), glyph: text(row.glyph),
            accent: text(row.accent).toUpperCase(), sub: text(row.sub).toUpperCase(),
            nameKey: row.nameKey, categoryKey: row.categoryKey, descKey: row.descKey,
            nameEn: en(row.nameKey), categoryEn: en(row.categoryKey), descEn: en(row.descKey)
          };
        })
      },
      config: {
        upgrades: (state.upgrades || []).map(function (row) {
          return {
            id: text(row.id), name: zh(row.nameKey), tag: text(row.tag), desc: zh(row.descKey),
            maxLevel: toInt(row.maxLevel), baseCost: toInt(row.baseCost), costScale: toNumber(row.costScale), step: toNumber(row.step),
            nameKey: row.nameKey, descKey: row.descKey, nameEn: en(row.nameKey), descEn: en(row.descKey)
          };
        }),
        consumables: (state.consumables || []).map(function (row) {
          return {
            id: text(row.id), name: zh(row.nameKey), tag: text(row.tag), desc: zh(row.descKey), baseCost: toInt(row.baseCost),
            nameKey: row.nameKey, descKey: row.descKey, nameEn: en(row.nameKey), descEn: en(row.descKey)
          };
        })
      },
      localization: { entries: (state.loc || []).map(function (e) { return { key: text(e.key), zh: text(e.zh), en: text(e.en) }; }) }
    };
  }

  // 「未保存修改」比较：只包含可编辑内容（不含 baseline/git）。
  function stateSnapshot(state) {
    return JSON.stringify({
      catalog: { items: (state.items || []).map(function (r) { return { id: r.id, rarity: r.rarity, basePrice: r.basePrice, glyph: r.glyph, accent: r.accent, sub: r.sub, nameKey: r.nameKey, categoryKey: r.categoryKey, descKey: r.descKey }; }) },
      config: {
        upgrades: (state.upgrades || []).map(function (r) { return { id: r.id, tag: r.tag, maxLevel: r.maxLevel, baseCost: r.baseCost, costScale: r.costScale, step: r.step, nameKey: r.nameKey, descKey: r.descKey }; }),
        consumables: (state.consumables || []).map(function (r) { return { id: r.id, tag: r.tag, baseCost: r.baseCost, nameKey: r.nameKey, descKey: r.descKey }; })
      },
      localization: { entries: (state.loc || []).map(function (e) { return { key: e.key, zh: e.zh, en: e.en }; }) }
    });
  }

  // ===================== 编辑辅助 =====================

  // 改表格中文（zh 字段）→ 更新该行绑定 key 的 localization.zh；所有引用同 key 的表格单元格同步显示新中文。key 固定。
  function setTableZh(state, table, index, zhField, value) {
    var row = state[table] && state[table][index];
    if (!row) return false;
    var pair = null;
    EN_PAIRS_BY_TABLE[table].forEach(function (p) { if (p.zhField === zhField) pair = p; });
    if (!pair) return false;
    var key = row[pair.keyField];
    var idx = findLocIndexByKey(state, key);
    if (idx < 0) return false;
    state.loc[idx].zh = text(value);
    return true;
  }

  // 改表格 English → 更新绑定 key 的 localization.en。
  function setTableEn(state, table, index, enField, value) {
    var row = state[table] && state[table][index];
    if (!row) return false;
    var pair = null;
    EN_PAIRS_BY_TABLE[table].forEach(function (p) { if (p.enField === enField) pair = p; });
    if (!pair) return false;
    var idx = findLocIndexByKey(state, row[pair.keyField]);
    if (idx < 0) return false;
    state.loc[idx].en = text(value);
    return true;
  }

  // 本地化表直接改 zh：所有引用该 key 的表格单元格自动显示新中文（单一数据源）。
  function setLocZh(state, index, value) {
    if (!state.loc[index]) return false;
    state.loc[index].zh = text(value);
    return true;
  }
  function setLocEn(state, index, value) {
    if (!state.loc[index]) return false;
    state.loc[index].en = text(value);
    return true;
  }

  function nextCustomKey(state) {
    var used = {};
    state.loc.forEach(function (e) { used[text(e.key)] = true; });
    var n = 1;
    while (used['custom_' + n]) n++;
    return 'custom_' + n;
  }

  // 新增自定义本地化行：自动生成唯一 key（custom_1、custom_2…）。zh/en 初始为空，待填写。
  function addLocEntry(state) {
    var key = nextCustomKey(state);
    state.loc.push({ key: key, zh: '', en: '' });
    return state.loc.length - 1;
  }

  // 内置 key 不可删除；被物品/强化/道具表引用的自定义 key 也不可删除（需先解除绑定——当前 UI 不提供改绑定）。
  function canDeleteLocEntry(state, index) {
    var entry = state.loc[index];
    if (!entry) return false;
    if (isBuiltinKey(state, entry.key)) return false;
    if ((locUsage(state)[entry.key] || 0) > 0) return false;
    return true;
  }

  function deleteLocEntry(state, index) {
    if (!canDeleteLocEntry(state, index)) return false;
    state.loc.splice(index, 1);
    return true;
  }

  // ===================== 翻译记忆 =====================

  function buildMemoryMap(entries) {
    var map = {};
    normalizeMemory(entries).forEach(function (e) { map[e.zh] = e.en; });
    return map;
  }

  // 按「该格对应的中文」在翻译记忆中查英文；找到则写入绑定 key 的 en（联动所有引用位置），找不到不改动。
  // 参数：table='localization' 时 field 为 'en'（同行 zh）；其它表 field 为 nameEn/descEn/categoryEn。
  // 返回 {ok, en?, zh?, key?} 或 {ok:false, reason:'not-found'|'empty-zh'|'bad-target'|'no-entry'}。
  function syncEnFromMemory(state, table, index, field) {
    var entry = null;
    if (table === 'localization') {
      if (field !== 'en') return { ok: false, reason: 'bad-target' };
      entry = state.loc[index] || null;
    } else {
      var pairs = EN_PAIRS_BY_TABLE[table];
      var row = state[table] && state[table][index];
      if (!pairs || !row) return { ok: false, reason: 'bad-target' };
      var pair = null;
      pairs.forEach(function (p) { if (p.enField === field) pair = p; });
      if (!pair) return { ok: false, reason: 'bad-target' };
      var idx = findLocIndexByKey(state, row[pair.keyField]);
      entry = idx >= 0 ? state.loc[idx] : null;
    }
    if (!entry) return { ok: false, reason: 'no-entry' };
    var zh = text(entry.zh);
    if (zh.trim() === '') return { ok: false, reason: 'empty-zh', key: entry.key };
    var mem = buildMemoryMap(state.translationMemory);
    if (!Object.prototype.hasOwnProperty.call(mem, zh) || text(mem[zh]).trim() === '') {
      return { ok: false, reason: 'not-found', zh: zh, key: entry.key };
    }
    entry.en = text(mem[zh]);
    return { ok: true, en: entry.en, zh: zh, key: entry.key };
  }

  // ===================== Glyph 图集 =====================

  function glyphIndex(state, glyph) {
    var map = (state && state.glyphMap) || DEFAULT_GLYPH_MAP;
    return map.glyphs.indexOf(text(glyph));
  }
  // 返回 {known, index, x, y}；x/y 为图集内图标左上角像素坐标（tile=384）。
  function glyphInfo(state, glyph) {
    var map = (state && state.glyphMap) || DEFAULT_GLYPH_MAP;
    var idx = map.glyphs.indexOf(text(glyph));
    if (idx < 0) return { known: false, index: -1, x: 0, y: 0, tile: map.tile, columns: map.columns, rows: map.rows };
    return {
      known: true, index: idx, x: (idx % map.columns) * map.tile, y: Math.floor(idx / map.columns) * map.tile,
      tile: map.tile, columns: map.columns, rows: map.rows
    };
  }

  // ===================== 校验 =====================

  function makeEmptyBad() { return { items: {}, upgrades: {}, consumables: {}, localization: {} }; }
  function markBad(bad, table, index, field) {
    if (!bad[table] || index === null || index === undefined || index < 0) return;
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
    var maps = buildLocMaps(loc);
    var byKey = maps.byKey;

    function add(table, index, field, message) {
      errors.push({ table: table, index: index === undefined ? null : index, field: field || null, message: message });
      if (table && index !== null && index !== undefined) markBad(bad, table, index, field);
    }

    // ---------- 本地化表（先校验，供表绑定检查） ----------
    var firstByKey = {};
    var firstByZh = {};
    loc.forEach(function (raw, i) {
      raw = raw || {};
      var key = text(raw.key);
      var zh = text(raw.zh);
      var en = text(raw.en);
      var label = '本地化表第 ' + (i + 1) + ' 行' + (key ? '（key=' + key + '）' : '');
      if (isBlank(key)) add('localization', i, 'key', '本地化表第 ' + (i + 1) + ' 行：key 不能为空');
      if (isBlank(zh)) add('localization', i, 'zh', label + '：中文文本不能为空');
      if (isBlank(en)) add('localization', i, 'en', label + '：English 不能为空');
      if (!isBlank(key)) {
        if (Object.prototype.hasOwnProperty.call(firstByKey, key)) {
          add('localization', i, 'key', 'key 重复：' + JSON.stringify(key) + '（本地化表第 ' + (firstByKey[key] + 1) + ' 行与第 ' + (i + 1) + ' 行）');
          markBad(bad, 'localization', firstByKey[key], 'key');
        } else firstByKey[key] = i;
      }
      if (!isBlank(zh)) {
        if (Object.prototype.hasOwnProperty.call(firstByZh, zh)) {
          add('localization', i, 'zh', '中文文本重复：' + JSON.stringify(zh) + '（本地化表第 ' + (firstByZh[zh] + 1) + ' 行与第 ' + (i + 1) + ' 行）——中文 zh 必须全局唯一');
          markBad(bad, 'localization', firstByZh[zh], 'zh');
        } else firstByZh[zh] = i;
      }
    });

    // 内置 key 不可删除：builtin-keys 清单中的 key 必须都存在于本地化表。
    var builtinKeys = (state.meta && Array.isArray(state.meta.builtinKeys)) ? state.meta.builtinKeys : [];
    builtinKeys.forEach(function (k) {
      if (!Object.prototype.hasOwnProperty.call(firstByKey, k)) {
        add('localization', null, 'key', '内置词条不可删除：key=' + JSON.stringify(k) + '（内置 key 不能删除；可修改其 zh / en）');
      }
    });

    // 绑定检查：表字段 → key → 条目存在；中文/英文非空。
    function checkBinding(table, i, pair, row, rowLabel) {
      var key = row ? row[pair.keyField] : null;
      var entry = key !== null && key !== undefined ? byKey[key] : null;
      if (!entry) {
        add(table, i, pair.zhField, rowLabel + '：未绑定本地化词条（key=' + JSON.stringify(key === null || key === undefined ? '' : key) + ' 不存在）');
        add(table, i, pair.enField, rowLabel + '：未绑定本地化词条（key=' + JSON.stringify(key === null || key === undefined ? '' : key) + ' 不存在）');
        return { zh: '', en: '' };
      }
      var zh = text(entry.zh);
      var en = text(entry.en);
      if (isBlank(zh)) add(table, i, pair.zhField, rowLabel + '：' + pair.zhRequired + '（本地化 key=' + key + ' 的中文为空）');
      if (isBlank(en)) add(table, i, pair.enField, rowLabel + '：English ' + pair.enLabel.replace(/^English /, '') + ' 不能为空（本地化 key=' + key + ' 的英文为空）');
      return { zh: zh, en: en };
    }

    // ---------- 物品表 ----------
    if (items.length !== ITEM_COUNT) add('items', null, null, '物品表必须恰好 ' + ITEM_COUNT + ' 条，当前 ' + items.length + ' 条');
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

      var texts = {};
      ITEM_PAIRS.forEach(function (p) { texts[p.zhField] = checkBinding('items', i, p, raw, label); });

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
      if (bands[r].count === 0) { add('items', null, null, r + '★ 没有任何物品（每个星级至少 1 件）'); return; }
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
    if (upgrades.length !== UPGRADE_IDS.length) add('upgrades', null, null, '强化表必须恰好 ' + UPGRADE_IDS.length + ' 条，当前 ' + upgrades.length + ' 条');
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

      UPGRADE_PAIRS.forEach(function (p) { checkBinding('upgrades', i, p, raw, label); });
      if (isBlank(raw.tag)) add('upgrades', i, 'tag', label + '：tag 不能为空');

      var maxLevel = toInt(raw.maxLevel);
      var baseCost = toInt(raw.baseCost);
      var costScale = toNumber(raw.costScale);
      var step = toNumber(raw.step);
      if (!Number.isInteger(maxLevel) || maxLevel < 1 || maxLevel > 99) add('upgrades', i, 'maxLevel', label + '：最大等级 maxLevel 必须为 1–99 的整数');
      if (!Number.isSafeInteger(baseCost) || baseCost <= 0) add('upgrades', i, 'baseCost', label + '：初始成本 baseCost 必须为正整数');
      if (!isFinite(costScale) || costScale < 1 || costScale > 3) add('upgrades', i, 'costScale', label + '：成本倍率 costScale 必须在 1–3 之间');
      if (!isFinite(step) || step <= 0 || step > 1) add('upgrades', i, 'step', label + '：每级数值 step 必须大于 0 且不超过 1');
    });
    UPGRADE_IDS.forEach(function (id) {
      if (!Object.prototype.hasOwnProperty.call(seenUpgradeIds, id)) add('upgrades', null, 'id', '强化表缺少 id：' + id + '（六项不可新增或删除）');
    });

    // ---------- 道具表 ----------
    if (consumables.length !== CONSUMABLE_IDS.length) add('consumables', null, null, '道具表必须恰好 ' + CONSUMABLE_IDS.length + ' 条，当前 ' + consumables.length + ' 条');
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

      CONSUMABLE_PAIRS.forEach(function (p) { checkBinding('consumables', i, p, raw, label); });
      if (isBlank(raw.tag)) add('consumables', i, 'tag', label + '：tag 不能为空');
      var baseCost = toInt(raw.baseCost);
      if (!Number.isSafeInteger(baseCost) || baseCost <= 0) add('consumables', i, 'baseCost', label + '：基础成本 baseCost 必须为正整数');
    });
    CONSUMABLE_IDS.forEach(function (id) {
      if (!Object.prototype.hasOwnProperty.call(seenConsumableIds, id)) add('consumables', null, 'id', '道具表缺少 id：' + id + '（两项不可新增或删除）');
    });

    return { ok: errors.length === 0, errors: errors, bad: bad };
  }

  // ===================== 相对 Git HEAD 的逐格 diff =====================

  function baselineLocMap(baselineLoc) {
    // baseline localization 可能是旧 zh 键结构（无 key）或新结构；统一成 key/zh/en。
    var entries = [];
    if (baselineLoc) {
      var raw = Array.isArray(baselineLoc.entries) ? baselineLoc.entries : (Array.isArray(baselineLoc) ? baselineLoc : []);
      raw.forEach(function (e) {
        if (!e || typeof e !== 'object') return;
        var zh = text(e.zh);
        var key = Object.prototype.hasOwnProperty.call(e, 'key') ? text(e.key) : zh;
        entries.push({ key: key, zh: zh, en: text(e.en) });
      });
    }
    var maps = buildLocMaps(entries);
    return maps;
  }

  function emptyDiff(available) {
    return { available: !!available, count: 0, items: [], marks: { items: {}, upgrades: {}, consumables: {}, localization: {} }, addedRowKeys: [], deletedKeys: [] };
  }

  function computeDiff(state, git) {
    var baseline = git && git.available && git.baseline ? git.baseline : null;
    if (!baseline) return emptyDiff(false);
    var result = emptyDiff(true);
    var bMaps = baselineLocMap(baseline.localization);
    var bCat = (baseline.catalog && Array.isArray(baseline.catalog.items)) ? baseline.catalog.items : [];
    var bCfg = baseline.config || {};
    var bUps = Array.isArray(bCfg.upgrades) ? bCfg.upgrades : [];
    var bCons = Array.isArray(bCfg.consumables) ? bCfg.consumables : [];
    var cMaps = buildLocMaps(state.loc);

    function addItem(item) {
      item.id = 'diff-' + result.items.length;
      result.items.push(item);
      if (item.table !== 'localization' && item.index !== null && item.index !== undefined && item.field) {
        if (!result.marks[item.table][item.index]) result.marks[item.table][item.index] = {};
        result.marks[item.table][item.index][item.field] = true;
      }
    }
    function s(v) { return v === null || v === undefined ? '' : String(v); }

    // ----- 三张表：按行索引对比字段值 -----
    var tableDefs = [
      { table: 'items', current: state.items, baseline: bCat, pairs: ITEM_PAIRS },
      { table: 'upgrades', current: state.upgrades, baseline: bUps, pairs: UPGRADE_PAIRS },
      { table: 'consumables', current: state.consumables, baseline: bCons, pairs: CONSUMABLE_PAIRS }
    ];
    tableDefs.forEach(function (def) {
      var table = def.table;
      var cur = def.current || [];
      var old = def.baseline || [];
      var max = Math.max(cur.length, old.length);
      for (var i = 0; i < max; i++) {
        var curRow = cur[i] || null;
        var oldRow = old[i] || null;
        var rowId = curRow ? text(curRow.id) : (oldRow ? text(oldRow.id) : '');
        var rowZh = '';
        var oldEntry = { zh: '', en: '' };
        var curEntry = { zh: '', en: '' };
        if (curRow) {
          var cm = buildRowTexts(state, cMaps, def.pairs, curRow);
          curEntry = cm;
          rowZh = cm.primaryZh;
        }
        if (oldRow) oldEntry = baselineRowTexts(oldRow, bMaps, def.pairs);
        var rowLabel = rowId + (rowZh ? ' · ' + rowZh : '');
        if (!rowZh && oldEntry.primaryZh) rowLabel = rowId + ' · ' + oldEntry.primaryZh;
        DIFF_FIELDS[table].forEach(function (df) {
          var field = df.field;
          var oldVal;
          var newVal;
          if (field === 'name' || field === 'category' || field === 'desc') {
            oldVal = oldRow ? text(oldRow[field]) : '';
            newVal = curRow ? curEntry.zhFor(field) : '';
          } else if (field === 'nameEn' || field === 'categoryEn' || field === 'descEn') {
            oldVal = oldRow ? oldEntry.enFor(field) : '';
            newVal = curRow ? curEntry.enFor(field) : '';
          } else {
            oldVal = oldRow ? s(oldRow[field]) : '';
            newVal = curRow ? s(curRow[field]) : '';
          }
          if (oldVal !== newVal) {
            var kind = !oldRow ? 'added' : (!curRow ? 'deleted' : 'changed');
            addItem({
              table: table, index: curRow ? i : null, field: field, kind: kind,
              tableLabel: TABLE_LABELS[table], rowLabel: rowLabel, fieldLabel: df.label,
              oldValue: oldRow ? oldVal : null, newValue: curRow ? newVal : null
            });
          }
        });
      }
    });

    // ----- 本地化表：按 key 对比 zh / en；新增整行高亮；删除行列出 -----
    var bLoc = [];
    if (baseline.localization) {
      var traw = Array.isArray(baseline.localization.entries) ? baseline.localization.entries : (Array.isArray(baseline.localization) ? baseline.localization : []);
      traw.forEach(function (e) {
        if (!e || typeof e !== 'object') return;
        var zh = text(e.zh);
        bLoc.push({ key: Object.prototype.hasOwnProperty.call(e, 'key') ? text(e.key) : zh, zh: zh, en: text(e.en) });
      });
    }
    var bByKey = {};
    bLoc.forEach(function (e) { if (!Object.prototype.hasOwnProperty.call(bByKey, e.key)) bByKey[e.key] = e; });
    var curKeys = {};
    state.loc.forEach(function (e, i) {
      var key = text(e.key);
      curKeys[key] = true;
      var base = Object.prototype.hasOwnProperty.call(bByKey, key) ? bByKey[key] : null;
      if (!base) {
        // 新增本地化行：整行高亮 + 逐字段 diff（空值不生成条目，行仍高亮）
        result.marks.localization[i] = { zh: true, en: true };
        result.addedRowKeys.push(key);
        if (text(e.zh) !== '') {
          addItem({ table: 'localization', index: i, field: 'zh', kind: 'added', tableLabel: LOCALIZATION_LABEL, rowLabel: 'key=' + key, fieldLabel: '中文文本 zh', oldValue: null, newValue: text(e.zh) });
        }
        if (text(e.en) !== '') {
          addItem({ table: 'localization', index: i, field: 'en', kind: 'added', tableLabel: LOCALIZATION_LABEL, rowLabel: 'key=' + key, fieldLabel: 'English en', oldValue: null, newValue: text(e.en) });
        }
        return;
      }
      if (base.zh !== text(e.zh)) {
        addItem({ table: 'localization', index: i, field: 'zh', kind: 'changed', tableLabel: LOCALIZATION_LABEL, rowLabel: 'key=' + key, fieldLabel: '中文文本 zh', oldValue: base.zh, newValue: text(e.zh) });
      }
      if (base.en !== text(e.en)) {
        addItem({ table: 'localization', index: i, field: 'en', kind: 'changed', tableLabel: LOCALIZATION_LABEL, rowLabel: 'key=' + key, fieldLabel: 'English en', oldValue: base.en, newValue: text(e.en) });
      }
    });
    bLoc.forEach(function (e) {
      if (curKeys[e.key]) return;
      result.deletedKeys.push(e.key);
      addItem({ table: 'localization', index: null, field: 'zh', kind: 'deleted', tableLabel: LOCALIZATION_LABEL, rowLabel: 'key=' + e.key, fieldLabel: '中文文本 zh', oldValue: e.zh, newValue: null });
      addItem({ table: 'localization', index: null, field: 'en', kind: 'deleted', tableLabel: LOCALIZATION_LABEL, rowLabel: 'key=' + e.key, fieldLabel: 'English en', oldValue: e.en, newValue: null });
    });

    result.count = result.items.length;
    return result;
  }

  // 供 computeDiff 使用：当前行各文本字段的 zh/en 与（若绑定缺失）空值。
  function buildRowTexts(state, maps, pairs, row) {
    var byField = {};
    var primaryZh = '';
    pairs.forEach(function (p, idx) {
      var e = maps.byKey[row[p.keyField]];
      var zh = e ? text(e.zh) : '';
      var en = e ? text(e.en) : '';
      byField[p.zhField] = zh;
      byField[p.enField] = en;
      if (idx === 0) primaryZh = zh;
    });
    return {
      primaryZh: primaryZh,
      zhFor: function (field) { return byField[field] !== undefined ? byField[field] : ''; },
      enFor: function (field) { return byField[field] !== undefined ? byField[field] : ''; }
    };
  }

  function baselineRowTexts(row, maps, pairs) {
    var byField = {};
    var primaryZh = '';
    pairs.forEach(function (p, idx) {
      var zh = text(row[p.zhField]);
      var entry = maps.byZh[zh] || null;
      var en = entry ? text(entry.en) : '';
      byField[p.zhField] = zh;
      byField[p.enField] = en;
      if (idx === 0) primaryZh = zh;
    });
    return {
      primaryZh: primaryZh,
      zhFor: function (field) { return byField[field] !== undefined ? byField[field] : ''; },
      enFor: function (field) { return byField[field] !== undefined ? byField[field] : ''; }
    };
  }

  // ===================== 每级效果提示 =====================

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

  return {
    SCHEMA_VERSION: SCHEMA_VERSION,
    ITEM_COUNT: ITEM_COUNT,
    RARITIES: RARITIES,
    ITEM_FIELDS: ITEM_FIELDS,
    ITEM_PAIRS: ITEM_PAIRS,
    UPGRADE_IDS: UPGRADE_IDS,
    CONSUMABLE_IDS: CONSUMABLE_IDS,
    UPGRADE_FIELDS: UPGRADE_FIELDS,
    CONSUMABLE_FIELDS: CONSUMABLE_FIELDS,
    UPGRADE_PAIRS: UPGRADE_PAIRS,
    CONSUMABLE_PAIRS: CONSUMABLE_PAIRS,
    EN_PAIRS_BY_TABLE: EN_PAIRS_BY_TABLE,
    TABLES: TABLES,
    TABLE_LABELS: TABLE_LABELS,
    UPGRADE_EFFECTS: UPGRADE_EFFECTS,
    DIFF_FIELDS: DIFF_FIELDS,
    DEFAULT_GLYPH_MAP: DEFAULT_GLYPH_MAP,
    text: text,
    isBlank: isBlank,
    toNumber: toNumber,
    toInt: toInt,
    nf: nf,
    normalizeLocEntry: normalizeLocEntry,
    normalizeLocEntries: normalizeLocEntries,
    normalizeGlyphMap: normalizeGlyphMap,
    normalizeMemory: normalizeMemory,
    buildLocMaps: buildLocMaps,
    findLocIndexByKey: findLocIndexByKey,
    getEntryByKey: getEntryByKey,
    getZhForKey: getZhForKey,
    getEnForKey: getEnForKey,
    getZh: getZh,
    getEn: getEn,
    locUsage: locUsage,
    locRefs: locRefs,
    locStats: locStats,
    isBuiltinKey: isBuiltinKey,
    isZhUsedByTables: isZhUsedByTables,
    hydrateWorkspace: hydrateWorkspace,
    hydrateRaw: hydrateRaw,
    buildPayload: buildPayload,
    stateSnapshot: stateSnapshot,
    setTableZh: setTableZh,
    setTableEn: setTableEn,
    setLocZh: setLocZh,
    setLocEn: setLocEn,
    addLocEntry: addLocEntry,
    canDeleteLocEntry: canDeleteLocEntry,
    deleteLocEntry: deleteLocEntry,
    buildMemoryMap: buildMemoryMap,
    syncEnFromMemory: syncEnFromMemory,
    glyphIndex: glyphIndex,
    glyphInfo: glyphInfo,
    validateWorkspace: validateWorkspace,
    computeDiff: computeDiff,
    serializeCatalog: serializeCatalog,
    serializeConfig: serializeConfig,
    serializeLocalization: serializeLocalization,
    canonicalItemFromState: canonicalItemFromState,
    canonicalUpgradeFromState: canonicalUpgradeFromState,
    canonicalConsumableFromState: canonicalConsumableFromState,
    effectHint: effectHint
  };
});
