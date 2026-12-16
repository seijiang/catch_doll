// 藏品配表工坊 · 纯逻辑核心（浏览器与 Node 共用；不依赖任何第三方库、不发网络请求）
// 与 Assets/Scripts/Data/CollectibleDatabase.cs / GameStore.cs 中的校验、价格带、期望经济口径保持一致。
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.CatalogCore = factory();
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var GOAL_MONEY = 100000000;
  var INITIAL_DOLL_COUNT = 1800;
  var MARGIN_FACTOR = 1.15;
  var ITEM_COUNT = 48;

  // 严格星级价格带映射权重：物品档内位置 0.55 + 成色归一 0.35 + 行情抖动归一 0.10
  var ITEM_POSITION_WEIGHT = 0.55;
  var CONDITION_WEIGHT = 0.35;
  var JITTER_WEIGHT = 0.10;

  var RARITY_KEYS = [3, 4, 5, 6];
  var RARITY_WEIGHTS = { 3: 64, 4: 25, 5: 9, 6: 2 };
  var RARITY_META = {
    3: { label: '3★ 精良', short: '3★', color: '#6FA8A0' },
    4: { label: '4★ 史诗', short: '4★', color: '#9A82B8' },
    5: { label: '5★ 传说', short: '5★', color: '#D8B25C' },
    6: { label: '6★ 神话', short: '6★', color: '#C24C58' }
  };

  // 成色分级（与 CollectibleDatabase.Conditions 一致；multiplier 归一后参与价格带映射）
  var CONDITIONS = [
    { id: 'worn', label: '微瑕品', multiplier: 0.86, weight: 16 },
    { id: 'fine', label: '良品', multiplier: 1.00, weight: 46 },
    { id: 'mint', label: '全新品', multiplier: 1.18, weight: 25 },
    { id: 'gem', label: '完美十品', multiplier: 1.45, weight: 10 },
    { id: 'first', label: '初版编号', multiplier: 1.90, weight: 3 }
  ];

  // 三形态：只决定星数下限；weight 为世界生成占比（普通/优质/稀有 = 85%/12%/3%）
  var FORMS = [
    { tier: 0, name: '普通', minRarity: 3, tag: 'STANDARD', weight: 0.85, accent: '#A99E8A' },
    { tier: 1, name: '优质', minRarity: 4, tag: 'PREMIUM', weight: 0.12, accent: '#C9A35B' },
    { tier: 2, name: '稀有', minRarity: 5, tag: 'RARE', weight: 0.03, accent: '#C24C58' }
  ];

  // 升级项常量：必须与 Assets/Scripts/Data/GameStore.cs 的 UpgradeDefs 保持同步（verify-logic 会核对总成本）。
  // valueMult 文案/效果未列出，仅用于成本校验；经济口径为「无售价升级、无暴击」。
  var UPGRADE_DEFS = [
    { id: 'clawSize', name: '巨型钛金爪', baseCost: 4000, costScale: 1.80, maxLevel: 12 },
    { id: 'valueMult', name: '顶级拍卖行渠道', baseCost: 3500, costScale: 1.72, maxLevel: 15 },
    { id: 'clawGrip', name: '超导液压锁扣', baseCost: 4500, costScale: 1.80, maxLevel: 12 },
    { id: 'luck', name: '欧皇透视雷达', baseCost: 5000, costScale: 1.80, maxLevel: 12 },
    { id: 'clawSpeed', name: '涡轮龙门电机', baseCost: 4000, costScale: 1.78, maxLevel: 8 },
    { id: 'critSell', name: '富豪竞价加价', baseCost: 6000, costScale: 1.82, maxLevel: 10 }
  ];

  var FIELDS = ['id', 'rarity', 'name', 'category', 'basePrice', 'desc', 'glyph', 'accent', 'sub'];
  var FIELD_LABELS = {
    id: 'ID', rarity: '星级', name: '名称', category: '类别', basePrice: '基础价',
    desc: '描述', glyph: 'Glyph', accent: '主色', sub: '副色'
  };
  var HEX_COLOR_RE = /^#[0-9a-fA-F]{6}$/;

  function toInteger(value) {
    if (typeof value === 'number') return Number.isInteger(value) ? value : NaN;
    if (typeof value === 'string' && value.trim() !== '') {
      var n = Number(value.trim());
      return Number.isInteger(n) ? n : NaN;
    }
    return NaN;
  }

  function toText(value) {
    return value === null || value === undefined ? '' : String(value);
  }

  function normalizeItem(raw) {
    raw = raw || {};
    return {
      id: toText(raw.id),
      rarity: toInteger(raw.rarity),
      name: toText(raw.name),
      category: toText(raw.category),
      basePrice: toInteger(raw.basePrice),
      desc: toText(raw.desc),
      glyph: toText(raw.glyph),
      accent: toText(raw.accent).toUpperCase(),
      sub: toText(raw.sub).toUpperCase()
    };
  }

  function cloneItems(items) {
    return items.map(function (it) {
      return { id: it.id, rarity: it.rarity, name: it.name, category: it.category, basePrice: it.basePrice, desc: it.desc, glyph: it.glyph, accent: it.accent, sub: it.sub };
    });
  }

  function formatInt(value) {
    if (typeof value !== 'number' || !isFinite(value)) return '—';
    var rounded = Math.round(value);
    return String(rounded).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  }

  function formatFixed(value, digits) {
    if (typeof value !== 'number' || !isFinite(value)) return '—';
    var d = digits === undefined ? 2 : digits;
    var fixed = value.toFixed(d);
    var negative = fixed.charAt(0) === '-';
    if (negative) fixed = fixed.slice(1);
    var parts = fixed.split('.');
    parts[0] = parts[0].replace(/\B(?=(\d{3})+(?!\d))/g, ',');
    return (negative ? '−' : '') + parts.join('.');
  }

  function computeBands(items) {
    var bands = {};
    RARITY_KEYS.forEach(function (r) { bands[r] = { min: null, max: null, count: 0 }; });
    (items || []).forEach(function (raw) {
      var it = normalizeItem(raw);
      if (!RARITY_KEYS.includes(it.rarity)) return;
      if (!Number.isInteger(it.basePrice) || it.basePrice <= 0) return;
      var b = bands[it.rarity];
      if (b.min === null || it.basePrice < b.min) b.min = it.basePrice;
      if (b.max === null || it.basePrice > b.max) b.max = it.basePrice;
      b.count++;
    });
    return bands;
  }

  // 返回 { ok, errors:[{index,field,message}], bad: {index: {field:true}}, bands }
  function validateItems(items) {
    var errors = [];
    var bad = {};
    function add(message, index, field) {
      errors.push({ index: index === undefined ? null : index, field: field || null, message: message });
      if (index !== undefined && index !== null) {
        if (!bad[index]) bad[index] = {};
        if (field) bad[index][field] = true;
      }
    }
    if (!Array.isArray(items)) {
      add('目录数据必须包含 items 数组');
      return { ok: false, errors: errors, bad: bad, bands: computeBands([]) };
    }
    if (items.length !== ITEM_COUNT) add('目录应为 ' + ITEM_COUNT + ' 件藏品，当前 ' + items.length + ' 件');

    var seen = {};
    var bands = {};
    RARITY_KEYS.forEach(function (r) { bands[r] = { min: Infinity, max: -Infinity, count: 0, minIndex: -1, maxIndex: -1 }; });

    items.forEach(function (raw, i) {
      var it = normalizeItem(raw);
      var id = it.id.trim();
      var label = id || ('第 ' + (i + 1) + ' 项');
      if (!id) add('第 ' + (i + 1) + ' 项缺少 id', i, 'id');
      else if (Object.prototype.hasOwnProperty.call(seen, id)) {
        add('重复 id：' + id + '（第 ' + (seen[id] + 1) + ' 项与第 ' + (i + 1) + ' 项）', i, 'id');
      } else seen[id] = i;
      if (!it.name.trim()) add(label + '：缺少名称 name', i, 'name');
      if (!it.category.trim()) add(label + '：缺少类别 category', i, 'category');
      if (!it.desc.trim()) add(label + '：缺少描述 desc', i, 'desc');
      if (!it.glyph.trim()) add(label + '：缺少 glyph（缺字）', i, 'glyph');
      if (!RARITY_KEYS.includes(it.rarity)) add(label + '：星级必须为 3–6 的整数', i, 'rarity');
      if (!Number.isInteger(it.basePrice) || it.basePrice <= 0) add(label + '：basePrice 必须为正整数', i, 'basePrice');
      if (!HEX_COLOR_RE.test(it.accent)) add(label + '：accent 颜色应为 #RRGGBB', i, 'accent');
      if (!HEX_COLOR_RE.test(it.sub)) add(label + '：sub 颜色应为 #RRGGBB', i, 'sub');
      if (RARITY_KEYS.includes(it.rarity) && Number.isInteger(it.basePrice) && it.basePrice > 0) {
        var b = bands[it.rarity];
        if (it.basePrice < b.min) { b.min = it.basePrice; b.minIndex = i; }
        if (it.basePrice > b.max) { b.max = it.basePrice; b.maxIndex = i; }
        b.count++;
      }
    });

    RARITY_KEYS.forEach(function (r) {
      if (!bands[r].count) { add(r + '★ 没有任何物品'); return; }
      if (r < 6 && bands[r + 1].count && bands[r].max >= bands[r + 1].min) {
        var message = '价格带重叠：' + r + '★ 上限 ' + bands[r].max + ' 不低于 ' + (r + 1) + '★ 下限 ' + bands[r + 1].min;
        errors.push({ index: bands[r].maxIndex, field: 'basePrice', message: message });
        addBad(bad, bands[r].maxIndex, 'basePrice');
        addBad(bad, bands[r + 1].minIndex, 'basePrice');
      }
    });

    return { ok: errors.length === 0, errors: errors, bad: bad, bands: bands };
  }

  function addBad(bad, index, field) {
    if (index === undefined || index === null || index < 0) return;
    if (!bad[index]) bad[index] = {};
    if (field) bad[index][field] = true;
  }

  function expectedConditionNorm() {
    var min = Math.min.apply(null, CONDITIONS.map(function (c) { return c.multiplier; }));
    var max = Math.max.apply(null, CONDITIONS.map(function (c) { return c.multiplier; }));
    var weightSum = CONDITIONS.reduce(function (a, c) { return a + c.weight; }, 0);
    if (!(weightSum > 0) || !(max > min)) return 0.5;
    var acc = CONDITIONS.reduce(function (a, c) { return a + c.weight * ((c.multiplier - min) / (max - min)); }, 0);
    return Math.min(1, Math.max(0, acc / weightSum));
  }

  function expectedItemPosition(rarity, items) {
    var prices = (items || []).filter(function (raw) {
      var it = normalizeItem(raw);
      return it.rarity === rarity && Number.isInteger(it.basePrice) && it.basePrice > 0;
    }).map(function (it) { return it.basePrice; });
    if (prices.length === 0) return 0.5;
    var lo = Math.min.apply(null, prices);
    var hi = Math.max.apply(null, prices);
    if (hi <= lo) return 0.5;
    var sum = prices.reduce(function (a, p) { return a + (p - lo) / (hi - lo); }, 0);
    return Math.min(1, Math.max(0, sum / prices.length));
  }

  function expectedBasePriceForRarity(rarity, items, bands, condNorm) {
    var b = bands[rarity];
    if (!b || b.min === null || b.max === null) return null;
    var lo = b.min;
    var hi = b.max;
    if (hi <= lo) return lo;
    var t = ITEM_POSITION_WEIGHT * expectedItemPosition(rarity, items)
      + CONDITION_WEIGHT * condNorm
      + JITTER_WEIGHT * 0.5;
    t = Math.min(1, Math.max(0, t));
    return lo + (hi - lo) * t;
  }

  function expectedBasePriceForForm(form, items, bands, condNorm) {
    var num = 0;
    var den = 0;
    RARITY_KEYS.forEach(function (r) {
      if (r < form.minRarity) return;
      var w = RARITY_WEIGHTS[r];
      var price = expectedBasePriceForRarity(r, items, bands, condNorm);
      if (price === null) return;
      num += w * price;
      den += w;
    });
    return den > 0 ? num / den : 0;
  }

  function expectedFullClear(items, bands) {
    bands = bands || computeBands(items);
    var condNorm = expectedConditionNorm();
    var perRarity = {};
    RARITY_KEYS.forEach(function (r) { perRarity[r] = expectedBasePriceForRarity(r, items, bands, condNorm); });
    var perForm = FORMS.map(function (f) {
      return {
        tier: f.tier, name: f.name, minRarity: f.minRarity, tag: f.tag, weight: f.weight,
        expected: expectedBasePriceForForm(f, items, bands, condNorm)
      };
    });
    var num = 0;
    var weightSum = 0;
    perForm.forEach(function (f) { num += f.weight * f.expected; weightSum += f.weight; });
    var perDoll = weightSum > 0 ? num / weightSum : 0;
    var exact = perDoll * INITIAL_DOLL_COUNT;
    return {
      perDoll: perDoll, perRarity: perRarity, perForm: perForm, condNorm: condNorm,
      exact: exact, rounded: Math.round(exact)
    };
  }

  // C# Math.Round(double) 使用银行家舍入（ToEven）；升级成本与 C# 保持同一舍入。
  function csRound(value) {
    var floor = Math.floor(value);
    var diff = value - floor;
    if (diff > 0.5) return floor + 1;
    if (diff < 0.5) return floor;
    return (floor % 2 === 0) ? floor : floor + 1;
  }

  function upgradeCosts() {
    return UPGRADE_DEFS.map(function (def) {
      var levels = [];
      var total = 0;
      for (var lv = 0; lv < def.maxLevel; lv++) {
        var cost = csRound(def.baseCost * Math.pow(def.costScale, lv));
        levels.push(cost);
        total += cost;
      }
      return { id: def.id, name: def.name, baseCost: def.baseCost, costScale: def.costScale, maxLevel: def.maxLevel, levels: levels, total: total };
    });
  }

  function totalUpgradeCost() {
    return upgradeCosts().reduce(function (a, d) { return a + d.total; }, 0);
  }

  function economySummary(items) {
    var bands = computeBands(items);
    var costs = upgradeCosts();
    var totalCost = costs.reduce(function (a, d) { return a + d.total; }, 0);
    var requiredBase = GOAL_MONEY + totalCost;
    var required115 = requiredBase * MARGIN_FACTOR;
    var bandsValid = RARITY_KEYS.every(function (r) { return bands[r].min !== null && bands[r].max !== null; });
    if (!bandsValid) {
      return {
        validBands: false, bands: bands, upgradeCosts: costs, totalUpgradeCost: totalCost,
        goal: GOAL_MONEY, initialDollCount: INITIAL_DOLL_COUNT, marginFactor: MARGIN_FACTOR,
        requiredBase: requiredBase, required115: required115,
        exact: null, rounded: null, ratio: null, margin: null, passes: false,
        perForm: [], perRarity: {}
      };
    }
    var efc = expectedFullClear(items, bands);
    var ratio = requiredBase > 0 ? efc.exact / requiredBase : 0;
    return {
      validBands: true,
      bands: bands,
      upgradeCosts: costs,
      totalUpgradeCost: totalCost,
      goal: GOAL_MONEY,
      initialDollCount: INITIAL_DOLL_COUNT,
      marginFactor: MARGIN_FACTOR,
      requiredBase: requiredBase,
      required115: required115,
      perRarity: efc.perRarity,
      perForm: efc.perForm,
      perDoll: efc.perDoll,
      condNorm: efc.condNorm,
      exact: efc.exact,
      rounded: efc.rounded,
      ratio: ratio,
      margin: efc.exact - required115,
      // 与 GameStore.ValidateEconomy 相同：实际值 +0.5 后不小于 1.15 倍需求即视为满足（覆盖取整误差）。
      passes: efc.exact + 0.5 >= required115
    };
  }

  function toExportItem(raw) {
    var it = normalizeItem(raw);
    return {
      id: it.id, rarity: it.rarity, name: it.name, category: it.category, basePrice: it.basePrice,
      desc: it.desc, glyph: it.glyph, accent: it.accent, sub: it.sub
    };
  }

  // 与 CollectibleDatabase.ExportCatalogJson() 逐字一致的 JSON 文本（2 空格缩进 + 末尾换行）。
  function serializeCatalog(items) {
    return JSON.stringify({ items: (items || []).map(toExportItem) }, null, 2) + '\n';
  }

  function parseCatalog(text) {
    var data;
    try {
      data = JSON.parse(String(text));
    } catch (e) {
      return { ok: false, error: 'JSON 解析失败：' + e.message };
    }
    if (!data || !Array.isArray(data.items)) {
      return { ok: false, error: 'JSON 缺少 items 数组（应形如 {"items": [...]}）' };
    }
    return { ok: true, items: data.items.map(normalizeItem) };
  }

  var CSV_HEADER = ['id', 'rarity', 'name', 'category', 'basePrice', 'desc', 'glyph', 'accent', 'sub'];

  function csvCell(value) {
    var s = value === null || value === undefined ? '' : String(value);
    return /[",\r\n]/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s;
  }

  // CSV：UTF-8 BOM + CRLF，便于 Excel 直接打开；字段按需加引号。
  function toCsv(items) {
    var lines = [CSV_HEADER.join(',')];
    (items || []).forEach(function (raw) {
      var it = toExportItem(raw);
      lines.push([it.id, it.rarity, it.name, it.category, it.basePrice, it.desc, it.glyph, it.accent, it.sub].map(csvCell).join(','));
    });
    return '\uFEFF' + lines.join('\r\n') + '\r\n';
  }

  return {
    GOAL_MONEY: GOAL_MONEY,
    INITIAL_DOLL_COUNT: INITIAL_DOLL_COUNT,
    MARGIN_FACTOR: MARGIN_FACTOR,
    ITEM_COUNT: ITEM_COUNT,
    ITEM_POSITION_WEIGHT: ITEM_POSITION_WEIGHT,
    CONDITION_WEIGHT: CONDITION_WEIGHT,
    JITTER_WEIGHT: JITTER_WEIGHT,
    RARITY_KEYS: RARITY_KEYS,
    RARITY_WEIGHTS: RARITY_WEIGHTS,
    RARITY_META: RARITY_META,
    CONDITIONS: CONDITIONS,
    FORMS: FORMS,
    UPGRADE_DEFS: UPGRADE_DEFS,
    FIELDS: FIELDS,
    FIELD_LABELS: FIELD_LABELS,
    normalizeItem: normalizeItem,
    cloneItems: cloneItems,
    formatInt: formatInt,
    formatFixed: formatFixed,
    computeBands: computeBands,
    validateItems: validateItems,
    expectedConditionNorm: expectedConditionNorm,
    expectedItemPosition: expectedItemPosition,
    expectedBasePriceForRarity: expectedBasePriceForRarity,
    expectedBasePriceForForm: expectedBasePriceForForm,
    expectedFullClear: expectedFullClear,
    csRound: csRound,
    upgradeCosts: upgradeCosts,
    totalUpgradeCost: totalUpgradeCost,
    economySummary: economySummary,
    serializeCatalog: serializeCatalog,
    parseCatalog: parseCatalog,
    toCsv: toCsv,
    CSV_HEADER: CSV_HEADER
  };
});
