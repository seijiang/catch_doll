// 巨型娃娃屋 · 配表工坊 · 纯逻辑核心（v0.2.15；浏览器与 Node 共用；零第三方依赖，不发网络请求）
// v0.2.12：categories 表 / items.categoryId 引用与派生 category / diff / 部分提交 / 类别表与 categoryId 单格回退。
// v0.2.13：resolveEnTarget / syncEnFromMemory 支持 categories.en（key=cat:<id>，只写 row.en 不写 loc）。
// v0.2.15：settings 全局配置 expectedAmount（预期金额，单位亿，1–1000000 正整数）读默认 1 / 写回 int；diff / 分组 / 部分提交 / 回退。
// 数据模型：
//   localization.json = { entries: [{ key, zh, en }] } —— key 稳定；zh 可编辑；en 可编辑。
//   物品 / 强化 / 道具表不存文本，只用 *Key 绑定到 localization 条目；catalog.json / game-config.json 写盘时中文取绑定 zh。
//   绑定关系不写入 catalog/game-config：加载时按「表内中文 == localization.zh」匹配回 key（服务端完成）。
//   game-config.json = { rarities: 4 行, upgrades: 6 行, consumables: 2 行 }；accent/sub 只存在星级表，物品的 accent/sub 由星级表派生。
//   基础概率：P(r)=baseWeight/ΣbaseWeight；P(item|r)=(同星最高价/本物品价)^指数 / Σ 同星权重。
// 负责：校验、编辑辅助、翻译记忆同步、payload、统一序列化、相对 HEAD 的逐格 diff。
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.ConfigCore = factory();
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var SCHEMA_VERSION = 2;
  var ITEM_COUNT = 48; // 初始物品数（1–200 条合法；任意物品都可删除）
  var ITEM_MIN = 1;
  var ITEM_MAX = 200;
  var RARITIES = [3, 4, 5, 6];
  var ITEM_FIELDS = ['id', 'rarity', 'name', 'category', 'basePrice', 'price_unchanged', 'desc', 'glyph', 'accent', 'sub'];
  var ICON_PREFIX = 'data:image/png;base64,';
  var MAX_ICON_BYTES = 512 * 1024;
  var RARITY_FIELDS = ['rarity', 'accent', 'sub', 'baseWeight', 'priceWeightExponent'];
  // 旧 schema（无 rarities）加载时的默认星级表；与真实 game-config.json 默认值一致。
  var DEFAULT_RARITIES = [
    { rarity: 3, accent: '#6FA8A0', sub: '#3F6F68', baseWeight: 64, priceWeightExponent: 0.5 },
    { rarity: 4, accent: '#9A82B8', sub: '#5E4A78', baseWeight: 25, priceWeightExponent: 0.5 },
    { rarity: 5, accent: '#D8B25C', sub: '#8A6A2E', baseWeight: 9, priceWeightExponent: 0.5 },
    { rarity: 6, accent: '#C24C58', sub: '#7E2A34', baseWeight: 2, priceWeightExponent: 0.5 }
  ];
  var UPGRADE_IDS = ['clawSize', 'valueMult', 'clawGrip', 'luck', 'clawSpeed', 'critSell'];
  var CONSUMABLE_IDS = ['fever_charm', 'gold_bless'];
  var UPGRADE_FIELDS = ['id', 'name', 'tag', 'desc', 'maxLevel', 'baseCost', 'costScale', 'step'];
  var CONSUMABLE_FIELDS = ['id', 'name', 'tag', 'desc', 'baseCost'];

  // 表内文本字段 ↔ 绑定 key 字段 ↔ 英文列（DOM 字段名）
  var ITEM_PAIRS = [
    { keyField: 'nameKey', zhField: 'name', enField: 'nameEn', zhLabel: '中文名', enLabel: 'English name', zhRequired: '中文名不能为空' },
    { keyField: 'descKey', zhField: 'desc', enField: 'descEn', zhLabel: '中文描述', enLabel: 'English description', zhRequired: '中文描述不能为空' }
  ];
  var UPGRADE_PAIRS = [
    { keyField: 'nameKey', zhField: 'name', enField: 'nameEn', zhLabel: '中文名', enLabel: 'English name', zhRequired: '中文名不能为空' },
    { keyField: 'descKey', zhField: 'desc', enField: 'descEn', zhLabel: '中文描述', enLabel: 'English description', zhRequired: '中文描述不能为空' }
  ];
  var CONSUMABLE_PAIRS = UPGRADE_PAIRS;
  var EN_PAIRS_BY_TABLE = { items: ITEM_PAIRS, upgrades: UPGRADE_PAIRS, consumables: CONSUMABLE_PAIRS };
  var TABLES = ['items', 'upgrades', 'consumables'];
  var TABLE_LABELS = { items: '物品表', categories: '类别表', upgrades: '强化表', consumables: '道具表', rarities: '星级表', settings: '全局配置', localization: '本地化表' };
  var LOCALIZATION_LABEL = '本地化表';
  // 提交用的逻辑表分组（侧栏与提交弹窗共用）：绑定 loc 变更归 owning 表；本地化文本只含未绑定通用词条。
  var LOGICAL_TABLES = [
    { id: 'items', label: '物品表', tab: 'items', note: 'items 字段 + icon + 被 items 引用的本地化变更' },
    { id: 'categories', label: '类别表', tab: 'categories', note: '类别表是类别本地化的唯一入口（zh / en）；物品表按 categoryId 下拉引用，改类别 zh 的派生同步归类别表，不重复计入物品表' },
    { id: 'upgrades', label: '强化表', tab: 'upgrades', note: 'upgrades + 其绑定的本地化变更' },
    { id: 'consumables', label: '道具表', tab: 'consumables', note: 'consumables + 其绑定的本地化变更' },
    { id: 'rarities', label: '星级表', tab: 'rarities', note: 'rarities（同步 catalog 同星 accent / sub）' },
    { id: 'settings', label: '全局配置', tab: 'settings', note: '全局配置 expectedAmount（预期金额，单位亿，正整数 1–1000000；目标金额=预期金额×1亿）' },
    { id: 'localization', label: '本地化文本', tab: 'localization', note: '仅未绑定通用词条的新增 / 修改 / 删除' }
  ];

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
      { field: 'id', label: 'id' }, { field: 'rarity', label: '星级 rarity' }, { field: 'name', label: '中文名' },
      { field: 'nameEn', label: 'English name' }, { field: 'categoryId', label: '类别' },
      { field: 'basePrice', label: '固定价值 basePrice' }, { field: 'price_unchanged', label: '价格不变 price_unchanged' },
      { field: 'desc', label: '中文描述' }, { field: 'descEn', label: 'English description' },
      { field: 'glyph', label: 'glyph' }, { field: 'icon', label: '图标 icon' }
    ],
    categories: [
      { field: 'zh', label: '中文名 zh' }, { field: 'en', label: 'English name en' }
    ],
    settings: [
      { field: 'expectedAmount', label: '预期金额（亿）' }
    ],
    rarities: [
      { field: 'rarity', label: 'rarity' }, { field: 'accent', label: '主色 accent' }, { field: 'sub', label: '深色 sub' },
      { field: 'baseWeight', label: '基础权重 baseWeight' }, { field: 'priceWeightExponent', label: '价格权重指数 priceWeightExponent' }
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

  // ===================== 基础类型 =====================

  function text(value) { return value === null || value === undefined ? '' : String(value); }
  function isBlank(value) { return text(value).trim() === ''; }

  // 可选 icon：只允许 data:image/png;base64, + 合法 base64 + PNG 签名 + 解码后 ≤512KB；空串 = 无 icon。
  function validateIconDataUrl(raw) {
    if (raw === null || raw === undefined) return { ok: true, value: '' };
    if (typeof raw !== 'string') return { ok: false, error: 'icon 必须为 data:image/png;base64,... 字符串' };
    var value = raw.trim();
    if (value === '') return { ok: true, value: '' };
    if (value.indexOf(ICON_PREFIX) !== 0) return { ok: false, error: 'icon 必须以 data:image/png;base64, 开头' };
    var b64 = value.slice(ICON_PREFIX.length);
    if (!b64 || !/^[A-Za-z0-9+/]+={0,2}$/.test(b64) || b64.length % 4 !== 0) return { ok: false, error: 'icon 的 base64 内容无效' };
    var padding = b64.slice(-2) === '==' ? 2 : (b64.slice(-1) === '=' ? 1 : 0);
    var bytesLen = (b64.length / 4) * 3 - padding;
    if (bytesLen > MAX_ICON_BYTES) return { ok: false, error: 'icon 解码后超过 512KB' };
    try {
      var head = '';
      if (typeof atob === 'function') head = atob(b64.slice(0, 16));
      else if (typeof Buffer !== 'undefined') head = Buffer.from(b64.slice(0, 16), 'base64').toString('binary');
      if (head.slice(0, 8) !== '\x89PNG\r\n\x1a\n') return { ok: false, error: 'icon 解码后不是合法 PNG（缺少 PNG 签名）' };
    } catch (e) {
      return { ok: false, error: 'icon 的 base64 内容无效' };
    }
    return { ok: true, value: value };
  }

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
  function toBool(value) {
    if (value === true || value === 1) return true;
    if (typeof value === 'string') return value.trim().toLowerCase() === 'true' || value.trim() === '1';
    return false;
  }
  function round6(n) { return Math.round(n * 1e6) / 1e6; }
  function trimNum(n) { return isFinite(n) ? String(round6(n)) : '—'; }
  function nf(n) { return String(n === null || n === undefined ? 0 : n).replace(/\B(?=(\d{3})+(?!\d))/g, ','); }

  // ===================== 星级表 / 基础概率 =====================

  function copyRarityForEdit(raw) {
    raw = raw || {};
    return {
      rarity: raw.rarity === null || raw.rarity === undefined ? '' : raw.rarity,
      accent: text(raw.accent),
      sub: text(raw.sub),
      baseWeight: raw.baseWeight === null || raw.baseWeight === undefined ? '' : raw.baseWeight,
      priceWeightExponent: raw.priceWeightExponent === null || raw.priceWeightExponent === undefined ? '' : raw.priceWeightExponent
    };
  }

  function getRarityRow(state, rarity) {
    var r = toInt(rarity);
    var list = (state && Array.isArray(state.rarities)) ? state.rarities : [];
    if (!isFinite(r)) return null;
    for (var i = 0; i < list.length; i++) {
      if (toInt(list[i] && list[i].rarity) === r) return list[i];
    }
    return null;
  }

  // 物品的 accent/sub 不再存物品表：由星级表对应行派生（统一大写）。找不到对应星级行 → 空串。
  function itemColors(state, rarity) {
    var row = getRarityRow(state, rarity);
    if (!row) return { accent: '', sub: '' };
    return { accent: text(row.accent).toUpperCase(), sub: text(row.sub).toUpperCase() };
  }

  function canonicalRarityFromState(row) {
    row = row || {};
    return {
      rarity: toInt(row.rarity),
      accent: text(row.accent).toUpperCase(),
      sub: text(row.sub).toUpperCase(),
      baseWeight: toNumber(row.baseWeight),
      priceWeightExponent: toNumber(row.priceWeightExponent)
    };
  }

  // 基础概率模型（幸运=0、普通形态、未触发保底时）：
  //   P(r) = baseWeight[r] / Σ baseWeight（四行都有效时）
  //   w_i = (同星最高 basePrice / item.basePrice) ^ priceWeightExponent[r]
  //   P(item|r) = w_i / Σ 同星 w_j；P(item) = P(r) × P(item|r)
  // 返回 { rarities: {3:{probability,count,...}}, items: [{probability,conditional,weight,rarity,valid}], totalWeight }。
  // 任一行星级表无效（缺行 / 权重或指数非法）→ 对应概率为 null（显示「—」）。
  function probabilityModel(state) {
    state = state || {};
    var rarities = Array.isArray(state.rarities) ? state.rarities : [];
    var items = Array.isArray(state.items) ? state.items : [];
    var stars = {};
    RARITIES.forEach(function (r) {
      stars[r] = { rarity: r, index: -1, probability: null, count: 0, valid: false, baseWeight: null, exponent: null };
    });
    rarities.forEach(function (raw, i) {
      var r = toInt(raw && raw.rarity);
      if (RARITIES.indexOf(r) < 0) return;
      if (stars[r].index >= 0) return; // 重复行以第一行为准；校验另行报错
      var bw = toNumber(raw.baseWeight);
      var exp = toNumber(raw.priceWeightExponent);
      stars[r].index = i;
      stars[r].baseWeight = bw;
      stars[r].exponent = exp;
      stars[r].valid = isFinite(bw) && bw > 0 && isFinite(exp) && exp >= 0 && exp <= 2;
    });
    var allValid = RARITIES.every(function (r) { return stars[r].valid; });
    var total = 0;
    if (allValid) RARITIES.forEach(function (r) { total += stars[r].baseWeight; });
    if (allValid && total > 0) {
      RARITIES.forEach(function (r) { stars[r].probability = stars[r].baseWeight / total; });
    } else {
      allValid = false;
    }
    items.forEach(function (it) {
      var r = toInt(it && it.rarity);
      if (stars[r]) stars[r].count++;
    });
    var outItems = items.map(function (it) {
      return { probability: null, conditional: null, weight: null, rarity: toInt(it && it.rarity), valid: false };
    });
    RARITIES.forEach(function (r) {
      var indexes = [];
      var maxPrice = 0;
      var pricesValid = true;
      items.forEach(function (it, i) {
        if (toInt(it && it.rarity) !== r) return;
        indexes.push(i);
        var p = toInt(it.basePrice);
        if (!Number.isSafeInteger(p) || p <= 0) pricesValid = false;
        else if (p > maxPrice) maxPrice = p;
      });
      var star = stars[r];
      if (!indexes.length || !star.valid || !pricesValid || maxPrice <= 0) return;
      var weights = [];
      var sum = 0;
      indexes.forEach(function (i) {
        var price = toInt(items[i].basePrice);
        var w = Math.pow(maxPrice / price, star.exponent);
        weights.push(w);
        sum += w;
      });
      if (!(sum > 0) || !isFinite(sum)) return;
      indexes.forEach(function (i, k) {
        var w = weights[k];
        if (!isFinite(w)) return;
        var cond = w / sum;
        outItems[i].weight = w;
        outItems[i].conditional = cond;
        outItems[i].probability = star.probability === null ? null : star.probability * cond;
        outItems[i].valid = outItems[i].probability !== null && isFinite(outItems[i].probability);
      });
    });
    return { rarities: stars, totalWeight: allValid ? total : null, items: outItems };
  }

  // 百分比显示：3 位小数；非法/缺数据 → 「—」。
  function formatProbability(p) {
    if (p === null || p === undefined || !isFinite(p)) return '—';
    return (p * 100).toFixed(3) + '%';
  }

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

  // ===================== 类别表（v0.2.12） =====================

  function getCategoryById(state, id) {
    var k = text(id);
    var list = (state && Array.isArray(state.categories)) ? state.categories : [];
    for (var i = 0; i < list.length; i++) if (text(list[i] && list[i].id) === k) return list[i];
    return null;
  }
  function getCategoryIndex(state, id) {
    var k = text(id);
    var list = (state && Array.isArray(state.categories)) ? state.categories : [];
    for (var i = 0; i < list.length; i++) if (text(list[i] && list[i].id) === k) return i;
    return -1;
  }
  function getCategoryZhForId(state, id) {
    var c = getCategoryById(state, id);
    return c ? text(c.zh) : '';
  }
  function categoryUsage(state) {
    var usage = {};
    ((state && state.items) || []).forEach(function (it) {
      var id = text(it && it.categoryId);
      if (id !== '') usage[id] = (usage[id] || 0) + 1;
    });
    return usage;
  }
  function nextCategoryId(state) {
    var used = {};
    ((state && state.categories) || []).forEach(function (c) { used[text(c && c.id)] = true; });
    for (var n = 1; n < 100000; n++) {
      var id = 'cat_' + ('000' + n).slice(-3);
      if (!used[id]) return id;
    }
    return '';
  }
  function nextCategoryNumber(state) {
    var usedZh = {}, usedEn = {};
    ((state && state.categories) || []).forEach(function (c) { usedZh[text(c && c.zh)] = true; usedEn[text(c && c.en)] = true; });
    for (var n = 1; n < 100000; n++) {
      if (!usedZh['新类别 ' + n] && !usedEn['New Category ' + n]) return n;
    }
    return 1;
  }
  // 新增类别：自动 cat_NNN（最小未用）+ 唯一默认 zh/en；返回新行 index（失败 -1）。
  function addCategory(state) {
    if (!state) return -1;
    if (!Array.isArray(state.categories)) state.categories = [];
    var id = nextCategoryId(state);
    if (!id) return -1;
    var n = nextCategoryNumber(state);
    state.categories.push({ id: id, zh: '新类别 ' + n, en: 'New Category ' + n });
    return state.categories.length - 1;
  }
  function categoryUsageCount(state, id) {
    var k = text(id);
    return ((state && state.items) || []).filter(function (it) { return text(it && it.categoryId) === k; }).length;
  }
  function canDeleteCategory(state, index) {
    var c = state && state.categories ? state.categories[index] : null;
    if (!c) return false;
    return categoryUsageCount(state, c.id) === 0;
  }
  function deleteCategory(state, index) {
    var c = state && state.categories ? state.categories[index] : null;
    if (!c) return false;
    if (categoryUsageCount(state, c.id) > 0) return false;
    state.categories.splice(index, 1);
    return true;
  }

  // ===================== 规范化（写盘格式） =====================

  function canonicalItemFromState(state, row) {
    var colors = itemColors(state, row.rarity);
    var out = {
      id: text(row.id),
      rarity: toInt(row.rarity),
      name: getZhForKey(state, row.nameKey),
      category: getCategoryZhForId(state, row.categoryId),
      basePrice: toInt(row.basePrice),
      price_unchanged: toBool(row.price_unchanged),
      desc: getZhForKey(state, row.descKey),
      glyph: text(row.glyph),
      accent: colors.accent,
      sub: colors.sub
    };
    if (text(row.icon) !== '') out.icon = text(row.icon);
    return out;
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
  function expectedAmountValue(state) {
    if (!state || !Array.isArray(state.settings) || !state.settings[0]) return 1;
    return state.settings[0].expectedAmount === undefined ? 1 : state.settings[0].expectedAmount;
  }
  function expectedAmountInt(state) {
    var v = toInt(expectedAmountValue(state));
    return v === null ? 1 : v;
  }
  function serializeConfig(state) {
    var obj = {
      expectedAmount: toInt(expectedAmountValue(state)),
      categories: (state.categories || []).map(function (r) { return { id: text(r.id), zh: text(r.zh), en: text(r.en) }; }),
      rarities: (state.rarities || []).map(canonicalRarityFromState),
      upgrades: state.upgrades.map(function (r) { return canonicalUpgradeFromState(state, r); }),
      consumables: state.consumables.map(function (r) { return canonicalConsumableFromState(state, r); })
    };
    // 服务端用 Python float 写 baseWeight / priceWeightExponent（64 → 64.0）；Core 序列化也要逐字一致（无修改回存幂等）。
    return JSON.stringify(obj, null, 2)
      .replace(/("(?:baseWeight|priceWeightExponent)": )(-?\d+)([,\n])/g, '$1$2.0$3') + '\n';
  }
  function serializeLocalization(state) {
    return JSON.stringify({ entries: state.loc.map(function (e) { return { key: text(e.key), zh: text(e.zh), en: text(e.en) }; }) }, null, 2) + '\n';
  }

  // ===================== 工作区状态 =====================

  function copyItemForEdit(raw, byKey, byZh, catByZh) {
    raw = raw || {};
    function bind(keyField, zhField) {
      var k = raw[keyField];
      if (typeof k === 'string' && Object.prototype.hasOwnProperty.call(byKey, k)) return k;
      var zh = text(raw[zhField]);
      if (zh !== '' && Object.prototype.hasOwnProperty.call(byZh, zh)) return text(byZh[zh].key);
      return null;
    }
    var catId = text(raw.categoryId);
    if (catId === '' || !catByZh || !Object.prototype.hasOwnProperty.call(catByZh, text(raw.category))) {
      if (catByZh && Object.prototype.hasOwnProperty.call(catByZh, text(raw.category))) catId = text(catByZh[text(raw.category)]);
    }
    return {
      id: text(raw.id),
      rarity: raw.rarity === null || raw.rarity === undefined ? '' : raw.rarity,
      categoryId: catId,
      basePrice: raw.basePrice === null || raw.basePrice === undefined ? '' : raw.basePrice,
      price_unchanged: toBool(raw.price_unchanged),
      glyph: text(raw.glyph),
      icon: text(raw.icon),
      nameKey: bind('nameKey', 'name'),
      descKey: bind('descKey', 'desc')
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
    var categories = (Array.isArray(config.categories) ? config.categories : []).map(function (raw) {
      raw = raw || {};
      return { id: text(raw.id), zh: text(raw.zh), en: text(raw.en) };
    });
    var catByZh = {};
    categories.forEach(function (c) { if (c.zh !== '' && !Object.prototype.hasOwnProperty.call(catByZh, c.zh)) catByZh[c.zh] = c.id; });
    var items = (Array.isArray(catalog.items) ? catalog.items : []).map(function (raw) { return copyItemForEdit(raw, byKey, byZh, catByZh); });
    var rarities;
    if (config.rarities === undefined || config.rarities === null) {
      rarities = DEFAULT_RARITIES.map(copyRarityForEdit); // 旧 schema（无 rarities）→ 默认 4 行
    } else if (Array.isArray(config.rarities)) {
      rarities = config.rarities.map(copyRarityForEdit);
    } else {
      rarities = [];
    }
    var upgrades = (Array.isArray(config.upgrades) ? config.upgrades : []).map(function (raw) { return copyUpgradeForEdit(raw, byKey, byZh); });
    var consumables = (Array.isArray(config.consumables) ? config.consumables : []).map(function (raw) { return copyConsumableForEdit(raw, byKey, byZh); });
    var settings = [{ expectedAmount: config.expectedAmount === undefined ? 1 : config.expectedAmount }];
    var meta = resp.meta || {};
    var builtinKeys = Array.isArray(meta.builtinKeys) ? meta.builtinKeys.map(text) : [];
    return {
      items: items,
      categories: categories,
      rarities: rarities,
      upgrades: upgrades,
      consumables: consumables,
      settings: settings,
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
      meta: { builtinKeys: builtinKeys || [] },
      glyphMap: glyphMap, translationMemory: translationMemory || []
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
          var colors = itemColors(state, row.rarity);
          var item = {
            id: text(row.id), rarity: toInt(row.rarity), name: zh(row.nameKey), categoryId: text(row.categoryId), category: getCategoryZhForId(state, row.categoryId),
            basePrice: toInt(row.basePrice), price_unchanged: toBool(row.price_unchanged), desc: zh(row.descKey), glyph: text(row.glyph),
            accent: colors.accent, sub: colors.sub,
            nameKey: row.nameKey, descKey: row.descKey,
            nameEn: en(row.nameKey), descEn: en(row.descKey)
          };
          if (text(row.icon) !== '') item.icon = text(row.icon);
          return item;
        })
      },
      config: {
        expectedAmount: toInt(expectedAmountValue(state)),
        categories: (state.categories || []).map(function (row) { return { id: text(row.id), zh: text(row.zh), en: text(row.en) }; }),
        rarities: (state.rarities || []).map(canonicalRarityFromState),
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
      catalog: { items: (state.items || []).map(function (r) { return { id: r.id, rarity: r.rarity, categoryId: r.categoryId, basePrice: r.basePrice, price_unchanged: toBool(r.price_unchanged), glyph: r.glyph, icon: text(r.icon), nameKey: r.nameKey, descKey: r.descKey }; }) },
      config: {
        settings: (state.settings || []).map(function (r) { return { expectedAmount: r.expectedAmount }; }),
        categories: (state.categories || []).map(function (r) { return { id: r.id, zh: r.zh, en: r.en }; }),
        rarities: (state.rarities || []).map(function (r) { return { rarity: r.rarity, accent: r.accent, sub: r.sub, baseWeight: r.baseWeight, priceWeightExponent: r.priceWeightExponent }; }),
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
  function setCategoryZh(state, index, value) {
    if (!state.categories || !state.categories[index]) return false;
    state.categories[index].zh = text(value);
    return true;
  }
  function setCategoryEn(state, index, value) {
    if (!state.categories || !state.categories[index]) return false;
    state.categories[index].en = text(value);
    return true;
  }
  function setItemCategoryId(state, index, categoryId) {
    if (!state.items || !state.items[index]) return false;
    state.items[index].categoryId = text(categoryId);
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

  // 任意物品都可删除（原 48 件与新增物品一致）；删除时只清理该行独占的绑定本地化词条。
  function canDeleteItem(state, index) {
    return !!(state && state.items && state.items[index]);
  }

  // 下一个自动 id：3★ → i313、i314…（4★ → i413…；跳过已用 id）。原 i301–i312 等 id 与新增物品同等可删。
  function nextItemId(state, rarity) {
    var used = {};
    (state.items || []).forEach(function (it) { used[text(it && it.id).trim()] = true; });
    var r = RARITIES.indexOf(toInt(rarity)) >= 0 ? toInt(rarity) : 3;
    for (var n = 13; n < 10000; n++) {
      var id = 'i' + r + (n < 10 ? '0' + n : String(n));
      if (!used[id]) return id;
    }
    return null;
  }

  // 中文「新物品 N / 新类别 N / 描述占位」全局唯一（按现有 localization.zh 精确查找，不 trim）。
  function nextNewItemNumber(state) {
    var zhSet = {};
    (state.loc || []).forEach(function (e) { zhSet[text(e.zh)] = true; });
    for (var n = 1; n < 100000; n++) {
      if (!zhSet['新物品 ' + n] && !zhSet['新类别 ' + n] && !zhSet['新物品 ' + n + ' 的占位描述。']) return n;
    }
    return 1;
  }

  // 新行 glyph 唯一占位名：custom_icon_1、custom_icon_2…（避开所有现有物品 glyph 与图集键）。
  // glyph 不是文件名：它只是图集键 / 唯一占位名；icon 是 catalog.json 里的内嵌 data URL，不落单独文件。
  function nextPlaceholderGlyph(state) {
    var used = {};
    (state && Array.isArray(state.items) ? state.items : []).forEach(function (it) { used[text(it && it.glyph)] = true; });
    var atlas = (state && state.glyphMap && Array.isArray(state.glyphMap.glyphs)) ? state.glyphMap.glyphs : DEFAULT_GLYPH_MAP.glyphs;
    atlas.forEach(function (g) { used[text(g)] = true; });
    for (var n = 1; n < 100000; n++) {
      var cand = 'custom_icon_' + n;
      if (!used[cand]) return cand;
    }
    return 'custom_icon_1';
  }

  // 新增一件物品：默认 3★、id 唯一（i313、i314…）、basePrice=当前 3★ 最大值+1、glyph=唯一占位名 custom_icon_N；
  // 同时追加 2 条绑定的自定义本地化词条（名称 / 描述，key 为 custom_N）；类别直接引用类别表 categoryId（默认第一类）。
  // insertIndex 可省略（= 追加到末尾）；传入 0..length 时插入到该位置（右键「插入下一行」= index+1）。
  // 返回新物品在 state.items 中的索引；达到 200 条上限时返回 -1。
  function addItem(state, insertIndex) {
    if (!state) return -1;
    if (!Array.isArray(state.items)) state.items = [];
    if (!Array.isArray(state.loc)) state.loc = [];
    if (state.items.length >= ITEM_MAX) return -1;
    var rarity = 3;
    var maxPrice = 0;
    state.items.forEach(function (it) {
      if (toInt(it && it.rarity) !== rarity) return;
      var p = toInt(it.basePrice);
      if (Number.isSafeInteger(p) && p > maxPrice) maxPrice = p;
    });
    var id = nextItemId(state, rarity);
    if (!id) return -1;
    var n = nextNewItemNumber(state);
    var glyph = nextPlaceholderGlyph(state);
    var nameKey = nextCustomKey(state);
    state.loc.push({ key: nameKey, zh: '新物品 ' + n, en: 'New Item ' + n });
    var descKey = nextCustomKey(state);
    state.loc.push({ key: descKey, zh: '新物品 ' + n + ' 的占位描述。', en: 'Placeholder description for New Item ' + n + '.' });
    var pos = (insertIndex === null || insertIndex === undefined) ? state.items.length : toInt(insertIndex);
    if (isNaN(pos) || pos < 0) pos = state.items.length;
    if (pos > state.items.length) pos = state.items.length;
    state.items.splice(pos, 0, {
      id: id, rarity: rarity, basePrice: maxPrice + 1, price_unchanged: false, glyph: glyph,
      categoryId: (state.categories && state.categories[0] && state.categories[0].id) || '',
      nameKey: nameKey, descKey: descKey
    });
    return pos;
  }

  // 删除任意物品（含原 48 件）；只清理它独占的绑定本地化词条（名称/类别/描述）：
  // 删除后仍被其它表行引用的共享 key（如 潮流手办）保留；通用内置 key 也保留。返回是否删除了物品。
  function deleteItem(state, index) {
    if (!canDeleteItem(state, index)) return false;
    var row = state.items[index];
    var keys = [row.nameKey, row.descKey];
    state.items.splice(index, 1);
    var usage = locUsage(state);
    var remove = [];
    keys.forEach(function (raw) {
      if (raw === null || raw === undefined) return;
      var k = text(raw);
      if (k === '') return;
      if (isBuiltinKey(state, k)) return; // 通用内置词条不可删（正常物品不会绑定到通用词条）
      if ((usage[k] || 0) > 0) return;
      var li = findLocIndexByKey(state, k);
      if (li >= 0 && remove.indexOf(li) < 0) remove.push(li);
    });
    remove.sort(function (a, b) { return b - a; });
    remove.forEach(function (li) { state.loc.splice(li, 1); });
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
  // v0.2.13：table='categories' 时按类别行 zh 查记忆并直接写 row.en（不读写 state.loc，key 为稳定 cat:<id>）。
  // 返回 {ok, en?, zh?, key?, kind?, source?, id?} 或 {ok:false, reason:'not-found'|'empty-zh'|'bad-target'|'no-entry'}。
  function syncEnFromMemory(state, table, index, field) {
    if (table === 'categories') {
      if (field !== 'en') return { ok: false, reason: 'bad-target' };
      var crow = state && state.categories && state.categories[index];
      if (!crow) return { ok: false, reason: 'no-entry' };
      var cid = text(crow.id);
      var ckey = 'cat:' + cid;
      var czh = text(crow.zh);
      if (czh.trim() === '') return { ok: false, reason: 'empty-zh', key: ckey, kind: 'category', source: 'categories', id: cid, zh: czh };
      var cmem = buildMemoryMap(state.translationMemory);
      if (!Object.prototype.hasOwnProperty.call(cmem, czh) || text(cmem[czh]).trim() === '') {
        return { ok: false, reason: 'not-found', key: ckey, kind: 'category', source: 'categories', id: cid, zh: czh };
      }
      crow.en = text(cmem[czh]);
      return { ok: true, en: crow.en, zh: czh, key: ckey, kind: 'category', source: 'categories', id: cid, entry: crow };
    }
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

  // 解析 English 同步目标的 localization 条目（不修改状态）：按钮 / 右键菜单共用。
  // v0.2.13：类别表的 English 目标直接是 categories[index] 行，不经过 localization 条目。
  function resolveEnTarget(state, table, index, field) {
    if (!state) return { ok: false, reason: 'bad-target' };
    if (table === 'categories') {
      if (field !== 'en') return { ok: false, reason: 'bad-target' };
      var crow = state.categories && state.categories[index];
      if (!crow) return { ok: false, reason: 'no-entry' };
      var cid = text(crow.id);
      return { ok: true, entry: crow, kind: 'category', source: 'categories', table: 'categories', enField: 'en', index: index, id: cid, key: 'cat:' + cid, zh: text(crow.zh) };
    }
    var entry = null;
    if (table === 'localization') {
      if (field !== 'en') return { ok: false, reason: 'bad-target' };
      entry = state.loc && state.loc[index] ? state.loc[index] : null;
    } else {
      var pairs = EN_PAIRS_BY_TABLE[table];
      var row = state[table] && state[table][index];
      if (!pairs || !row) return { ok: false, reason: 'bad-target' };
      var pair = null;
      pairs.forEach(function (p) { if (p.enField === field) pair = p; });
      if (!pair) return { ok: false, reason: 'bad-target' };
      var li = findLocIndexByKey(state, row[pair.keyField]);
      entry = li >= 0 ? state.loc[li] : null;
    }
    if (!entry) return { ok: false, reason: 'no-entry' };
    return { ok: true, entry: entry, key: text(entry.key), zh: text(entry.zh) };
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

  function makeEmptyBad() { return { items: {}, categories: {}, rarities: {}, upgrades: {}, consumables: {}, settings: {}, localization: {} }; }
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
    var categories = Array.isArray(state.categories) ? state.categories : [];
    var rarities = Array.isArray(state.rarities) ? state.rarities : [];
    var upgrades = Array.isArray(state.upgrades) ? state.upgrades : [];
    var consumables = Array.isArray(state.consumables) ? state.consumables : [];
    var settings = Array.isArray(state.settings) ? state.settings : [];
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

    // ---------- 全局配置：恰好 1 行；预期金额 expectedAmount 为正整数（单位亿，1–1000000） ----------
    if (settings.length !== 1) add('settings', null, null, '全局配置必须恰好 1 行，当前 ' + settings.length + ' 行');
    settings.forEach(function (raw, i) {
      raw = raw || {};
      var expected = toInt(raw.expectedAmount);
      if (!Number.isSafeInteger(expected) || expected < 1 || expected > 1000000) {
        add('settings', i, 'expectedAmount', '预期金额 expectedAmount 必须为 1–1000000 的正整数（单位亿；目标金额=预期金额×1亿）');
      }
    });

    // ---------- 星级表（rarity 3/4/5/6 各一行；accent/sub 只在这里校验） ----------
    if (rarities.length !== RARITIES.length) add('rarities', null, null, '星级表必须恰好 ' + RARITIES.length + ' 条，当前 ' + rarities.length + ' 条');
    var seenRarity = {};
    rarities.forEach(function (raw, i) {
      raw = raw || {};
      var r = toInt(raw.rarity);
      var label = '星级表第 ' + (i + 1) + ' 行' + (RARITIES.indexOf(r) >= 0 ? '（' + r + '★）' : '');
      if (RARITIES.indexOf(r) < 0) add('rarities', i, 'rarity', label + '：rarity 必须为 3–6 的整数');
      else if (Object.prototype.hasOwnProperty.call(seenRarity, r)) {
        add('rarities', i, 'rarity', '星级表 rarity 重复：' + r + '（第 ' + (seenRarity[r] + 1) + ' 行与第 ' + (i + 1) + ' 行）');
        markBad(bad, 'rarities', seenRarity[r], 'rarity');
      } else seenRarity[r] = i;
      var accent = text(raw.accent).toUpperCase();
      var sub = text(raw.sub).toUpperCase();
      if (!HEX_COLOR_RE.test(accent)) add('rarities', i, 'accent', label + '：accent 必须为 #RRGGBB 颜色');
      if (!HEX_COLOR_RE.test(sub)) add('rarities', i, 'sub', label + '：sub 必须为 #RRGGBB 颜色');
      var bw = toNumber(raw.baseWeight);
      if (!isFinite(bw) || bw <= 0) add('rarities', i, 'baseWeight', label + '：baseWeight 必须为大于 0 的有限数');
      var exp = toNumber(raw.priceWeightExponent);
      if (!isFinite(exp) || exp < 0 || exp > 2) add('rarities', i, 'priceWeightExponent', label + '：priceWeightExponent 必须为 0–2 之间的有限数');
    });
    RARITIES.forEach(function (r) {
      if (!Object.prototype.hasOwnProperty.call(seenRarity, r)) add('rarities', null, null, '星级表缺少 rarity：' + r + '（必须 3–6 各一行）');
    });

    // ---------- 类别表（类别本地化的唯一入口；id 稳定、zh 唯一） ----------
    if (categories.length < 1) add('categories', null, null, '类别表至少需要 1 条类别，当前 0 条');
    var seenCategoryIds = {}, seenCategoryZh = {};
    var categoryById = {};
    categories.forEach(function (raw, i) {
      raw = raw || {};
      var cid = text(raw.id).trim();
      var czh = text(raw.zh);
      var cen = text(raw.en);
      var clabel = '类别表第 ' + (i + 1) + ' 行' + (cid ? '（' + cid + '）' : '');
      if (!cid) add('categories', i, 'id', clabel + '：id 不能为空');
      else if (Object.prototype.hasOwnProperty.call(seenCategoryIds, cid)) {
        add('categories', i, 'id', '类别表 id 重复：' + cid + '（第 ' + (seenCategoryIds[cid] + 1) + ' 行与第 ' + (i + 1) + ' 行）');
        markBad(bad, 'categories', seenCategoryIds[cid], 'id');
      } else { seenCategoryIds[cid] = i; categoryById[cid] = raw; }
      if (isBlank(czh)) add('categories', i, 'zh', clabel + '：中文名 zh 不能为空');
      else if (Object.prototype.hasOwnProperty.call(seenCategoryZh, czh)) {
        add('categories', i, 'zh', '类别中文重复：' + JSON.stringify(czh) + '（类别表第 ' + (seenCategoryZh[czh] + 1) + ' 行与第 ' + (i + 1) + ' 行）——类别中文 zh 必须唯一');
        markBad(bad, 'categories', seenCategoryZh[czh], 'zh');
      } else seenCategoryZh[czh] = i;
      if (isBlank(cen)) add('categories', i, 'en', clabel + '：English name en 不能为空');
    });

    // ---------- 物品表 ----------
    if (items.length < ITEM_MIN || items.length > ITEM_MAX) add('items', null, null, '物品表必须为 ' + ITEM_MIN + '–' + ITEM_MAX + ' 条，当前 ' + items.length + ' 条');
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
      var catId = text(raw.categoryId);
      if (catId === '' || !Object.prototype.hasOwnProperty.call(categoryById, catId)) add('items', i, 'categoryId', label + '：categoryId 必须引用类别表中的类别' + (catId ? '（找不到 ' + JSON.stringify(catId) + '）' : '（为空）'));

      if (isBlank(raw.glyph)) add('items', i, 'glyph', label + '：glyph 不能为空');
      var iconCheck = validateIconDataUrl(raw.icon);
      if (!iconCheck.ok) add('items', i, 'icon', label + '：' + iconCheck.error);
      var rarity = toInt(raw.rarity);
      var price = toInt(raw.basePrice);
      if (RARITIES.indexOf(rarity) < 0) add('items', i, 'rarity', label + '：星级必须为 3–6 的整数');
      if (!Number.isSafeInteger(price) || price <= 0) add('items', i, 'basePrice', label + '：固定价值 basePrice 必须为正整数');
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
    return { available: !!available, count: 0, items: [], marks: { items: {}, categories: {}, rarities: {}, upgrades: {}, consumables: {}, settings: {}, localization: {} }, addedRowKeys: [], deletedKeys: [] };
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

    // ----- 星级表：按 rarity 值对比；基线旧 schema 无 rarities → 当前 4 行视为新增（default 4 行照常加载） -----
    var curRar = Array.isArray(state.rarities) ? state.rarities : [];
    var bRar = Array.isArray(bCfg.rarities) ? bCfg.rarities : null;
    var bRarByVal = {};
    if (bRar) {
      bRar.forEach(function (row) {
        var rr = toInt(row && row.rarity);
        if (RARITIES.indexOf(rr) >= 0 && !Object.prototype.hasOwnProperty.call(bRarByVal, rr)) bRarByVal[rr] = row;
      });
    }
    function rarityFieldVal(row, field) {
      if (field === 'accent' || field === 'sub') return text(row[field]).toUpperCase();
      return s(row[field]);
    }
    function addRarityDiff(curRow, oldRow, i, field, df) {
      var oldVal = oldRow ? rarityFieldVal(oldRow, field) : '';
      var newVal = curRow ? rarityFieldVal(curRow, field) : '';
      if (oldVal === newVal) return;
      addItem({
        table: 'rarities', index: curRow ? i : null, field: field,
        kind: !oldRow ? 'added' : (!curRow ? 'deleted' : 'changed'),
        tableLabel: TABLE_LABELS.rarities,
        rowLabel: 'rarity=' + s(curRow ? curRow.rarity : oldRow.rarity) + ' · ' + s(curRow ? curRow.rarity : oldRow.rarity) + '★',
        fieldLabel: df.label, oldValue: oldRow ? oldVal : null, newValue: curRow ? newVal : null
      });
    }
    curRar.forEach(function (curRow, i) {
      var r = toInt(curRow && curRow.rarity);
      var oldRow = (bRar && RARITIES.indexOf(r) >= 0) ? (bRarByVal[r] || null) : null;
      DIFF_FIELDS.rarities.forEach(function (df) { addRarityDiff(curRow, oldRow, i, df.field, df); });
    });
    if (bRar) {
      var curRarVals = {};
      curRar.forEach(function (row) { var r = toInt(row && row.rarity); if (RARITIES.indexOf(r) >= 0) curRarVals[r] = true; });
      bRar.forEach(function (oldRow) {
        var r = toInt(oldRow && oldRow.rarity);
        if (RARITIES.indexOf(r) < 0 || curRarVals[r]) return;
        DIFF_FIELDS.rarities.forEach(function (df) { addRarityDiff(null, oldRow, null, df.field, df); });
      });
    }

    // ----- 全局配置：expectedAmount（单位亿，基线缺省默认 1） -----
    var bExpectedRaw = (bCfg.expectedAmount === undefined) ? 1 : bCfg.expectedAmount;
    var cExpectedRaw = expectedAmountValue(state);
    var oldExpInt = toInt(bExpectedRaw);
    var curExpInt = toInt(cExpectedRaw);
    if (oldExpInt !== curExpInt || (curExpInt === null && s(cExpectedRaw) !== s(bExpectedRaw))) {
      addItem({
        table: 'settings', index: 0, field: 'expectedAmount', kind: 'changed',
        tableLabel: TABLE_LABELS.settings, rowLabel: '预期金额', fieldLabel: '预期金额（亿）',
        oldValue: bExpectedRaw, newValue: cExpectedRaw
      });
    }

    // ----- 类别表：基线 categories；item.categoryId 对比用类别 id（显示名由 UI 映射），改类别 zh 只归 categories -----
    var bCatsRaw = Array.isArray(bCfg.categories) ? bCfg.categories : [];
    var bCatIdByZh = {};
    bCatsRaw.forEach(function (c) { if (c && text(c.zh) !== '' && !Object.prototype.hasOwnProperty.call(bCatIdByZh, text(c.zh))) bCatIdByZh[text(c.zh)] = text(c.id); });

    // ----- 表：按稳定 id 对齐后对比字段值（插入 / 删除中间行不会把后续行误报为逐格变更） -----
    var tableDefs = [
      { table: 'items', current: state.items, baseline: bCat, pairs: ITEM_PAIRS },
      { table: 'categories', current: state.categories, baseline: bCatsRaw, pairs: [] },
      { table: 'upgrades', current: state.upgrades, baseline: bUps, pairs: UPGRADE_PAIRS },
      { table: 'consumables', current: state.consumables, baseline: bCons, pairs: CONSUMABLE_PAIRS }
    ];
    tableDefs.forEach(function (def) {
      var table = def.table;
      var cur = def.current || [];
      var old = def.baseline || [];
      var oldById = {};
      old.forEach(function (r, oi) {
        var oid = text(r && r.id).trim();
        if (oid && !Object.prototype.hasOwnProperty.call(oldById, oid)) oldById[oid] = oi;
      });
      var usedOld = {};
      function compareRows(curRow, oldRow, curIndex) {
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
        if (table === 'categories') {
          var cname = curRow ? text(curRow.zh) : text(oldRow && oldRow.zh);
          rowLabel = rowId + (cname ? ' · ' + cname : '');
        }
        DIFF_FIELDS[table].forEach(function (df) {
          var field = df.field;
          var oldVal;
          var newVal;
          if (field === 'categoryId') {
            oldVal = oldRow ? (text(oldRow.categoryId) || bCatIdByZh[text(oldRow.category)] || '') : '';
            newVal = curRow ? text(curRow.categoryId) : '';
          } else if (field === 'name' || field === 'desc') {
            oldVal = oldRow ? text(oldRow[field]) : '';
            newVal = curRow ? curEntry.zhFor(field) : '';
          } else if (field === 'nameEn' || field === 'descEn') {
            oldVal = oldRow ? oldEntry.enFor(field) : '';
            newVal = curRow ? curEntry.enFor(field) : '';
          } else if (field === 'price_unchanged') {
            oldVal = oldRow ? String(toBool(oldRow[field])) : '';
            newVal = curRow ? String(toBool(curRow[field])) : '';
          } else {
            oldVal = oldRow ? s(oldRow[field]) : '';
            newVal = curRow ? s(curRow[field]) : '';
          }
          if (oldVal !== newVal) {
            var kind = !oldRow ? 'added' : (!curRow ? 'deleted' : 'changed');
            addItem({
              table: table, index: curRow ? curIndex : null, field: field, kind: kind,
              tableLabel: TABLE_LABELS[table], rowLabel: rowLabel, fieldLabel: df.label,
              oldValue: oldRow ? oldVal : null, newValue: curRow ? newVal : null
            });
          }
        });
      }
      cur.forEach(function (curRow, i) {
        var cid = text(curRow && curRow.id).trim();
        var oi = null;
        if (cid && Object.prototype.hasOwnProperty.call(oldById, cid) && !usedOld[oldById[cid]]) {
          oi = oldById[cid];
          usedOld[oi] = true;
        }
        compareRows(curRow, oi === null ? null : old[oi], i);
      });
      old.forEach(function (oldRow, oi) {
        if (!usedOld[oi]) compareRows(null, oldRow, null);
      });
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
          addItem({ table: 'localization', index: i, field: 'zh', kind: 'added', tableLabel: LOCALIZATION_LABEL, key: key, rowLabel: 'key=' + key, fieldLabel: '中文文本 zh', oldValue: null, newValue: text(e.zh) });
        }
        if (text(e.en) !== '') {
          addItem({ table: 'localization', index: i, field: 'en', kind: 'added', tableLabel: LOCALIZATION_LABEL, key: key, rowLabel: 'key=' + key, fieldLabel: 'English en', oldValue: null, newValue: text(e.en) });
        }
        return;
      }
      if (base.zh !== text(e.zh)) {
        addItem({ table: 'localization', index: i, field: 'zh', kind: 'changed', tableLabel: LOCALIZATION_LABEL, key: key, rowLabel: 'key=' + key, fieldLabel: '中文文本 zh', oldValue: base.zh, newValue: text(e.zh) });
      }
      if (base.en !== text(e.en)) {
        addItem({ table: 'localization', index: i, field: 'en', kind: 'changed', tableLabel: LOCALIZATION_LABEL, key: key, rowLabel: 'key=' + key, fieldLabel: 'English en', oldValue: base.en, newValue: text(e.en) });
      }
    });
    bLoc.forEach(function (e) {
      if (curKeys[e.key]) return;
      result.deletedKeys.push(e.key);
      addItem({ table: 'localization', index: null, field: 'zh', kind: 'deleted', tableLabel: LOCALIZATION_LABEL, key: e.key, rowLabel: 'key=' + e.key, fieldLabel: '中文文本 zh', oldValue: e.zh, newValue: null });
      addItem({ table: 'localization', index: null, field: 'en', kind: 'deleted', tableLabel: LOCALIZATION_LABEL, key: e.key, rowLabel: 'key=' + e.key, fieldLabel: 'English en', oldValue: e.en, newValue: null });
    });

    result.count = result.items.length;
    return result;
  }

  // ===================== 逻辑表分组（左侧栏汇总 / 提交弹窗） =====================

  function currentLocOwnerTable(state, key) {
    var refs = locRefs(state)[key] || [];
    return refs.length ? refs[0].table : null;
  }

  // 基线条目按 zh 回查 owning 表（删除行 / 绑定词变更时用 HEAD 归属判断）。
  function baselineLocOwnerTable(git, key) {
    var baseline = git && git.available && git.baseline ? git.baseline : null;
    if (!baseline) return null;
    var maps = baselineLocMap(baseline.localization);
    var entry = maps.byKey[key] || null;
    if (!entry) return null;
    var zh = text(entry.zh);
    if (zh === '') return null;
    var items = (baseline.catalog && Array.isArray(baseline.catalog.items)) ? baseline.catalog.items : [];
    for (var i = 0; i < items.length; i++) {
      var it = items[i] || {};
      if (text(it.name) === zh || text(it.desc) === zh) return 'items';
    }
    var cfg = baseline.config || {};
    var ups = Array.isArray(cfg.upgrades) ? cfg.upgrades : [];
    for (var j = 0; j < ups.length; j++) {
      if (text(ups[j] && ups[j].name) === zh || text(ups[j] && ups[j].desc) === zh) return 'upgrades';
    }
    var cons = Array.isArray(cfg.consumables) ? cfg.consumables : [];
    for (var k = 0; k < cons.length; k++) {
      if (text(cons[k] && cons[k].name) === zh || text(cons[k] && cons[k].desc) === zh) return 'consumables';
    }
    return null;
  }

  function groupDiff(state, git, diffArg) {
    var d = diffArg || computeDiff(state, git);
    var groups = LOGICAL_TABLES.map(function (meta) {
      return { id: meta.id, label: meta.label, tab: meta.tab, note: meta.note, count: 0, items: [] };
    });
    var byId = {};
    groups.forEach(function (g) { byId[g.id] = g; });
    (d.items || []).forEach(function (it) {
      var gid = it.table;
      if (it.table === 'localization') {
        var key = it.key;
        if ((key === null || key === undefined) && it.index !== null && it.index !== undefined && state.loc[it.index]) key = state.loc[it.index].key;
        var owner = null;
        if (key !== null && key !== undefined) owner = currentLocOwnerTable(state, key) || baselineLocOwnerTable(git, key);
        gid = owner || 'localization';
      }
      if (!byId[gid]) gid = 'localization';
      byId[gid].items.push(it);
      byId[gid].count += 1;
    });
    return { available: d.available, count: d.count, groups: groups };
  }

  // DT 风格差异网格数据：每逻辑表 → 每个原生字段变更格按行（稳定 id / 行键）聚合。
  // 只取 it.table === 分组 id 的原生 diff；绑定本地化仍归 owning 表提交，但不重复进网格，
  // 仅以 boundCount = group.count - nativeCount 说明「另有 N 个绑定本地化格随表提交」。
  function diffRows(state, git, diffArg) {
    var d = diffArg || computeDiff(state, git);
    var grouped = groupDiff(state, git, d);
    var localOrder = ['zh', 'en'];
    var localLabels = { zh: '中文文本 zh', en: 'English en' };
    function fieldLabelFor(table, field) {
      if (table === 'localization') return localLabels[field] || field;
      var defs = DIFF_FIELDS[table] || [];
      for (var i = 0; i < defs.length; i++) if (defs[i].field === field) return defs[i].label;
      return field;
    }
    var groups = grouped.groups.map(function (g) {
      var nativeItems = g.items.filter(function (it) { return it.table === g.id; });
      var order = g.id === 'localization'
        ? localOrder.slice()
        : (DIFF_FIELDS[g.id] || []).map(function (df) { return df.field; });
      var rows = [];
      var rowByKey = {};
      nativeItems.forEach(function (it) {
        var kind = it.kind || 'changed';
        var key = null;
        if (g.id === 'localization') {
          var k = it.key;
          if ((k === null || k === undefined) && it.index !== null && it.index !== undefined && state.loc[it.index]) k = state.loc[it.index].key;
          key = 'loc:' + text(k) + ':' + kind;
        } else if (it.index === null || it.index === undefined) {
          // 删除行没有当前 index：按 rowLabel 聚合（同一删除行的多个字段合并）。
          key = 'deleted:' + text(it.rowLabel);
        } else {
          key = 'row:' + kind + ':' + String(it.index);
        }
        var row = rowByKey[key];
        if (!row) {
          row = { key: key, kind: kind, rowLabel: text(it.rowLabel), cells: [] };
          rowByKey[key] = row;
          rows.push(row);
        }
        row.cells.push({
          field: it.field, fieldLabel: it.fieldLabel || fieldLabelFor(g.id, it.field), kind: kind,
          oldValue: (it.oldValue === undefined) ? null : it.oldValue,
          newValue: (it.newValue === undefined) ? null : it.newValue
        });
      });
      // 列的并集 = 该表所有行改动过的原生字段，顺序按该表原生字段顺序。
      var usedFields = {};
      nativeItems.forEach(function (it) { usedFields[it.field] = true; });
      var columns = [];
      order.forEach(function (field) {
        if (usedFields[field]) columns.push({ field: field, label: fieldLabelFor(g.id, field) });
      });
      // 兜底：未来/旧数据出现未在固定顺序表里的字段，按首次出现顺序追加，不丢格子。
      nativeItems.forEach(function (it) {
        if (!usedFields[it.field]) return;
        if (columns.some(function (c) { return c.field === it.field; })) return;
        columns.push({ field: it.field, label: it.fieldLabel || it.field });
      });
      var colIndex = {};
      columns.forEach(function (c, i) { colIndex[c.field] = i; });
      rows.forEach(function (row) {
        row.cells.sort(function (a, b) { return (colIndex[a.field] || 0) - (colIndex[b.field] || 0); });
      });
      var nativeCount = nativeItems.length;
      return {
        id: g.id, label: g.label, tab: g.tab, note: g.note,
        count: g.count, rows: rows, columns: columns,
        nativeCount: nativeCount, boundCount: g.count - nativeCount,
        rowCount: rows.length, colCount: columns.length
      };
    });
    return { available: grouped.available, count: grouped.count, groups: groups };
  }

  // ===================== v0.2.10：按表 / 按单元格回退到 HEAD =====================

  var CELL_REVERT_NATIVE = {
    items: ['id', 'rarity', 'categoryId', 'basePrice', 'price_unchanged', 'glyph', 'icon'],
    categories: ['zh', 'en'],
    upgrades: ['tag', 'maxLevel', 'baseCost', 'costScale', 'step'],
    consumables: ['tag', 'baseCost'],
    rarities: ['accent', 'sub', 'baseWeight', 'priceWeightExponent'],
    settings: ['expectedAmount']
  };

  function cloneRevertValue(v) { return JSON.parse(JSON.stringify(v)); }

  function baselineStateForRevert(state, git) {
    if (!git || !git.available || !git.baseline) return null;
    try {
      return hydrateRaw(git.baseline.catalog, git.baseline.config, git.baseline.localization,
        (state && state.meta && state.meta.builtinKeys) || [], state && state.glyphMap, (state && state.translationMemory) || []);
    } catch (e) { return null; }
  }

  function owningTablesForRevert(state) {
    var owners = {};
    ['items', 'upgrades', 'consumables'].forEach(function (t) {
      var pairs = EN_PAIRS_BY_TABLE[t] || [];
      (state[t] || []).forEach(function (row) {
        pairs.forEach(function (p) {
          var k = text(row && row[p.keyField]);
          if (k === '') return;
          if (!owners[k]) owners[k] = {};
          owners[k][t] = true;
        });
      });
    });
    return owners;
  }

  function locateBaselineLocEntry(baseState, key) {
    var k = text(key);
    for (var i = 0; i < baseState.loc.length; i++) if (text(baseState.loc[i].key) === k) return baseState.loc[i];
    return null;
  }

  function baselineLocEntryForRevert(baseState, key) { return locateBaselineLocEntry(baseState, key); }

  // 按稳定 id 找基线行；items 的 id 被改时再用不可编辑的 nameKey 兜底（避免把改 id 的旧行误当新增行）。
  function baselineRowForRevert(state, baseState, table, index) {
    var row = (table === 'localization' ? state.loc : state[table]) && (table === 'localization' ? state.loc : state[table])[index];
    if (!row) return null;
    if (table === 'localization') return locateBaselineLocEntry(baseState, row.key);
    if (table === 'rarities') {
      var rr = toInt(row.rarity);
      for (var r = 0; r < baseState.rarities.length; r++) if (toInt(baseState.rarities[r].rarity) === rr) return baseState.rarities[r];
      return null;
    }
    if (table === 'settings') return (baseState.settings && baseState.settings[0]) ? baseState.settings[0] : null;
    var rows = baseState[table] || [];
    var id = text(row.id);
    for (var i = 0; i < rows.length; i++) if (text(rows[i].id) === id) return rows[i];
    if (table === 'items' && row.nameKey) {
      for (var j = 0; j < rows.length; j++) if (text(rows[j].nameKey) === text(row.nameKey)) return rows[j];
    }
    return null;
  }

  function cellFieldDescriptor(table, field) {
    field = text(field);
    if (table === 'localization') {
      if (field === 'zh') return { type: 'loc', locField: 'zh', fieldLabel: '中文文本 zh' };
      if (field === 'en') return { type: 'loc', locField: 'en', fieldLabel: 'English en' };
      return null;
    }
    var pairs = EN_PAIRS_BY_TABLE[table];
    if (pairs) {
      for (var i = 0; i < pairs.length; i++) {
        if (pairs[i].zhField === field) return { type: 'loc', keyField: pairs[i].keyField, locField: 'zh', fieldLabel: pairs[i].zhLabel };
        if (pairs[i].enField === field) return { type: 'loc', keyField: pairs[i].keyField, locField: 'en', fieldLabel: pairs[i].enLabel };
      }
    }
    var natives = CELL_REVERT_NATIVE[table] || [];
    if (natives.indexOf(field) < 0) return null;
    var defs = DIFF_FIELDS[table] || [];
    for (var j = 0; j < defs.length; j++) if (defs[j].field === field) return { type: 'native', field: field, fieldLabel: defs[j].label };
    return { type: 'native', field: field, fieldLabel: field };
  }

  function revertComparable(table, field, value) {
    if (table === 'rarities' && (field === 'accent' || field === 'sub')) return text(value).toUpperCase();
    if (table === 'settings' && field === 'expectedAmount') { var n = toInt(value); return n === null ? text(value) : 'n:' + n; }
    if (field === 'price_unchanged') return String(toBool(value));
    return (value === null || value === undefined) ? '' : String(value);
  }

  function revertRowLabel(state, table, index) {
    var row = (table === 'localization' ? state.loc : state[table]) && (table === 'localization' ? state.loc : state[table])[index];
    if (!row) return '';
    if (table === 'localization') return 'key=' + text(row.key);
    if (table === 'categories') { var cid = text(row.id), cz = text(row.zh); return cid + (cz ? ' · ' + cz : ''); }
    if (table === 'rarities') { var rv = text(row.rarity); return 'rarity=' + rv + ' · ' + rv + '★'; }
    if (table === 'settings') return '预期金额';
    var id = text(row.id), nm = row.nameKey ? getZhForKey(state, row.nameKey) : '';
    return id + (nm ? ' · ' + nm : '');
  }

  // 描述某可编辑单元格相对 HEAD 的未提交状态：{ok, changed, addedRow, fieldLabel, rowLabel, oldValue, newValue, key?}。
  // 只读 / 非可编辑字段返回 ok:false（UI 不劫持其右键）。用于菜单显示与 revertCell 判定。
  function cellRevertInfo(state, git, table, index, field) {
    if (!state) return { ok: false, reason: 'no-state' };
    var spec = cellFieldDescriptor(table, field);
    if (!spec) return { ok: false, reason: 'not-editable' };
    var idx = toInt(index);
    if (!Number.isInteger(idx) || idx < 0) return { ok: false, reason: 'bad-index' };
    var row = (table === 'localization' ? state.loc : state[table]) && (table === 'localization' ? state.loc : state[table])[idx];
    if (!row) return { ok: false, reason: 'no-row' };
    var baseState = baselineStateForRevert(state, git);
    if (!baseState) return { ok: false, reason: 'no-baseline' };
    var fieldLabel = spec.fieldLabel;
    var rowLabel = revertRowLabel(state, table, idx);
    if (table === 'localization') {
      var baseEntry = locateBaselineLocEntry(baseState, row.key);
      var curText = text(row[field]);
      if (!baseEntry) return { ok: true, changed: true, addedRow: true, table: table, index: idx, field: field, fieldLabel: fieldLabel, rowLabel: rowLabel, oldValue: null, newValue: curText };
      var baseText = text(baseEntry[field]);
      return { ok: true, changed: curText !== baseText, addedRow: false, table: table, index: idx, field: field, fieldLabel: fieldLabel, rowLabel: rowLabel, oldValue: baseText, newValue: curText, key: text(row.key) };
    }
    var baseRow = baselineRowForRevert(state, baseState, table, idx);
    if (!baseRow) {
      var cv;
      if (spec.type === 'loc') { var li = findLocIndexByKey(state, text(row[spec.keyField])); cv = li >= 0 ? text(state.loc[li][spec.locField]) : ''; }
      else cv = (row[field] === null || row[field] === undefined) ? '' : row[field];
      return { ok: true, changed: true, addedRow: true, table: table, index: idx, field: field, fieldLabel: fieldLabel, rowLabel: rowLabel, oldValue: null, newValue: cv };
    }
    if (spec.type === 'loc') {
      var key = text(row[spec.keyField]);
      var curLi = findLocIndexByKey(state, key);
      var curVal = curLi >= 0 ? text(state.loc[curLi][spec.locField]) : '';
      var bLoc = locateBaselineLocEntry(baseState, key);
      if (!bLoc) return { ok: false, reason: 'no-baseline-loc' };
      var bVal = text(bLoc[spec.locField]);
      return { ok: true, changed: curVal !== bVal, addedRow: false, table: table, index: idx, field: field, fieldLabel: fieldLabel, rowLabel: rowLabel, oldValue: bVal, newValue: curVal, key: key, locField: spec.locField };
    }
    var oldVal = (baseRow[field] === undefined) ? null : baseRow[field];
    var newVal = (row[field] === undefined) ? null : row[field];
    if (field === 'price_unchanged') { oldVal = toBool(oldVal); newVal = toBool(newVal); }
    return { ok: true, changed: revertComparable(table, field, oldVal) !== revertComparable(table, field, newVal), addedRow: false, table: table, index: idx, field: field, fieldLabel: fieldLabel, rowLabel: rowLabel, oldValue: oldVal, newValue: newVal };
  }

  function cleanupOrphanLocKeys(state, keys) {
    var usage = locUsage(state);
    var remove = [];
    keys.forEach(function (raw) {
      var k = text(raw);
      if (k === '' || isBuiltinKey(state, k)) return;
      if ((usage[k] || 0) > 0) return;
      var li = findLocIndexByKey(state, k);
      if (li >= 0 && remove.indexOf(li) < 0) remove.push(li);
    });
    remove.sort(function (a, b) { return b - a; });
    remove.forEach(function (li) { state.loc.splice(li, 1); });
  }

  // 单元格级一键回退：只改该格对应的规范源（loc zh/en 或原生字段）。
  // 新增行（HEAD 无此行）任意可编辑格 → 移除整行（items 同时清理独占绑定 loc；通用 loc 新增词条移除整条）。
  function revertCell(state, git, table, index, field) {
    var info = cellRevertInfo(state, git, table, index, field);
    if (!info.ok) return info;
    if (!info.changed) return { ok: true, changed: false, addedRow: false, removedRow: false, table: table, index: index, field: field, fieldLabel: info.fieldLabel, rowLabel: info.rowLabel };
    var idx = info.index;
    if (info.addedRow) {
      if (table === 'items') {
        var okDel = deleteItem(state, idx);
        if (!okDel) return { ok: false, reason: 'remove-failed', error: '移除新增物品行失败' };
      } else if (table === 'localization') {
        var k = text(state.loc[idx] && state.loc[idx].key);
        if ((locUsage(state)[k] || 0) > 0) return { ok: false, reason: 'still-bound', error: '该词条仍被表引用，请在对应物品 / 强化 / 道具表回退' };
        state.loc.splice(idx, 1);
      } else if (table === 'categories') {
        var catId = text(state.categories[idx] && state.categories[idx].id);
        var catUsed = categoryUsageCount(state, catId);
        if (catUsed > 0) return { ok: false, reason: 'category-in-use', error: '仍被 ' + catUsed + ' 件物品使用，不能删除该类别；请先在物品表改选其他类别' };
        state.categories.splice(idx, 1);
      } else {
        var row = state[table] && state[table][idx];
        if (!row) return { ok: false, reason: 'no-row' };
        var keys = [];
        var pairs = EN_PAIRS_BY_TABLE[table] || [];
        pairs.forEach(function (p) { keys.push(row[p.keyField]); });
        state[table].splice(idx, 1);
        cleanupOrphanLocKeys(state, keys);
      }
      return { ok: true, changed: true, addedRow: true, removedRow: true, table: table, index: idx, field: field, fieldLabel: info.fieldLabel, rowLabel: info.rowLabel };
    }
    var spec = cellFieldDescriptor(table, field);
    if (table === 'localization') {
      state.loc[idx][field] = info.oldValue;
    } else if (spec.type === 'loc') {
      var currentRow = state[table][idx];
      var key = text(currentRow[spec.keyField]);
      var li = findLocIndexByKey(state, key);
      if (li < 0) return { ok: false, reason: 'no-loc', error: '该单元格未绑定本地化词条，无法回退' };
      state.loc[li][spec.locField] = info.oldValue;
    } else {
      state[table][idx][field] = info.oldValue;
    }
    return { ok: true, changed: true, addedRow: false, removedRow: false, table: table, index: idx, field: field, fieldLabel: info.fieldLabel, rowLabel: info.rowLabel, oldValue: info.oldValue, newValue: info.newValue };
  }

  // 表级一键回退：把 table 对应的原生表恢复为 HEAD；loc 按「等价逆合并」规则选择当前或基线：
  // use_current(key) = 该 key 的 owning 表（base ∪ current 的引用集合）中存在 table 之外的 owning 表；
  // 若没有 owning（通用词条），仅当 table !== 'localization' 时保留当前（即仅回退本地化文本表时才还原通用词条）。
  // 这样只回退该逻辑表的改动；共享给其它表的 key 保留当前值；items-only 的共享 key（同表多行）回退到基线。
  function revertTable(state, git, table) {
    if (!state) return { ok: false, error: '未加载配表数据' };
    var meta = null;
    for (var mi = 0; mi < LOGICAL_TABLES.length; mi++) if (LOGICAL_TABLES[mi].id === table) meta = LOGICAL_TABLES[mi];
    if (!meta) return { ok: false, error: '未知逻辑表：' + table };
    var baseState = baselineStateForRevert(state, git);
    if (!baseState) return { ok: false, error: '没有可用的 HEAD 基线（Git 不可用），无法回退' };
    var beforeRows = groupDiff(state, git);
    var beforeGroup = null;
    for (var gi = 0; gi < beforeRows.groups.length; gi++) if (beforeRows.groups[gi].id === table) beforeGroup = beforeRows.groups[gi];
    var beforeCount = beforeGroup ? beforeGroup.count : 0;
    if (beforeCount === 0) return { ok: true, changed: false, table: table, label: meta.label, revertedCount: 0, remainingCount: 0 };
    var baseOwners = owningTablesForRevert(baseState);
    var curOwners = owningTablesForRevert(state);
    var allOwners = {};
    [baseOwners, curOwners].forEach(function (om) {
      Object.keys(om).forEach(function (k) {
        if (!allOwners[k]) allOwners[k] = {};
        Object.keys(om[k]).forEach(function (t) { allOwners[k][t] = true; });
      });
    });
    function useCurrentKey(key) {
      var owners = allOwners[key] || {};
      var others = Object.keys(owners).filter(function (t) { return t !== table; });
      if (others.length > 0) return true;
      if (Object.keys(owners).length > 0) return false;
      return table !== 'localization';
    }
    var oldLoc = state.loc;
    var curLocByKey = {};
    oldLoc.forEach(function (e) { curLocByKey[text(e.key)] = e; });
    var baseKeys = {};
    baseState.loc.forEach(function (e) { baseKeys[text(e.key)] = true; });
    var finalLoc = [];
    baseState.loc.forEach(function (be) {
      var k = text(be.key);
      if (useCurrentKey(k)) { if (curLocByKey[k]) finalLoc.push(cloneRevertValue(curLocByKey[k])); }
      else finalLoc.push(cloneRevertValue(be));
    });
    oldLoc.forEach(function (ce) {
      var k = text(ce.key);
      if (baseKeys[k]) return;
      if (useCurrentKey(k)) finalLoc.push(cloneRevertValue(ce));
    });

    if (table === 'items') state.items = cloneRevertValue(baseState.items);
    else if (table === 'categories') state.categories = cloneRevertValue(baseState.categories);
    else if (table === 'upgrades') state.upgrades = cloneRevertValue(baseState.upgrades);
    else if (table === 'consumables') state.consumables = cloneRevertValue(baseState.consumables);
    else if (table === 'rarities') state.rarities = cloneRevertValue(baseState.rarities);
    else if (table === 'settings') state.settings = cloneRevertValue(baseState.settings);
    state.loc = finalLoc;
    var afterRows = groupDiff(state, git);
    var afterGroup = null;
    for (var ai = 0; ai < afterRows.groups.length; ai++) if (afterRows.groups[ai].id === table) afterGroup = afterRows.groups[ai];
    var remainingCount = afterGroup ? afterGroup.count : 0;
    return { ok: true, changed: true, table: table, label: meta.label, revertedCount: beforeCount, remainingCount: remainingCount };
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
    ITEM_MIN: ITEM_MIN,
    ITEM_MAX: ITEM_MAX,
    RARITIES: RARITIES,
    ITEM_FIELDS: ITEM_FIELDS,
    RARITY_FIELDS: RARITY_FIELDS,
    DEFAULT_RARITIES: DEFAULT_RARITIES,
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
    getCategoryById: getCategoryById,
    getCategoryIndex: getCategoryIndex,
    getCategoryZhForId: getCategoryZhForId,
    categoryUsage: categoryUsage,
    categoryUsageCount: categoryUsageCount,
    addCategory: addCategory,
    canDeleteCategory: canDeleteCategory,
    deleteCategory: deleteCategory,
    LOGICAL_TABLES: LOGICAL_TABLES,
    ICON_PREFIX: ICON_PREFIX,
    MAX_ICON_BYTES: MAX_ICON_BYTES,
    UPGRADE_EFFECTS: UPGRADE_EFFECTS,
    DIFF_FIELDS: DIFF_FIELDS,
    DEFAULT_GLYPH_MAP: DEFAULT_GLYPH_MAP,
    text: text,
    isBlank: isBlank,
    validateIconDataUrl: validateIconDataUrl,
    toNumber: toNumber,
    toInt: toInt,
    nf: nf,
    copyRarityForEdit: copyRarityForEdit,
    getRarityRow: getRarityRow,
    itemColors: itemColors,
    canonicalRarityFromState: canonicalRarityFromState,
    probabilityModel: probabilityModel,
    formatProbability: formatProbability,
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
    expectedAmountValue: expectedAmountValue,
    expectedAmountInt: expectedAmountInt,
    stateSnapshot: stateSnapshot,
    setTableZh: setTableZh,
    setTableEn: setTableEn,
    setLocZh: setLocZh,
    setLocEn: setLocEn,
    setCategoryZh: setCategoryZh,
    setCategoryEn: setCategoryEn,
    setItemCategoryId: setItemCategoryId,
    addLocEntry: addLocEntry,
    canDeleteLocEntry: canDeleteLocEntry,
    deleteLocEntry: deleteLocEntry,
    canDeleteItem: canDeleteItem,
    nextItemId: nextItemId,
    nextPlaceholderGlyph: nextPlaceholderGlyph,
    addItem: addItem,
    deleteItem: deleteItem,
    buildMemoryMap: buildMemoryMap,
    syncEnFromMemory: syncEnFromMemory,
    resolveEnTarget: resolveEnTarget,
    glyphIndex: glyphIndex,
    glyphInfo: glyphInfo,
    validateWorkspace: validateWorkspace,
    computeDiff: computeDiff,
    groupDiff: groupDiff,
    diffRows: diffRows,
    cellRevertInfo: cellRevertInfo,
    revertCell: revertCell,
    revertTable: revertTable,
    serializeCatalog: serializeCatalog,
    serializeConfig: serializeConfig,
    serializeLocalization: serializeLocalization,
    canonicalItemFromState: canonicalItemFromState,
    canonicalUpgradeFromState: canonicalUpgradeFromState,
    canonicalConsumableFromState: canonicalConsumableFromState,
    effectHint: effectHint
  };
});
