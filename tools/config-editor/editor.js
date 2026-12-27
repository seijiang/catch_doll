// 亿万娃娃屋 · 配表工坊 · 页面交互（v0.2.15）
// 数据模型：localization = [{key, zh, en}]；表格只存 *Key 绑定，文本来自 localization 对应条目（单一数据源）。
// v0.2.7：左侧栏按逻辑表汇总 / 提交到 Git 弹窗（按表部分提交）/ 任意物品可删 + # 行号右键菜单 /
//         英文同步未命中走 deepseek-flash 翻译 / glyph 列 deepseek-flash 生成 icon（唯一模型）。
// v0.2.8：提交成功后自动 git push（失败保留本地 commit + 侧栏「推送到远端」重试）；新行自动唯一占位 glyph（custom_icon_N）。
// v0.2.9：提交弹窗左栏表清单 + 右栏 DT 风格按行差异网格（每行一条记录，只列原生改动列；绑定本地化仅计数提示）。
// v0.2.10：侧栏逻辑表右键「一键回退该表到 HEAD」+ 可编辑单元格右键「一键回退该单元格」（新增行任意格移除整行；EN 右键菜单保留同步 + 条件回退）。
// v0.2.12：新增类别表（类别本地化唯一入口）；物品表类别改为 categoryId 下拉（来自类别表）；类别本地化不再进入 localization。
// v0.2.13：类别表 English 列统一 .en-cell / ↻ / #en-context-menu（同步记忆→AI，回写 row.en 不写 loc）；类别 en 修改/新增也可回退。
// v0.2.15：新增「全局配置」settings 页签（预期金额 expectedAmount，单位亿，目标金额只读派生）。
(function () {
  'use strict';

  var Core = window.ConfigCore;
  var $ = function (id) { return document.getElementById(id); };
  var TABLE_NAMES = { items: '物品表', categories: '类别表', upgrades: '强化表', consumables: '道具表', rarities: '星级表', settings: '全局配置', localization: '本地化表' };
  var PREVIEW_PX = 40; // glyph 预览边长（与 editor.css .glyph-preview 一致）
  var MAX_COMMIT_MESSAGE = 200;
  var ITEM_PROB_TITLE = '基础概率（只读）= P(星级) × P(物品|星级)，只在幸运=0、普通形态、未触发 5★/6★ 保底时成立；实际还受幸运、形态下限、5★/6★ 保底影响。';
  var STAR_PROB_TITLE = '基础星级概率（只读）= baseWeight / Σ 四行 baseWeight（幸运=0、普通形态、未触发保底时）；实际还受幸运加成与形态下限 / 5★/6★ 保底影响。';

  var TAB_META = {
    items: {
      title: '物品表',
      hint: '物品表（1–200 条，可用「＋ 新增物品」加行；任意物品都可删除，也可右键 # 行号：删除该行 / 插入下一行 / 插入到最后一行）· 类别使用下拉从「类别表」按 categoryId 选择（不编辑类别文本、不产生类别本地化词条）；类别中文 / English 只在类别表维护，改类别即所有引用物品同步显示。名称 / 描述的 zh / en 仍是物品绑定本地化（本地化页不显示绑定词条）；共享名称/描述 key 改一处同步所有引用行。accent / sub 由星级表派生；「基础概率」只读、随 basePrice / rarity / 星级表权重与指数实时刷新。新增行默认第一类别，glyph 自动取唯一占位 custom_icon_N；glyph 列可用「DS 生成图标」让 deepseek-flash 生成 384 PNG 自定义图标（可「恢复图集」）。',
      footnote: '规则：1–200 条；id 唯一非空；rarity 3–6；categoryId 必须存在于类别表；basePrice 正整数；每个星级至少 1 件；相邻星级价格带 max[r] < min[r+1]；glyph 非空（任意非空文本，不限于 48 个图集键）；名称 / 描述的中英文非空（来自绑定的 localization 条目）。catalog.json 只写 category = 类别表对应 zh，不写 categoryId；类别本地化只在类别表维护。accent / sub 取星级表对应值。新增行只创建 2 条绑定自定义词条（名称 / 描述，不创建类别词条）；任意物品都可删除（原 48 件与新增同等）；删除时只清理它独占的名称/描述绑定词条（共享 key 保留）；删到某星级为 0 件会报「X★ 没有任何物品」错误、不可保存。可选 icon 为 data:image/png;base64,...（384×384 PNG，≤512KB，内嵌 catalog.json，无单独文件），由「DS 生成图标」设置。基础概率 = P(星级) × P(物品|星级)，为幸运=0、普通形态、未触发保底时的值，实际还受幸运、形态下限、5★/6★ 保底影响。'
    },
    categories: {
      title: '类别表',
      hint: '类别表是类别本地化（zh / en）的唯一入口：新增类别自动 cat_NNN（最小未用，现有 cat_001… 只读不可改）；「使用件数」按物品表 categoryId 实时统计；物品表通过类别下拉直接选择这里的类别。类别中文 zh 必须唯一且非空，English name en 非空。删除仅允许使用件数为 0 的类别；仍被 N 件物品使用会拦截并提示「仍被 N 件物品使用，不能删除」。English name en 列带可见 ↻ 同步按钮，右键统一 #en-context-menu（同步英文 = 翻译记忆 / deepseek-flash，未提交时同一菜单含一键回退）；类别 zh 修改格仍用通用回退菜单。',
      footnote: '规则：类别至少 1 条；id 唯一（只读）；中文名 zh 非空且唯一；English name en 非空；使用件数只读。类别保存在 game-config.json 顶层 categories（顺序在 rarities 前）；catalog.json 的物品 category 文本由本表 zh 派生（换类别时只改物品的 categoryId；改类别 zh 时归类别表 diff，不重复计入物品表）。类别不是 localization 词条，本地化表不再有类别词条。'
    },
    upgrades: {
      title: '强化表',
      hint: '6 项强化（固定 id，不可新增 / 删除：运行时按固定 id 与效果实现，所以不提供加行按钮）· 中文 / English 名称、描述就是本地化唯一入口；改这里即同步 localization（本地化页不重复显示绑定词条）。id 只读；step 为每级数值步进；「每级效果」实时更新。',
      footnote: '规则：恰好 6 条且 id 固定为 clawSize、valueMult、clawGrip、luck、clawSpeed、critSell，不可新增或删除（运行时按固定 id / 效果实现，无加行 / 删除按钮）；maxLevel 1–99；baseCost 正整数；costScale 1–3；step > 0 且 ≤ 1；中英文与 tag 非空。'
    },
    consumables: {
      title: '道具表',
      hint: '2 项道具（固定 id，不可新增 / 删除：运行时按固定 id / 效果实现，所以不提供加行按钮）· 中文 / English 名称、描述就是本地化唯一入口；改这里即同步 localization（本地化页不重复显示绑定词条）。id 只读；基础成本为正整数；中英文与 tag 非空。',
      footnote: '规则：恰好 2 条且 id 固定为 fever_charm、gold_bless，不可新增或删除（运行时按固定 id / 效果实现，无加行 / 删除按钮）；baseCost 正整数；中英文与 tag 非空。'
    },
    rarities: {
      title: '星级表',
      hint: '4 个星级（3–6★）固定一行：accent / sub 是物品图标的主色/深色（DS 生成图标也会使用这套星级配色），只存在本表并自动派生到物品与 catalog；baseWeight 与 priceWeightExponent 决定「先抽星级，同星再按价格加权」的基础概率。',
      footnote: '规则：恰好 4 行，rarity 只能为 3、4、5、6 且各一行；accent / sub 为 #RRGGBB（小写可接受，保存归一化大写）；baseWeight > 0 的有限数；priceWeightExponent 为 0–2 的有限数（0=同星等概率，0.5=越贵概率越低但温和，1=严格 1/价格）。基础星级概率 = baseWeight / Σ baseWeight（只读）；件数按物品表 rarity 实时统计。两者与物品表「基础概率」均只在幸运=0、普通形态、未触发 5★/6★ 保底时成立，实际还受幸运、形态下限、保底影响。'
    },
    settings: {
      title: '全局配置',
      hint: '全局配置：预期金额 expectedAmount，单位 = 亿（1 亿 = ¥100,000,000；改 5 = 5 亿 = ¥500,000,000）。只接受 1–1000000 的正整数；目标金额（只读）= 预期金额 × 1 亿，随输入实时更新。保存到 game-config.json 顶层第一项 expectedAmount（JSON number），不绑定 localization，改这里只影响全局配置 1 项 diff。',
      footnote: '规则：全局配置恰好 1 行；预期金额 expectedAmount 为正整数（整数、>0、≤1000000；0 / 负数 / 小数 / 非数字 / 空值均校验失败并定位 settings）。目标金额只读派生 = 预期金额 × 100,000,000（¥）；这是解锁结局的目标金额（如 1 亿 = ¥100,000,000，5 亿 = ¥500,000,000）。保存/重载/回退/按表提交/自动 push 走统一框架；未改格与只读目标金额不劫持右键。'
    },
    localization: {
      title: '本地化文本表',
      hint: '',
      footnote: ''
    }
  };
  var LOC_PAGE_TITLE = '本地化文本表';
  // 本地化页仅显示“未被物品/强化/道具表引用”的通用文案；绑定词条已隐藏，由对应表作为唯一编辑入口。
  function isLocRowVisible(usage, key) {
    return (usage[text(key)] || 0) === 0;
  }
  function locHintText(stats) {
    return '本地化共 ' + stats.total + ' 条：仅显示未绑定到三张表的通用界面文案（' + stats.generic + ' 条）；另有 ' + stats.bound +
      ' 条名称 / 描述由物品 / 强化 / 道具表管理，已隐藏，请在对应表修改。类别 zh/en 已迁出 localization，只在「类别表」维护（不在本地化页，也不是绑定词条）。';
  }
  function locFootnoteText(stats) {
    return '规则：key 非空唯一；中文文本非空且全局唯一（不 trim）；English 非空；145 条通用内置 key 不可删除（表内绑定词条由 owning 表拥有，可随行删除/重建）。表内绑定的 ' + stats.bound +
      ' 条已隐藏（由三表管理），本页只显示通用文案；类别本地化不在 localization；新增自定义行自动生成 custom_N，未被引用的可删除。';
  }
  // 共享 key 引用描述（如 同 key 共 2 处引用，如 items[2].name / items[13].name）。
  function sharedInfoFor(refsMap, key) {
    var refs = refsMap[key] || [];
    if (refs.length <= 1) return { count: refs.length, title: '', refs: refs };
    var examples = refs.map(function (r) { return r.table + '[' + r.index + '].' + r.field; });
    return {
      count: refs.length,
      title: '同 key 共 ' + refs.length + ' 处引用，如 ' + examples.slice(0, 3).join(' / ') + (examples.length > 3 ? ' …' : ''),
      refs: refs
    };
  }
  function sharedFootnoteText(state) {
    var refsMap = Core.locRefs(state);
    var parts = [];
    Object.keys(refsMap).forEach(function (k) {
      var refs = refsMap[k];
      if (refs.length > 1) {
        parts.push(k + '（' + refs.map(function (r) { return r.table + '[' + r.index + '].' + r.field; }).join(' / ') + '）');
      }
    });
    if (!parts.length) return '';
    return ' 共享 key：' + parts.join('；') + ' —— 改一处会同步所有引用行（共用同一条 localization 记录）。';
  }

  var els = {};
  var state = null;
  var savedSnapshot = '';
  var loaded = false;
  var loading = false;
  var saving = false;
  var committing = false;
  var pushing = false;
  var commitPreviewTable = null;
  var offline = false;
  var currentTab = 'items';
  var validation = { ok: false, errors: [], bad: {} };
  var serverErrors = [];
  var saveSummary = null;
  var gitInfo = { available: false, reason: '尚未加载', baseline: null, branch: null, head: null, upstream: null, hasUpstream: false, ahead: null };
  var serverInfo = null;
  var diff = { available: false, count: 0, items: [], marks: { items: {}, categories: {}, rarities: {}, upgrades: {}, consumables: {}, settings: {}, localization: {} }, addedRowKeys: [], deletedKeys: [] };
  var locFilter = '';
  var locShownCount = 0;
  var toastTimer = null;
  var ctxTarget = null;
  var rowCtxTarget = null;
  var cellRevertTarget = null;
  var gitTableCtxTarget = null;
  var syncBusy = {};
  var iconBusy = [];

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
  function nf(n) { return Core.nf(n); }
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
    if (s.rarities !== undefined) parts.push('星级 ' + s.rarities);
    parts.push('强化 ' + s.upgrades);
    parts.push('道具 ' + s.consumables);
    parts.push('本地化 ' + s.localizationEntries + ' 条');
    parts.push(nf(s.totalBytes) + ' 字节');
    return parts.join(' · ');
  }

  function defaultCommitMessage() {
    var d = new Date();
    return '配表更新 ' + d.getFullYear() + '-' + pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) + ' ' + pad2(d.getHours()) + ':' + pad2(d.getMinutes());
  }

  function ensureCommitMessage(reset) {
    if (!els.commitMessage) return;
    if (reset || els.commitMessage.value.trim() === '') els.commitMessage.value = defaultCommitMessage();
  }

  // ===================== 状态与提示 =====================

  function isDirty() {
    return !!(loaded && state && Core.stateSnapshot(state) !== savedSnapshot);
  }

  function updateTabCounts() {
    if (!state) return;
    var ls = Core.locStats(state);
    els.countItems.textContent = String(state.items.length);
    if (els.countCategories) els.countCategories.textContent = String((state.categories || []).length);
    if (els.countSettings) els.countSettings.textContent = String((state.settings || []).length);
    if (els.countRarities) els.countRarities.textContent = String(state.rarities.length);
    els.countUpgrades.textContent = String(state.upgrades.length);
    els.countConsumables.textContent = String(state.consumables.length);
    els.countLocalization.textContent = String(ls.generic); // 本地化页只显示通用词条（绑定词条已隐藏）
  }

  function getSelectedCommitTables() {
    if (!els.commitTableList) return [];
    return Array.prototype.map.call(
      els.commitTableList.querySelectorAll('input[type="checkbox"][data-commit-table]:checked'),
      function (cb) { return cb.value; }
    );
  }

  function updatePushControls() {
    if (!els.btnPush) return;
    var g = gitInfo || {};
    var show = !!(loaded && !offline && g.available && g.hasUpstream);
    if (els.gitPushRow) els.gitPushRow.hidden = !show;
    if (!show) { els.btnPush.disabled = true; return; }
    var ahead = (typeof g.ahead === 'number') ? g.ahead : 0;
    var busy = !!(loading || saving || committing || pushing);
    if (pushing) els.btnPush.textContent = '推送中…';
    else if (ahead > 0) els.btnPush.textContent = '推送到远端（待推送 ' + ahead + '）';
    else els.btnPush.textContent = '推送到远端（已同步）';
    els.btnPush.disabled = busy || pushing || ahead <= 0;
    els.btnPush.title = ahead > 0
      ? ('把当前分支 push 到 ' + (g.upstream || 'upstream') + '（不 force、不 pull/rebase）')
      : ('已与 ' + (g.upstream || 'origin') + ' 同步');
    if (els.gitPushState) {
      els.gitPushState.textContent = pushing
        ? '正在推送到远端…'
        : (ahead > 0 ? '本地领先 ' + (g.upstream || 'origin') + ' ' + ahead + ' 个提交，可点按钮重试推送' : '已与 ' + (g.upstream || 'origin') + ' 同步');
    }
  }

  function updateCommitControls() {
    if (!els.btnCommit) return;
    var gitAvailable = !!(gitInfo && gitInfo.available);
    var hasChanges = !!(gitAvailable && diff && diff.available && diff.count > 0);
    var busy = !loaded || offline || loading || saving || committing || pushing;
    if (els.btnOpenCommit) {
      els.btnOpenCommit.disabled = busy || !gitAvailable || !validation.ok || !hasChanges;
      var openTitle = '打开提交弹窗：选择要提交的逻辑表并查看具体更改（提交成功后自动 push 到 origin）';
      if (!gitAvailable) openTitle = '未连接 Git：' + ((gitInfo && gitInfo.reason) || 'Git 不可用');
      else if (!validation.ok) openTitle = '校验未通过，无法提交';
      else if (!hasChanges) openTitle = '与 HEAD 一致，没有可提交的变更';
      else if (committing) openTitle = '正在校验、保存并提交…';
      else if (pushing) openTitle = '正在推送到远端…';
      els.btnOpenCommit.title = openTitle;
    }
    var selected = getSelectedCommitTables();
    var disabled = busy || !gitAvailable || !validation.ok || selected.length === 0;
    els.btnCommit.disabled = disabled;
    els.btnCommit.textContent = committing ? '提交中…' : '提交所选表并推送';
    els.btnCommit.classList.toggle('is-busy', committing);
    var title = '提交所选表并推送到 origin（自动 push，不 force、不 pull/rebase）';
    if (!gitAvailable) title = '未连接 Git：' + ((gitInfo && gitInfo.reason) || 'Git 不可用');
    else if (!validation.ok) title = '校验未通过，无法提交';
    else if (selected.length === 0) title = '请至少勾选一张要提交的逻辑表';
    else if (committing) title = '正在校验、保存并提交…';
    els.btnCommit.title = title;
    if (els.commitMessage) els.commitMessage.disabled = !gitAvailable || committing || pushing;
    if (els.commitTableList) {
      var boxes = els.commitTableList.querySelectorAll('input[data-commit-table]');
      for (var i = 0; i < boxes.length; i++) boxes[i].disabled = committing || pushing;
    }
    updatePushControls();
  }

  function updateStatuses() {
    var badge = els.modeBadge;
    var btnSave = els.btnSave;
    var btnReload = els.btnReload;
    if (els.btnSidebarToggle) els.btnSidebarToggle.disabled = !loaded;

    if (offline) {
      badge.textContent = '离线打开 · 需要本地服务器';
      badge.className = 'badge badge-offline';
      btnSave.disabled = true;
      btnReload.disabled = true;
      updateCommitControls();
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
      updateCommitControls();
      return;
    }

    if (!loaded) {
      badge.textContent = '未连接本地服务器';
      badge.className = 'badge badge-offline';
      btnSave.disabled = true;
      btnReload.disabled = true;
      updateCommitControls();
      return;
    }

    if (pushing) {
      badge.textContent = '正在推送到远端…';
      badge.className = 'badge badge-loading';
    } else if (committing) {
      badge.textContent = '正在提交到 Git…';
      badge.className = 'badge badge-loading';
    } else if (saving) {
      badge.textContent = '正在保存回工程…';
      badge.className = 'badge badge-loading';
    } else if (loading) {
      badge.textContent = '正在重新载入…';
      badge.className = 'badge badge-loading';
    } else {
      badge.textContent = '本地服务器 · 可写回工程';
      badge.className = 'badge badge-ok';
    }

    var ls = Core.locStats(state);
    els.loadState.textContent = '已加载：物品 ' + state.items.length + ' · 类别 ' + state.categories.length + ' · 强化 ' + state.upgrades.length +
      ' · 道具 ' + state.consumables.length + ' · 星级 ' + state.rarities.length + ' · 全局配置 预期金额 ' + Core.expectedAmountValue(state) + ' 亿 · 本地化 ' + ls.total + '（表内 ' + ls.bound + ' / 通用 ' + ls.generic + '）';

    var dirty = isDirty();
    if (pushing || saving || committing) {
      els.dirtyState.textContent = pushing ? '推送中…' : (committing ? '提交中…' : '保存中…');
      els.dirtyState.className = 'status-item status-neutral';
    } else if (dirty) {
      els.dirtyState.textContent = '● 有未保存修改';
      els.dirtyState.className = 'status-item status-dirty';
    } else {
      els.dirtyState.textContent = '与磁盘一致';
      els.dirtyState.className = 'status-item status-saved';
    }

    els.saveSummary.textContent = saveSummary ? formatSummary(saveSummary) : '';

    btnSave.disabled = !!(loading || saving || committing || pushing || !validation.ok || (validation.errors && validation.errors.length));
    btnReload.disabled = !!(loading || saving || committing || pushing);
    btnSave.classList.toggle('is-busy', saving);
    btnSave.textContent = saving ? '保存中…' : '保存回工程';

    document.title = (dirty ? '● ' : '') + '亿万娃娃屋 · 配表工坊';

    if (els.topChangeCount) els.topChangeCount.textContent = (diff && diff.available) ? String(diff.count) : '–';
    updateCommitControls();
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
      '<p>本页面必须通过本地服务器打开：直接用 <code>file://</code> 打开时浏览器不允许写回工程文件，也读不到工程数据与 Git 基线。</p>'
    ].join('');
  }

  function showOffline() {
    offline = true;
    els.loadingPanel.hidden = true;
    els.workspace.hidden = true;
    els.fatalPanel.hidden = false;
    els.fatalPanel.innerHTML = '<h2>请通过本地服务器打开配表工坊</h2>' +
      '<p class="fatal-detail">当前页面是直接以 file:// 打开的，无法读取工程数据、Git 基线或保存回工程。</p>' +
      fatalInstructionsHtml();
    renderSidebar();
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
    renderSidebar();
    updateStatuses();
  }

  // ===================== 加载 / 应用数据 =====================

  var STALE_SERVER_PRICE_MSG = '检测到运行中的配表服务是旧版：它不识别 price_unchanged，保存会把该列丢掉（折扇会从 true 变回 false）。请关闭正在运行 serve.py 的旧窗口/旧进程，重新双击 tools/config-editor/打开配表工坊.cmd（或重新运行 python tools/config-editor/serve.py），再按 Ctrl+F5 刷新页面。为防止丢数据，当前页面已禁止保存/提交。';
  function serverSupportsPriceUnchanged() {
    return !!(serverInfo && Array.isArray(serverInfo.features) && serverInfo.features.indexOf('price_unchanged') >= 0);
  }
  function checkServerCompat() {
    if (serverSupportsPriceUnchanged()) return true;
    showErrorBanner(STALE_SERVER_PRICE_MSG);
    return false;
  }

  function applyLoaded(resp) {
    state = Core.hydrateWorkspace(resp);
    gitInfo = resp.git ? resp.git : { available: false, reason: '未提供 Git 信息', baseline: null, branch: null, head: null };
    serverInfo = resp.server && typeof resp.server === 'object' ? resp.server : null;
    savedSnapshot = Core.stateSnapshot(state);
    serverErrors = [];
    loaded = true;
    loading = false;
    offline = false;
    validation = Core.validateWorkspace(state);
    diff = Core.computeDiff(state, gitInfo);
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
    renderSidebar();

    fetch('/api/data', { cache: 'no-store', headers: { 'Accept': 'application/json' } })
      .then(function (res) {
        return res.json().catch(function () { return {}; }).then(function (body) { return { res: res, body: body }; });
      })
      .then(function (r) {
        if (!r.res.ok || !r.body || !r.body.ok) {
          throw new Error((r.body && r.body.error) || ('HTTP ' + r.res.status));
        }
        applyLoaded(r.body);
        locFilter = '';
        renderAll();
        ensureCommitMessage(false);
        hideErrorBanner();
        if (!checkServerCompat()) showToast('配表服务是旧版：请重启 serve.py 后再保存', 'error');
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
          renderSidebar();
        }
      });
  }

  // ===================== 校验 / 标记 / 侧栏 =====================

  // 绑定到三张表的 localization 条目在本地化页被隐藏：把它的校验错误/侧栏跳转映射到 owning 表单元格（usage 第一处）。
  function owningTargetForLocError(e) {
    if (!e || e.table !== 'localization' || e.index === null || e.index === undefined) return null;
    if (!state || !state.loc || e.index < 0 || e.index >= state.loc.length) return null;
    var entry = state.loc[e.index];
    if (!entry) return null;
    var refs = Core.locRefs(state)[entry.key] || [];
    if (!refs.length) return null;
    var ref = refs[0];
    var pairs = Core.EN_PAIRS_BY_TABLE[ref.table] || [];
    var pair = null;
    for (var i = 0; i < pairs.length; i++) if (pairs[i].keyField === ref.keyField) { pair = pairs[i]; break; }
    var field = ref.field;
    if (pair && e.field === 'en') field = pair.enField;
    return { table: ref.table, index: ref.index, field: field, ref: ref };
  }
  function mapError(e) {
    var t = owningTargetForLocError(e);
    if (!t) return e;
    return { table: t.table, index: t.index, field: t.field, message: e.message, mappedFrom: 'localization', ownerRef: t.ref };
  }
  function addMappedBad(bad, errs) {
    (errs || []).forEach(function (e) {
      var t = owningTargetForLocError(e);
      if (!t) return;
      if (!bad[t.table]) bad[t.table] = {};
      if (!bad[t.table][t.index]) bad[t.table][t.index] = {};
      if (t.field) bad[t.table][t.index][t.field] = true;
    });
  }

  function currentBad() {
    var base = validation.bad || {};
    var out = { items: {}, categories: {}, rarities: {}, upgrades: {}, consumables: {}, settings: {}, localization: {} };
    Object.keys(out).forEach(function (t) {
      if (base[t]) Object.keys(base[t]).forEach(function (idx) { out[t][idx] = Object.assign({}, base[t][idx]); });
    });
    (serverErrors || []).forEach(function (e) {
      if (e && e.table && out[e.table] && e.index !== null && e.index !== undefined && e.field) {
        if (!out[e.table][e.index]) out[e.table][e.index] = {};
        out[e.table][e.index][e.field] = true;
      }
    });
    // 隐藏的绑定词条校验错误 → 同时标红 owning 表单元格（点击跳转同口径）。
    addMappedBad(out, validation.errors);
    addMappedBad(out, serverErrors);
    return out;
  }

  // 同时应用：校验错误标红、相对 HEAD 的未提交高亮、新增本地化行整行高亮。
  function applyMarks() {
    if (!els.tableHost) return;
    var bad = currentBad();
    var dm = (diff && diff.marks) || { items: {}, categories: {}, rarities: {}, upgrades: {}, consumables: {}, settings: {}, localization: {} };
    var nodes = els.tableHost.querySelectorAll('[data-table][data-index][data-field]');
    for (var i = 0; i < nodes.length; i++) {
      var n = nodes[i];
      var t = n.dataset.table;
      var idx = n.dataset.index;
      var f = n.dataset.field;
      var isBad = !!(bad[t] && bad[t][idx] && bad[t][idx][f]);
      var isUncommitted = !!(dm[t] && dm[t][idx] && dm[t][idx][f]);
      n.classList.toggle('is-invalid', isBad);
      if (isBad) n.setAttribute('aria-invalid', 'true'); else n.removeAttribute('aria-invalid');
      n.classList.toggle('is-uncommitted', isUncommitted);
      if (isUncommitted) n.setAttribute('data-uncommitted', '1'); else n.removeAttribute('data-uncommitted');
    }
    var rowEls = els.tableHost.querySelectorAll('tr[data-loc-row]');
    for (var j = 0; j < rowEls.length; j++) {
      var tr = rowEls[j];
      var rowIdx = parseInt(tr.dataset.locRow, 10);
      var entry = state && state.loc && state.loc[rowIdx];
      var added = !!(entry && diff && diff.addedRowKeys && diff.addedRowKeys.indexOf(entry.key) >= 0);
      tr.classList.toggle('is-uncommitted-row', added);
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
      var target = mapError(e);
      var clickable = !!(target && target.table && TAB_META[target.table]);
      if (!clickable) return '<li class="validation-item"><span class="validation-text">' + esc(msg) + '</span></li>';
      var idxAttr = (target.index === null || target.index === undefined) ? '' : String(target.index);
      var ownerTitle = target.mappedFrom === 'localization'
        ? '该本地化词条绑定在' + TABLE_NAMES[target.table] + '第 ' + (target.index + 1) + ' 行（' + target.table + '[' + target.index + '].' + target.field + '）；点击跳转到对应表单元格'
        : '点击跳转到对应单元格';
      return '<li class="validation-item"><button type="button" class="validation-link" data-err-table="' + esc(target.table) +
        '" data-err-index="' + esc(idxAttr) + '" data-err-field="' + esc(target.field || '') +
        '" title="' + esc(ownerTitle) + '">' + esc(msg) + '</button></li>';
    }).join('');
  }

  // 跳转到某个单元格（切页签 / 清筛选 / 滚动 / 聚焦 / 短暂高亮）。
  function revealCell(table, indexStr, field) {
    if (!state || !TAB_META[table]) return false;
    if (table === 'localization' && locFilter) {
      locFilter = '';
      if (currentTab === 'localization') renderCurrentTab(false);
    }
    if (currentTab !== table) switchTab(table);
    var index = (indexStr === '' || indexStr === undefined || indexStr === null) ? null : Number(indexStr);
    var target = null;
    if (index !== null && !isNaN(index)) {
      if (field) target = els.tableHost.querySelector('[data-table="' + table + '"][data-index="' + index + '"][data-field="' + field + '"]');
      if (!target) target = els.tableHost.querySelector('[data-table="' + table + '"][data-index="' + index + '"]');
    }
    if (target) {
      if (target.scrollIntoView) target.scrollIntoView({ block: 'center', inline: 'center' });
      try { target.focus({ preventScroll: true }); } catch (e2) { target.focus(); }
      target.classList.remove('flash-target');
      void target.offsetWidth;
      target.classList.add('flash-target');
      setTimeout(function () { target.classList.remove('flash-target'); }, 1900);
      return true;
    }
    els.tableScroll.scrollTop = 0;
    els.tableScroll.scrollLeft = 0;
    return false;
  }

  function focusError(table, indexStr, field) {
    var idx = (indexStr === '' || indexStr === undefined || indexStr === null) ? null : Number(indexStr);
    var mapped = mapError({ table: table, index: idx, field: field });
    revealCell(mapped.table, (mapped.index === null || mapped.index === undefined) ? '' : String(mapped.index), mapped.field);
  }

  // 侧栏跳转：绑定词的 localization diff 映射到 owning 表单元格（不再跳到已隐藏行）；已删除行给出提示。
  function jumpToDiff(table, indexStr, field) {
    if (!table) return;
    if (table === 'localization') {
      var idx = (indexStr === '' || indexStr === undefined || indexStr === null) ? null : Number(indexStr);
      var entry = (idx !== null && state && state.loc && state.loc[idx]) ? state.loc[idx] : null;
      if (entry) {
        var refs = Core.locRefs(state)[entry.key] || [];
        if (refs.length) {
          var ref = refs[0];
          var pairs = Core.EN_PAIRS_BY_TABLE[ref.table] || [];
          var pair = null;
          for (var i = 0; i < pairs.length; i++) if (pairs[i].keyField === ref.keyField) { pair = pairs[i]; break; }
          var targetField = (field === 'en' && pair) ? pair.enField : ref.field;
          revealCell(ref.table, ref.index, targetField);
          showToast('该词条由' + TABLE_NAMES[ref.table] + '管理（' + ref.table + '[' + ref.index + '].' + ref.field + '），已跳转到对应单元格；本地化页只显示通用文案', '');
          return;
        }
        revealCell('localization', idx, field);
        return;
      }
      showToast('这条词条在 HEAD 中存在、当前已删除，没有可跳转的单元格', '');
      return;
    }
    revealCell(table, indexStr, field);
  }

  function logicalGroupsNow() {
    if (!state) return { available: false, count: 0, groups: [] };
    return Core.groupDiff(state, gitInfo, diff);
  }

  function formatDiffValue(it, value) {
    if (value === null || value === undefined) return '（不存在）';
    if (it && it.field === 'categoryId') {
      var cname = categoryDisplayById(value);
      return cname ? String(cname) : '（空）';
    }
    var s = String(value);
    if (it && it.field === 'icon') {
      if (s === '') return '（无 icon，使用 glyph 图集）';
      var bytes = Math.max(0, Math.round((s.length - Core.ICON_PREFIX.length) * 3 / 4));
      return '自定义图标 PNG · 约 ' + bytes + ' 字节';
    }
    if (s === '') return '（空）';
    var limit = 120;
    if (s.length > limit) return s.slice(0, limit) + '…（共 ' + s.length + ' 字符）';
    return s;
  }

  function diffCellTitle(cell, value) {
    if (value === null || value === undefined) return '';
    if (cell && cell.field === 'icon') return formatDiffValue(cell, value);
    if (cell && cell.field === 'categoryId') return categoryDisplayById(value) || String(value);
    return String(value);
  }

  function renderCommitDiffCellHtml(cell) {
    var kind = cell.kind || 'changed';
    var oldRaw = formatDiffValue(cell, cell.oldValue);
    var newRaw = formatDiffValue(cell, cell.newValue);
    var oldTitle = esc(diffCellTitle(cell, cell.oldValue));
    var newTitle = esc(diffCellTitle(cell, cell.newValue));
    if (kind === 'added') {
      return '<div class="commit-diff-new" title="' + newTitle + '">' + esc(newRaw) + '</div>';
    }
    if (kind === 'deleted') {
      return '<div class="commit-diff-old" title="' + oldTitle + '"><span class="commit-diff-old-tag">旧：</span>' + esc(oldRaw) + '</div>' +
        '<div class="commit-diff-deleted-note">已删除</div>';
    }
    return '<div class="commit-diff-new" title="' + newTitle + '">' + esc(newRaw) + '</div>' +
      '<div class="commit-diff-old" title="' + oldTitle + '"><span class="commit-diff-old-tag">旧：</span>' + esc(oldRaw) + '</div>';
  }

  // DT 风格差异网格：一行 = 一条原生变更记录（按稳定行键聚合），列 = 该表改动过的原生列并集。
  function renderCommitDiffGrid(g) {
    if (!g) return '';
    if (!g.rows.length) return '<p class="commit-diff-empty">该表只有绑定本地化变更，随表提交；没有原生字段网格。</p>';
    var html = '<table class="commit-diff-table" data-diff-table="' + esc(g.id) + '"><thead><tr>' +
      '<th scope="col" class="commit-diff-idcol">变更行</th>' +
      g.columns.map(function (c) {
        return '<th scope="col" class="commit-diff-col" data-field="' + esc(c.field) + '" title="' + esc(c.label) + '">' + esc(c.label) + '</th>';
      }).join('') + '</tr></thead><tbody>';
    g.rows.forEach(function (row) {
      var kind = row.kind || 'changed';
      var kindLabel = kind === 'added' ? '新增' : (kind === 'deleted' ? '删除' : '修改');
      html += '<tr class="commit-diff-row kind-' + esc(kind) + '" data-diff-table="' + esc(g.id) + '" data-diff-row-key="' + esc(row.key) + '" data-diff-kind="' + esc(kind) + '">' +
        '<th scope="row" class="commit-diff-idcol"><span class="commit-diff-kind kind-' + esc(kind) + '">' + kindLabel + '</span>' +
        '<span class="commit-diff-rowlabel" title="' + esc(row.rowLabel) + '">' + esc(row.rowLabel) + '</span></th>';
      var byField = {};
      row.cells.forEach(function (cell) { byField[cell.field] = cell; });
      g.columns.forEach(function (c) {
        var cell = byField[c.field];
        if (!cell) {
          html += '<td class="commit-diff-cell is-empty" data-field="' + esc(c.field) + '"><span class="commit-diff-dash">—</span></td>';
          return;
        }
        html += '<td class="commit-diff-cell kind-' + esc(cell.kind || kind) + '" data-field="' + esc(c.field) + '" data-diff-kind="' + esc(cell.kind || kind) + '">' + renderCommitDiffCellHtml(cell) + '</td>';
      });
      html += '</tr>';
    });
    html += '</tbody></table>';
    return html;
  }

  function commitGroupsWithChanges() {
    if (!state) return [];
    var rows = Core.diffRows(state, gitInfo, diff);
    return (rows && rows.groups ? rows.groups : []).filter(function (g) { return g.count > 0; });
  }

  function updateCommitPreviewHighlight() {
    if (!els.commitTableList) return;
    var items = els.commitTableList.querySelectorAll('.commit-table-item');
    for (var i = 0; i < items.length; i++) {
      var active = items[i].getAttribute('data-commit-group') === commitPreviewTable;
      items[i].classList.toggle('is-preview', active);
      var btn = items[i].querySelector('[data-commit-preview]');
      if (btn) { if (active) btn.setAttribute('aria-current', 'true'); else btn.removeAttribute('aria-current'); }
    }
  }

  function renderCommitDiffPreview(groupsArg) {
    var groups = groupsArg || commitGroupsWithChanges();
    if (!groups.length) {
      commitPreviewTable = null;
      if (els.commitDiffTitle) els.commitDiffTitle.textContent = '—';
      if (els.commitDiffSummary) { els.commitDiffSummary.textContent = ''; els.commitDiffSummary.setAttribute('data-row-count', '0'); els.commitDiffSummary.setAttribute('data-col-count', '0'); }
      if (els.commitDiffNote) { els.commitDiffNote.textContent = ''; els.commitDiffNote.setAttribute('data-bound-count', '0'); }
      if (els.commitDiffGrid) els.commitDiffGrid.innerHTML = '';
      updateCommitPreviewHighlight();
      return;
    }
    var g = null;
    for (var i = 0; i < groups.length; i++) if (groups[i].id === commitPreviewTable) { g = groups[i]; break; }
    if (!g) { g = groups[0]; commitPreviewTable = g.id; }
    if (els.commitDiffTitle) els.commitDiffTitle.textContent = g.label;
    if (els.commitDiffSummary) {
      els.commitDiffSummary.textContent = g.rowCount + ' 行 · ' + g.colCount + ' 列';
      els.commitDiffSummary.setAttribute('data-row-count', String(g.rowCount));
      els.commitDiffSummary.setAttribute('data-col-count', String(g.colCount));
    }
    if (els.commitDiffNote) {
      els.commitDiffNote.textContent = g.boundCount > 0
        ? ('另有 ' + g.boundCount + ' 个绑定本地化格随表提交（不在网格重复显示）')
        : (g.note || '');
      els.commitDiffNote.setAttribute('data-bound-count', String(g.boundCount));
    }
    if (els.commitDiffGrid) els.commitDiffGrid.innerHTML = renderCommitDiffGrid(g);
    updateCommitPreviewHighlight();
  }

  function renderCommitTableList(groups) {
    if (!els.commitTableList) return;
    els.commitTableList.innerHTML = groups.map(function (g) {
      return '<div class="commit-table-item" data-commit-group="' + esc(g.id) + '">' +
        '<input type="checkbox" class="commit-table-checkbox" data-commit-table="' + esc(g.id) + '" value="' + esc(g.id) + '" checked aria-label="提交' + esc(g.label) + '">' +
        '<button type="button" class="commit-table-btn" data-commit-preview="' + esc(g.id) + '" title="点击切换右侧差异预览：' + esc(g.label) + '">' +
        '<span class="commit-table-name">' + esc(g.label) + '</span>' +
        '<span class="commit-table-count">' + g.rowCount + ' 行 · ' + g.colCount + ' 列</span>' +
        '</button></div>';
    }).join('');
    if (els.commitTableCount) els.commitTableCount.textContent = groups.length ? ('共 ' + groups.length + ' 张有变更') : '';
    updateCommitPreviewHighlight();
  }

  function renderCommitModal() {
    if (!els.commitTableList) return;
    var groups = commitGroupsWithChanges();
    var exists = false;
    for (var i = 0; i < groups.length; i++) if (groups[i].id === commitPreviewTable) exists = true;
    if (!exists) commitPreviewTable = groups.length ? groups[0].id : null;
    renderCommitTableList(groups);
    renderCommitDiffPreview(groups);
    setCommitError('');
    updateCommitControls();
  }

  function setCommitPreview(id) {
    if (!state) return;
    var groups = commitGroupsWithChanges();
    var ok = false;
    for (var i = 0; i < groups.length; i++) if (groups[i].id === id) { ok = true; break; }
    if (!ok) return;
    commitPreviewTable = id;
    renderCommitDiffPreview(groups);
  }

  function setCommitError(message) {
    if (!els.commitError) return;
    els.commitError.textContent = message || '';
    els.commitError.hidden = !message;
  }

  function openCommitModal() {
    if (!state || !loaded || committing || saving || loading || pushing) return;
    if (!gitInfo || !gitInfo.available) { showToast('未连接 Git，无法提交', 'error'); return; }
    if (!validation.ok) {
      showErrorBanner('校验未通过：' + validation.errors.length + ' 项问题，无法提交（未写入、未提交）。');
      showToast('校验未通过，无法提交', 'error');
      return;
    }
    if (!diff || !diff.available || diff.count === 0) {
      showToast('没有可提交的配表变更（与 HEAD 一致）', 'error');
      return;
    }
    ensureCommitMessage(false);
    commitPreviewTable = null;
    renderCommitModal();
    els.commitModal.hidden = false;
    hideCtxMenu();
    hideRowCtxMenu();
    hideCellRevertMenu();
    hideGitTableCtxMenu();
    updateCommitControls();
    setTimeout(function () {
      if (els.commitMessage && !els.commitMessage.disabled) els.commitMessage.focus();
    }, 30);
  }

  function closeCommitModal() {
    if (!els.commitModal || els.commitModal.hidden || committing) return;
    els.commitModal.hidden = true;
    setCommitError('');
    updateCommitControls();
  }

  function renderSidebar() {
    if (!els.gitSidebar) return;
    var gitAvailable = !!(gitInfo && gitInfo.available);
    var count = (diff && diff.available) ? diff.count : null;
    els.gitChangeCount.textContent = count === null ? '–' : String(count);
    els.topChangeCount.textContent = count === null ? '–' : String(count);
    els.btnSidebarToggle.disabled = !loaded;
    els.btnSidebarToggle.setAttribute('aria-expanded', els.appShell.classList.contains('sidebar-collapsed') ? 'false' : 'true');

    if (!gitAvailable) {
      var reason = !loaded ? '尚未载入配表数据' : (gitInfo && gitInfo.reason ? gitInfo.reason : 'Git 不可用');
      els.gitBranch.textContent = (gitInfo && gitInfo.branch) || '—';
      els.gitHead.textContent = (gitInfo && gitInfo.head && gitInfo.head.short) ? '@' + gitInfo.head.short : '—';
      els.gitHead.title = (gitInfo && gitInfo.head && gitInfo.head.hash) || '';
      els.gitNotice.hidden = false;
      els.gitNotice.textContent = '未连接 Git：' + reason + '。本地修改对比与提交暂不可用（编辑 / 保存仍正常）。';
      els.gitDiffWrap.hidden = true;
      els.gitTableList.innerHTML = '';
      els.gitEmpty.hidden = true;
      updateCommitControls();
      return;
    }

    els.gitNotice.hidden = true;
    var br = gitInfo.branch || '—';
    if (br === 'HEAD') br = 'detached HEAD';
    els.gitBranch.textContent = br;
    els.gitBranch.title = '当前分支';
    els.gitHead.textContent = '@' + ((gitInfo.head && gitInfo.head.short) || '???????');
    els.gitHead.title = gitInfo.head ? (gitInfo.head.hash + '\n' + (gitInfo.head.message || '')) : '';
    els.gitDiffWrap.hidden = false;

    var c = (diff && diff.available) ? diff.count : 0;
    if (c === 0) {
      els.gitEmpty.hidden = false;
      els.gitEmpty.textContent = '与 HEAD 一致';
      els.gitTableList.innerHTML = '';
    } else {
      els.gitEmpty.hidden = true;
      var lg = logicalGroupsNow();
      els.gitTableList.innerHTML = lg.groups.filter(function (g) { return g.count > 0; }).map(function (g) {
        return '<li class="git-table-item"><button type="button" class="git-table-btn" data-git-table="' + esc(g.id) +
          '" title="切换到' + esc(g.label) + '页签"><span class="git-table-name">' + esc(g.label) + '</span>' +
          '<span class="git-table-count" data-git-count="' + esc(g.id) + '">' + g.count + '</span></button></li>';
      }).join('');
    }
    updateCommitControls();
  }

  function recompute() {
    if (!state) return;
    serverErrors = [];
    validation = Core.validateWorkspace(state);
    diff = Core.computeDiff(state, gitInfo);
    updateTabCounts();
    renderValidation();
    renderSidebar();
    applyMarks();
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
    if (opts.readOnly) attrs += ' readonly';
    if (opts.disabled) attrs += ' disabled';
    if (opts.title) attrs += ' title="' + esc(opts.title) + '"';
    if (opts.sharedCount) attrs += ' data-shared-count="' + opts.sharedCount + '"';
    if (opts.placeholder) attrs += ' placeholder="' + esc(opts.placeholder) + '"';
    if (opts.type) attrs += ' type="' + esc(opts.type) + '"';
    if (opts.min !== undefined) attrs += ' min="' + esc(opts.min) + '"';
    if (opts.step !== undefined) attrs += ' step="' + esc(opts.step) + '"';
    var v = value === null || value === undefined ? '' : String(value);
    var label = TABLE_NAMES[table] + '第 ' + (i + 1) + ' 行 ' + (opts.label || field);
    return '<input type="' + (opts.type || 'text') + '" class="' + cls.join(' ') + '"' + attrs + ' value="' + esc(v) +
      '" aria-label="' + esc(label) + '" autocomplete="off" spellcheck="false">';
  }

  function textareaHtml(table, i, field, value, opts) {
    opts = opts || {};
    var attrs = ' data-table="' + table + '" data-index="' + i + '" data-field="' + field + '"';
    if (opts.commit === 'change') attrs += ' data-commit="change"';
    if (opts.readOnly) attrs += ' readonly';
    if (opts.disabled) attrs += ' disabled';
    if (opts.title) attrs += ' title="' + esc(opts.title) + '"';
    if (opts.sharedCount) attrs += ' data-shared-count="' + opts.sharedCount + '"';
    if (opts.placeholder) attrs += ' placeholder="' + esc(opts.placeholder) + '"';
    var v = value === null || value === undefined ? '' : String(value);
    var label = TABLE_NAMES[table] + '第 ' + (i + 1) + ' 行 ' + (opts.label || field);
    return '<textarea rows="1" class="cell-textarea"' + attrs + ' aria-label="' + esc(label) + '" spellcheck="false">' + esc(v) + '</textarea>';
  }

  // English 单元格：输入/文本域 + 小同步按钮（title=「按中文同步英文」）；默认值来自绑定 key 的 localization.en。
  // opts.rawValue 用于类别表：直接显示 row.en（不查 localization，也不禁用）；其它表不传该选项，行为不变。
  function enCellHtml(table, i, key, enField, label, opts) {
    opts = opts || {};
    var rawMode = Object.prototype.hasOwnProperty.call(opts, 'rawValue');
    var entry = (key !== null && key !== undefined) ? Core.getEntryByKey(state, key) : null;
    var en = rawMode ? text(opts.rawValue) : (entry ? text(entry.en) : '');
    var disabled = rawMode ? false : !entry;
    var base = {
      disabled: disabled,
      label: label,
      title: opts.title || '',
      sharedCount: opts.sharedCount || 0,
      placeholder: disabled ? '未绑定本地化词条' : (en.trim() === '' ? '缺少英文，请填写' : '')
    };
    var inner = opts.textarea ? textareaHtml(table, i, enField, en, base) : inputHtml(table, i, enField, en, base);
    return '<div class="en-cell" data-en-sync="1" data-en-table="' + table + '" data-en-index="' + i + '" data-en-field="' + enField + '">' +
      inner +
      '<button type="button" class="sync-btn" data-action="sync-en" data-sync-table="' + table + '" data-sync-index="' + i + '" data-sync-field="' + enField +
      '" title="按中文同步英文" aria-label="按中文同步英文">↻</button>' +
      '</div>';
  }

  function glyphPreviewInfo(glyph) {
    var map = state.glyphMap || Core.DEFAULT_GLYPH_MAP;
    var info = Core.glyphInfo(state, glyph);
    if (!info.known) {
      return { cls: ' is-unknown', style: '', title: 'glyph: ' + (glyph || '（空）') + '（非图集键 · 占位/待生成图标；glyph 不是文件名）' };
    }
    var x = (info.index % map.columns) * PREVIEW_PX;
    var y = Math.floor(info.index / map.columns) * PREVIEW_PX;
    var url = String(map.atlasUrl || '/api/atlas.png').replace(/"/g, '%22');
    return {
      cls: '',
      style: ' style="background-image:url(\'' + esc(url) + '\');background-size:' + (map.columns * PREVIEW_PX) + 'px ' +
        (map.rows * PREVIEW_PX) + 'px;background-position:-' + x + 'px -' + y + 'px"',
      title: 'glyph: ' + glyph
    };
  }

  function glyphPreviewHtml(i, row) {
    var glyph = row.glyph;
    if (text(row.icon) !== '') {
      return '<img class="glyph-preview is-custom" data-glyph-preview data-index="' + i + '" src="' + esc(row.icon) +
        '" alt="自定义图标预览：' + esc(Core.getZhForKey(state, row.nameKey) || row.id) + '" title="自定义图标（deepseek-flash 生成，384×384 PNG）" width="40" height="40">';
    }
    var s = glyphPreviewInfo(glyph);
    return '<div class="glyph-preview' + s.cls + '" data-glyph-preview data-index="' + i + '" role="img" aria-label="图标预览：' + esc(glyph || '未知') +
      '"' + s.style + ' title="' + esc(s.title) + '"></div>';
  }

  function glyphCellHtml(i, row) {
    var glyph = row.glyph;
    var busy = iconBusy.indexOf(row) >= 0;
    var hasIcon = text(row.icon) !== '';
    return '<div class="glyph-cell">' +
      glyphPreviewHtml(i, row) +
      inputHtml('items', i, 'glyph', glyph, { code: true, label: 'glyph' }) +
      '<div class="glyph-actions">' +
      '<button type="button" class="glyph-btn" data-action="generate-icon" data-index="' + i + '"' + (busy ? ' disabled' : '') +
      ' title="用该行当前中文字段 / 星级 / glyph / 星级配色调用 deepseek-flash 生成 384 PNG 图标（约 2–4 分钟）">' + (busy ? '生成中…' : 'DS 生成图标') + '</button>' +
      '<button type="button" class="glyph-btn" data-action="clear-icon" data-index="' + i + '"' + (hasIcon && !busy ? '' : ' disabled') +
      ' title="清除自定义 icon，恢复 glyph 图集预览">恢复图集</button>' +
      '</div>' +
      (busy ? '<span class="glyph-status" data-icon-status="' + i + '">deepseek-flash 正在画，约 2–4 分钟…</span>' : '') +
      '</div>';
  }

  function categoryDisplayById(id) {
    if (id === null || id === undefined) return '';
    var k = text(id);
    if (k === '') return '';
    var c = Core.getCategoryById(state, k);
    if (c) return text(c.zh) || k;
    var baseCats = (gitInfo && gitInfo.baseline && gitInfo.baseline.config && Array.isArray(gitInfo.baseline.config.categories)) ? gitInfo.baseline.config.categories : [];
    for (var i = 0; i < baseCats.length; i++) if (text(baseCats[i].id) === k) return text(baseCats[i].zh) || k;
    return k;
  }

  function categorySelectHtml(i, row) {
    var cur = text(row.categoryId);
    var list = state.categories || [];
    var html = '<select class="cell-input category-select" data-table="items" data-index="' + i + '" data-field="categoryId" aria-label="类别（从类别表选择）" title="类别：从「类别表」选择 categoryId（选项显示类别中文 · English）；改这里即改 item.categoryId，不修改 localization">';
    var found = false;
    list.forEach(function (c) {
      var cid = text(c.id);
      if (cid === cur) found = true;
      html += '<option value="' + esc(cid) + '"' + (cid === cur ? ' selected' : '') + '>' + esc(text(c.zh)) + ' · ' + esc(text(c.en)) + '</option>';
    });
    if (cur && !found) html += '<option value="' + esc(cur) + '" selected>' + esc(categoryDisplayById(cur) || cur) + '（类别表找不到）</option>';
    html += '</select>';
    return html;
  }

  // price_unchanged 布尔列：true = 成交价固定为 basePrice，不受任何强化/竞价影响；默认 false。
  function priceUnchangedSelectHtml(i, row) {
    var v = row.price_unchanged;
    var cur = v === true || v === 1 || v === '1' || text(v).toLowerCase() === 'true';
    return '<select class="cell-input category-select" data-table="items" data-index="' + i + '" data-field="price_unchanged" data-commit="change" aria-label="price_unchanged 价格不变" title="price_unchanged：默认 false；true 时成交价格永远等于 basePrice，不受强化/竞价影响">' +
      '<option value="false"' + (!cur ? ' selected' : '') + '>false</option>' +
      '<option value="true"' + (cur ? ' selected' : '') + '>true</option></select>';
  }

  function buildItemsTable() {
    var pm = Core.probabilityModel(state);
    var cols = [
      { label: '#', w: 40 },
      { label: 'id', w: 82, title: '物品 id：唯一非空；建议保留原 id，避免影响旧存档图鉴' },
      { label: '星级', w: 62, title: '3–6 的整数；每个星级至少 1 件' },
      { label: '中文名', w: 148, title: '绑定 key 的 localization.zh；改这里会更新该 key 的 zh（key 不变）并同步所有引用' },
      { label: 'English name', w: 196, title: '绑定 key 的 localization.en；↻ 或右键可按中文同步英文' },
      { label: '类别', w: 205, title: '类别下拉：从「类别表」按 categoryId 选择；只维护类别表，本表不编辑类别文本，也不产生类别本地化词条' },
      { label: '固定价值 basePrice', w: 100, title: '正整数；相邻星级价格带不重叠：3★ < 4★ < 5★ < 6★' },
      { label: 'price_unchanged', w: 126, title: '价格不变开关：默认 false；为 true 时成交价格永远等于固定价值 basePrice，不受售价倍率/富豪竞价等任何强化影响（当前仅折扇为 true）' },
      { label: '基础概率', w: 92, title: ITEM_PROB_TITLE },
      { label: '中文描述', w: 334, title: '绑定 key 的 localization.zh' },
      { label: 'English description', w: 352, title: '绑定 key 的 localization.en；可 ↻ 按中文同步' },
      { label: 'glyph（含预览）', w: 236, title: 'glyph = 图集键 / 唯一占位名（不是文件名，非空任意文本均可）；新增行自动生成 custom_icon_N 唯一占位。无自定义 icon 时 40px 预览来自 8×6 图集 Treasures.png；非图集键显示「待生成图标」占位；有 icon（catalog.json 内嵌 data URL，无单独文件）时显示 deepseek-flash 生成的 384 PNG' },
      { label: '操作', w: 74, title: '删除任意物品（原 48 件与新增物品一致）；删除时只清理它独占的绑定本地化词条（共享 key 保留）' }
    ];
    var layout = colHeader(cols);
    var refsMap = Core.locRefs(state);
    var rows = state.items.map(function (row, i) {
      var nameKey = row.nameKey;
      var descKey = row.descKey;
      var sn = sharedInfoFor(refsMap, nameKey);
      var sd = sharedInfoFor(refsMap, descKey);
      var prob = pm.items[i] ? pm.items[i].probability : null;
      return '<tr>' +
        '<td class="row-num" data-row-num="' + i + '" title="右键：删除该行 / 插入下一行 / 插入到最后一行">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('items', i, 'id', row.id, { code: true, label: 'id' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'rarity', row.rarity, { numeric: true, label: '星级 rarity' }) + '</td>' +
        '<td>' + inputHtml('items', i, 'name', Core.getZhForKey(state, nameKey), { commit: 'change', label: '中文名', title: sn.title, sharedCount: sn.count > 1 ? sn.count : 0 }) + '</td>' +
        '<td>' + enCellHtml('items', i, nameKey, 'nameEn', 'English name', { title: sn.title, sharedCount: sn.count > 1 ? sn.count : 0 }) + '</td>' +
        '<td>' + categorySelectHtml(i, row) + '</td>' +
        '<td>' + inputHtml('items', i, 'basePrice', row.basePrice, { numeric: true, label: '固定价值 basePrice' }) + '</td>' +
        '<td>' + priceUnchangedSelectHtml(i, row) + '</td>' +
        '<td class="prob-cell"><span class="prob-value" data-item-prob="' + i + '" title="' + esc(ITEM_PROB_TITLE) + '">' + esc(Core.formatProbability(prob)) + '</span></td>' +
        '<td>' + textareaHtml('items', i, 'desc', Core.getZhForKey(state, descKey), { commit: 'change', label: '中文描述', title: sd.title, sharedCount: sd.count > 1 ? sd.count : 0 }) + '</td>' +
        '<td>' + enCellHtml('items', i, descKey, 'descEn', 'English description', { textarea: true, title: sd.title, sharedCount: sd.count > 1 ? sd.count : 0 }) + '</td>' +
        '<td>' + glyphCellHtml(i, row) + '</td>' +
        '<td class="loc-action-cell"><button type="button" class="row-btn" data-action="delete-item" data-index="' + i + '" title="删除该物品，并清理它独占的绑定本地化词条（共享 key 保留）">删除</button></td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-items" data-grid="items" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  // 类别表：类别本地化唯一入口（id 只读；zh 唯一且非空；en 非空；使用件数只读；未使用可删）。
  function buildCategoriesTable() {
    var usage = Core.categoryUsage(state);
    var cols = [
      { label: '#', w: 40 },
      { label: 'id（只读）', w: 96, title: '类别稳定 id；既有 cat_001… 只读，不可新增/删除 id；新建自动取最小未用 cat_NNN' },
      { label: '中文名 zh', w: 240, title: '类别中文显示名：非空且唯一（不要重复建同名类别，物品表直接按类别下拉选它）；改这里所有引用该类的物品显示与 catalog category 同步变化，diff 归类别表' },
      { label: 'English name en', w: 280, title: '类别 English name：非空；↻ 或右键可按中文同步英文（翻译记忆 / deepseek-flash，只写类别表，不写 localization）' },
      { label: '使用件数（只读）', w: 112, title: '按物品表 categoryId 实时统计；>0 不能删除' },
      { label: '操作', w: 78, title: '删除仅未使用的类别；仍被 N 件物品使用会拦截并提示' }
    ];
    var layout = colHeader(cols);
    var rows = state.categories.map(function (row, i) {
      var used = usage[text(row.id)] || 0;
      var delTitle = used > 0 ? ('仍被 ' + used + ' 件物品使用，不能删除') : '删除该未使用类别';
      return '<tr data-category-row="' + i + '">' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('categories', i, 'id', row.id, { code: true, readOnly: true, label: 'id（只读）' }) + '</td>' +
        '<td>' + inputHtml('categories', i, 'zh', row.zh, { commit: 'change', label: '中文名 zh' }) + '</td>' +
        '<td>' + enCellHtml('categories', i, null, 'en', 'English name en', { rawValue: row.en, title: '类别 English name：非空；右键可按中文同步英文 / 有修改时可回退' }) + '</td>' +
        '<td class="count-cell"><span data-category-usage="' + i + '">' + used + '</span></td>' +
        '<td class="loc-action-cell"><button type="button" class="row-btn" data-action="delete-category" data-index="' + i + '"' + (used > 0 ? ' disabled' : '') + ' title="' + esc(delTitle) + '">删除</button></td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-categories" data-grid="categories" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  // 星级表：4 行固定（rarity 只读），accent/sub/baseWeight/priceWeightExponent 可编辑；
  // 「基础星级概率」「件数」只读、实时刷新。accent/sub 自动派生到物品表与 catalog（本表是唯一编辑入口）。
  // 全局配置：预期金额 expectedAmount（单位亿，正整数 1–1000000）；目标金额只读派生 = 预期金额 × 1 亿。
  function formatGoalMoney(value) {
    var n = Core.toInt(value);
    if (!Number.isSafeInteger(n) || n < 1 || n > 1000000) return '—';
    return '¥' + String(n * 100000000).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  }
  function updateGoalPreview() {
    if (!els || !els.tableHost) return;
    var node = els.tableHost.querySelector('[data-goal-target]');
    if (!node || !state || !state.settings || !state.settings[0]) return;
    node.textContent = formatGoalMoney(state.settings[0].expectedAmount);
  }
  function buildSettingsTable() {
    var val = state.settings && state.settings[0] ? state.settings[0].expectedAmount : 1;
    var cols = [
      { label: '#', w: 40 },
      { label: '配置项', w: 150 },
      { label: '预期金额（亿）', w: 180, title: '单位：亿；1 亿 = ¥100,000,000；允许 1–1000000 的正整数（改 5 = 5 亿）' },
      { label: '目标金额（只读）', w: 190, title: '只读派生：预期金额 × 1 亿（¥）；随预期金额输入实时更新' },
      { label: '说明', w: 520 }
    ];
    var layout = colHeader(cols);
    var row = '<tr data-settings-row="0">' +
      '<td class="row-num">1</td>' +
      '<td><strong>预期金额</strong></td>' +
      '<td>' + inputHtml('settings', 0, 'expectedAmount', val, { numeric: true, type: 'number', min: 1, step: 1, label: '预期金额（亿）', title: '预期金额，单位 = 亿（1 亿 = ¥100,000,000）。只允许 1–1000000 的正整数；改 5 表示 5 亿 = ¥500,000,000' }) + '</td>' +
      '<td class="goal-target-cell"><span data-goal-target>' + esc(formatGoalMoney(val)) + '</span></td>' +
      '<td class="goal-note">预期金额（单位：亿）：1 表示 1 亿 = ¥100,000,000；改 5 = 5 亿 = ¥500,000,000。目标金额 = 预期金额 × 1 亿（只读，实时更新）；仅允许正整数（1–1000000）。</td>' +
      '</tr>';
    return '<table class="grid grid-settings" data-grid="settings" style="width:' + layout.width + 'px">' + layout.html + '<tbody>' + row + '</tbody></table>';
  }

  function buildRaritiesTable() {
    var pm = Core.probabilityModel(state);
    var cols = [
      { label: '#', w: 38 },
      { label: 'rarity（只读）', w: 86, title: '3–6 的整数；恰好 4 行、每星一行（不可新增 / 删除）' },
      { label: '主色 accent', w: 104, title: '#RRGGBB（小写可接受，保存大写）；图集缺图时的程序化备用图标主色，正常不改变卡面 / 星级特效' },
      { label: '深色 sub', w: 104, title: '#RRGGBB（小写可接受，保存大写）；图集缺图时的程序化备用图标深色' },
      { label: '基础权重 baseWeight', w: 116, title: '大于 0 的有限数；基础星级概率 = baseWeight / 四行之和' },
      { label: '价格权重指数 priceWeightExponent', w: 144, title: '0–2 的有限数：0=同星等概率；0.5（默认）=越贵概率越低但温和；1=严格 1/价格' },
      { label: '基础星级概率', w: 112, title: STAR_PROB_TITLE },
      { label: '件数', w: 62, title: '该星级当前物品数量（按物品表 rarity 实时统计）' }
    ];
    var layout = colHeader(cols);
    var rows = state.rarities.map(function (row, i) {
      var rv = Core.toInt(row.rarity);
      var stat = pm.rarities[rv];
      return '<tr>' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('rarities', i, 'rarity', row.rarity, { numeric: true, readOnly: true, code: true, label: 'rarity（只读）' }) + '</td>' +
        '<td>' + inputHtml('rarities', i, 'accent', row.accent, { code: true, label: '主色 accent' }) + '</td>' +
        '<td>' + inputHtml('rarities', i, 'sub', row.sub, { code: true, label: '深色 sub' }) + '</td>' +
        '<td>' + inputHtml('rarities', i, 'baseWeight', row.baseWeight, { numeric: true, label: '基础权重 baseWeight' }) + '</td>' +
        '<td>' + inputHtml('rarities', i, 'priceWeightExponent', row.priceWeightExponent, { numeric: true, label: '价格权重指数 priceWeightExponent' }) + '</td>' +
        '<td class="prob-cell"><span class="prob-value" data-rarity-prob="' + i + '" title="' + esc(STAR_PROB_TITLE) + '">' + esc(Core.formatProbability(stat ? stat.probability : null)) + '</span></td>' +
        '<td class="count-cell"><span data-rarity-count="' + i + '">' + (stat ? String(stat.count) : '—') + '</span></td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-rarities" data-grid="rarities" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  function buildUpgradesTable() {
    var cols = [
      { label: '#', w: 40 },
      { label: 'id（只读）', w: 96, title: '不可新增 / 删除；固定六项' },
      { label: '中文名', w: 148, title: '绑定 key 的 localization.zh' },
      { label: 'English name', w: 190, title: '绑定 key 的 localization.en；↻ 按中文同步' },
      { label: 'tag', w: 76, title: '英文标签；非空' },
      { label: '中文描述', w: 340, title: '绑定 key 的 localization.zh' },
      { label: 'English description', w: 360, title: '绑定 key 的 localization.en；可 ↻ 按中文同步' },
      { label: '最大等级 maxLevel', w: 92, title: '1–99 的整数' },
      { label: '初始成本 baseCost', w: 96, title: '正整数' },
      { label: '成本倍率 costScale', w: 96, title: '1–3 之间的数字' },
      { label: '每级数值 step', w: 96, title: '大于 0 且不超过 1 的数字（如 0.05 / 0.26 / 0.035）' },
      { label: '每级效果', w: 250, title: '按当前 step 实时生成的效果说明（只读）' }
    ];
    var layout = colHeader(cols);
    var refsMap = Core.locRefs(state);
    var rows = state.upgrades.map(function (row, i) {
      var sn = sharedInfoFor(refsMap, row.nameKey);
      var sd = sharedInfoFor(refsMap, row.descKey);
      return '<tr>' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'id', row.id, { code: true, readOnly: true, label: 'id（只读）' }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'name', Core.getZhForKey(state, row.nameKey), { commit: 'change', label: '中文名', title: sn.title, sharedCount: sn.count > 1 ? sn.count : 0 }) + '</td>' +
        '<td>' + enCellHtml('upgrades', i, row.nameKey, 'nameEn', 'English name', { title: sn.title, sharedCount: sn.count > 1 ? sn.count : 0 }) + '</td>' +
        '<td>' + inputHtml('upgrades', i, 'tag', row.tag, { code: true, label: 'tag' }) + '</td>' +
        '<td>' + textareaHtml('upgrades', i, 'desc', Core.getZhForKey(state, row.descKey), { commit: 'change', label: '中文描述', title: sd.title, sharedCount: sd.count > 1 ? sd.count : 0 }) + '</td>' +
        '<td>' + enCellHtml('upgrades', i, row.descKey, 'descEn', 'English description', { textarea: true, title: sd.title, sharedCount: sd.count > 1 ? sd.count : 0 }) + '</td>' +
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
      { label: '中文名', w: 168, title: '绑定 key 的 localization.zh' },
      { label: 'English name', w: 196, title: '绑定 key 的 localization.en；↻ 按中文同步' },
      { label: 'tag', w: 78, title: '英文标签；非空' },
      { label: '中文描述', w: 340, title: '绑定 key 的 localization.zh' },
      { label: 'English description', w: 370, title: '绑定 key 的 localization.en；可 ↻ 按中文同步' },
      { label: '基础成本 baseCost', w: 108, title: '正整数' }
    ];
    var layout = colHeader(cols);
    var refsMap = Core.locRefs(state);
    var rows = state.consumables.map(function (row, i) {
      var sn = sharedInfoFor(refsMap, row.nameKey);
      var sd = sharedInfoFor(refsMap, row.descKey);
      return '<tr>' +
        '<td class="row-num">' + (i + 1) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'id', row.id, { code: true, readOnly: true, label: 'id（只读）' }) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'name', Core.getZhForKey(state, row.nameKey), { commit: 'change', label: '中文名', title: sn.title, sharedCount: sn.count > 1 ? sn.count : 0 }) + '</td>' +
        '<td>' + enCellHtml('consumables', i, row.nameKey, 'nameEn', 'English name', { title: sn.title, sharedCount: sn.count > 1 ? sn.count : 0 }) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'tag', row.tag, { code: true, label: 'tag' }) + '</td>' +
        '<td>' + textareaHtml('consumables', i, 'desc', Core.getZhForKey(state, row.descKey), { commit: 'change', label: '中文描述', title: sd.title, sharedCount: sd.count > 1 ? sd.count : 0 }) + '</td>' +
        '<td>' + enCellHtml('consumables', i, row.descKey, 'descEn', 'English description', { textarea: true, title: sd.title, sharedCount: sd.count > 1 ? sd.count : 0 }) + '</td>' +
        '<td>' + inputHtml('consumables', i, 'baseCost', row.baseCost, { numeric: true, label: '基础成本 baseCost' }) + '</td>' +
        '</tr>';
    }).join('');
    return '<table class="grid grid-consumables" data-grid="consumables" style="width:' + layout.width + 'px">' +
      layout.html + '<tbody>' + rows + '</tbody></table>';
  }

  // 本地化表：只渲染“未被物品/强化/道具表引用”的通用词条（绑定词条已隐藏，由对应表作为唯一编辑入口）。
  // 4 列：key（只读）| 中文文本（可编辑）| English（可编辑）| 操作（自定义且未被引用可删除）。
  // 注意：data-loc-row / data-index 仍用 state.loc 的原始索引（隐藏行只是不渲染，索引不压缩）。
  function buildLocRows() {
    var usage = Core.locUsage(state);
    var q = locFilter.trim().toLowerCase();
    var out = [];
    var shown = 0;
    state.loc.forEach(function (entry, i) {
      var key = text(entry.key);
      if (!isLocRowVisible(usage, key)) return; // 表内绑定词条：本地化页不展示（含筛选）
      var zh = text(entry.zh);
      var en = text(entry.en);
      if (q && key.toLowerCase().indexOf(q) < 0 && zh.toLowerCase().indexOf(q) < 0 && en.toLowerCase().indexOf(q) < 0) return;
      shown++;
      var builtin = Core.isBuiltinKey(state, key);
      var deletable = Core.canDeleteLocEntry(state, i);
      var delTitle = builtin ? '内置 key 不可删除（可修改中文 / 英文）' : (usage[key] ? '该 key 仍被物品 / 强化 / 道具表引用，不能删除' : '删除这条自定义词条');
      out.push('<tr data-loc-row="' + i + '" data-loc-kind="' + (builtin ? 'builtin' : 'custom') + '">' +
        '<td class="loc-key-cell"><input type="text" class="cell-input mono loc-key-input" value="' + esc(key) + '" readonly tabindex="-1" aria-label="本地化表第 ' + (i + 1) + ' 行 key（只读）" title="稳定 key（只读' + (builtin ? ' · 内置' : ' · 自定义') + '）：' + esc(key) + '"></td>' +
        '<td>' + textareaHtml('localization', i, 'zh', zh, { commit: 'change', label: '中文文本（可编辑）' }) + '</td>' +
        '<td><div class="en-cell" data-en-sync="1" data-en-table="localization" data-en-index="' + i + '" data-en-field="en">' +
        textareaHtml('localization', i, 'en', en, { label: 'English' }) +
        '<button type="button" class="sync-btn" data-action="sync-en" data-sync-table="localization" data-sync-index="' + i + '" data-sync-field="en" title="按中文同步英文" aria-label="按中文同步英文">↻</button>' +
        '</div></td>' +
        '<td class="loc-action-cell"><button type="button" class="row-btn" data-action="delete-loc" data-index="' + i + '"' + (deletable ? '' : ' disabled') + ' title="' + esc(delTitle) + '">删除</button></td>' +
        '</tr>');
    });
    locShownCount = shown;
    if (shown === 0) {
      var stats = Core.locStats(state);
      var msg = q
        ? '没有匹配的通用文案。本页只显示未被三张表引用的通用词条；绑定到物品 / 强化 / 道具表的 ' + stats.bound + ' 条词条已隐藏，请在对应表修改（本地化页不显示它们）。'
        : '当前没有通用文案，点击「＋ 新增词条」添加。';
      return '<tr class="loc-empty-row"><td colspan="4">' + esc(msg) + '</td></tr>';
    }
    return out.join('');
  }

  function buildLocalizationTable() {
    var cols = [
      { label: 'key（只读 · 稳定）', w: 300, title: '稳定 key：永不因改中文而变；内置 key（来自 builtin-keys.json）不可删除' },
      { label: '中文文本（可编辑）', w: 390, title: 'zh：可编辑；必须非空且全局唯一；改这里会同步所有引用该 key 的表格中文单元格' },
      { label: 'English（可编辑）', w: 450, title: 'en：不能为空；改这里会同步所有引用该 key 的表格 English 单元格；↻ 可按中文同步英文' },
      { label: '操作', w: 76, title: '仅自定义且未被表引用的 key 可删除；内置 key 不可删除' }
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
    var stats = Core.locStats(state);
    node.textContent = '本页显示 ' + locShownCount + ' / ' + stats.generic + ' 条 · 表内已隐藏 ' + stats.bound + ' 条' + (locFilter.trim() ? '（已筛选）' : '');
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
    var ls = Core.locStats(state);
    els.tableTitle.textContent = meta.title;
    if (currentTab === 'localization') {
      els.tableHint.textContent = locHintText(ls);
      els.tableFootnote.textContent = locFootnoteText(ls);
    } else {
      els.tableHint.textContent = meta.hint;
      els.tableFootnote.textContent = (meta.footnote || '') + ((currentTab === 'rarities' || currentTab === 'settings') ? '' : sharedFootnoteText(state));
    }
    els.tablePanel.setAttribute('aria-labelledby', 'tab-' + currentTab);

    var scroll = els.tableScroll;
    var left = preserveScroll === false ? 0 : scroll.scrollLeft;
    var top = preserveScroll === false ? 0 : scroll.scrollTop;

    if (currentTab === 'localization') {
      els.tableTools.hidden = false;
      els.tableTools.innerHTML = '<button type="button" class="btn btn-small" id="btn-add-loc" title="在本地化表末尾新增一条自定义词条（key 自动生成 custom_N）">＋ 新增词条</button>' +
        '<label class="filter-label">筛选 <input type="search" id="loc-filter" class="filter-input" placeholder="key / 中文 / English 关键字…" value="' + esc(locFilter) + '" autocomplete="off"></label>' +
        '<span class="filter-count" id="loc-filter-count"></span>';
    } else if (currentTab === 'items') {
      els.tableTools.hidden = false;
      var atMax = state.items.length >= Core.ITEM_MAX;
      els.tableTools.innerHTML = '<button type="button" class="btn btn-small" id="btn-add-item"' +
        (atMax ? ' disabled' : '') +
      ' title="在物品表末尾新增一件自定义物品（3★、i3xx 唯一 id、basePrice=当前 3★ 最高 +1、glyph=唯一占位名 custom_icon_N、类别默认第一类别 categoryId），同时自动创建 2 条绑定的自定义本地化词条（名称 / 描述；不创建类别词条；zh 全局唯一、en 非空）">＋ 新增物品</button>' +
      '<span class="tools-note">新增：3★ · 唯一 id（i313、i314…）· 默认类别取类别表第一项（可下拉改）· basePrice = 当前 3★ 最高 +1 · glyph = 唯一占位名 custom_icon_N（不是文件名；已有行不改）· 同时新增 2 条自定义本地化词条（名称 / 描述，不新增类别词条）。任意物品都可删；右键 # 行号：删除该行 / 插入下一行 / 插入到最后一行。</span>';
    } else if (currentTab === 'categories') {
      els.tableTools.hidden = false;
      els.tableTools.innerHTML = '<button type="button" class="btn btn-small" id="btn-add-category" title="在类别表末尾新增类别：id 自动取最小未用 cat_NNN，默认中文 新类别 N / en New Category N，可立即编辑">＋ 新增类别</button>' +
        '<span class="tools-note">新增类别：自动 cat_NNN（最小未用）· zh = 新类别 N · en = New Category N（均唯一）· 新增后去物品表用类别下拉选择。</span>';
    } else {
      els.tableTools.hidden = true;
      els.tableTools.innerHTML = '';
    }

    var html;
    if (currentTab === 'items') html = buildItemsTable();
    else if (currentTab === 'categories') html = buildCategoriesTable();
    else if (currentTab === 'upgrades') html = buildUpgradesTable();
    else if (currentTab === 'consumables') html = buildConsumablesTable();
    else if (currentTab === 'rarities') html = buildRaritiesTable();
    else if (currentTab === 'settings') html = buildSettingsTable();
    else html = buildLocalizationTable();

    els.tableHost.innerHTML = html;
    scroll.scrollLeft = left;
    scroll.scrollTop = top;

    autoGrowAll();
    applyMarks();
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
    renderSidebar();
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
    hideCtxMenu();
    hideRowCtxMenu();
    hideCellRevertMenu();
    hideGitTableCtxMenu();
  }

  function updateEffectHint(index) {
    var row = state.upgrades[index];
    if (!row) return;
    var node = els.tableHost.querySelector('[data-effect-index="' + index + '"]');
    if (node) node.textContent = Core.effectHint(row.id, row.step);
  }

  function updateGlyphPreview(index, glyph) {
    var preview = els.tableHost.querySelector('[data-glyph-preview][data-index="' + index + '"]');
    if (!preview) return;
    var grow = state && state.items ? state.items[index] : null;
    if (grow && text(grow.icon) !== '') return; // 有自定义 icon 时预览保持 img，glyph 文本仅作回退元数据
    var s = glyphPreviewInfo(glyph);
    preview.className = 'glyph-preview' + s.cls;
    preview.style.backgroundImage = '';
    preview.style.backgroundSize = '';
    preview.style.backgroundPosition = '';
    if (!s.cls) {
      var map = state.glyphMap || Core.DEFAULT_GLYPH_MAP;
      var info = Core.glyphInfo(state, glyph);
      preview.style.backgroundImage = 'url("' + String(map.atlasUrl || '/api/atlas.png') + '")';
      preview.style.backgroundSize = (map.columns * PREVIEW_PX) + 'px ' + (map.rows * PREVIEW_PX) + 'px';
      preview.style.backgroundPosition = '-' + ((info.index % map.columns) * PREVIEW_PX) + 'px -' +
        (Math.floor(info.index / map.columns) * PREVIEW_PX) + 'px';
    }
    preview.title = s.title;
    preview.setAttribute('aria-label', '图标预览：' + (glyph || '未知'));
  }

  // 物品表「基础概率」/ 星级表「基础星级概率 + 件数」只读单元格实时刷新（不重建表格，保留输入焦点）。
  function updateProbabilityCells() {
    if (!state) return;
    var model = Core.probabilityModel(state);
    var itemNodes = els.tableHost.querySelectorAll('[data-item-prob]');
    for (var i = 0; i < itemNodes.length; i++) {
      var ii = parseInt(itemNodes[i].dataset.itemProb, 10);
      itemNodes[i].textContent = Core.formatProbability(model.items[ii] ? model.items[ii].probability : null);
    }
    var starNodes = els.tableHost.querySelectorAll('[data-rarity-prob], [data-rarity-count]');
    for (var j = 0; j < starNodes.length; j++) {
      var node = starNodes[j];
      if (node.hasAttribute('data-rarity-prob')) {
        var rp = parseInt(node.dataset.rarityProb, 10);
        var rr = state.rarities[rp];
        var rstat = rr ? model.rarities[Core.toInt(rr.rarity)] : null;
        node.textContent = Core.formatProbability(rstat ? rstat.probability : null);
      } else {
        var rc = parseInt(node.dataset.rarityCount, 10);
        var cr = state.rarities[rc];
        var cstat = cr ? model.rarities[Core.toInt(cr.rarity)] : null;
        node.textContent = cstat ? String(cstat.count) : '—';
      }
    }
  }

  // 找到某个 .en-cell 绑定的 key。
  function boundKeyForEnCell(cell) {
    var t = cell.dataset.enTable;
    var i = parseInt(cell.dataset.enIndex, 10);
    var f = cell.dataset.enField;
    if (!state || isNaN(i)) return null;
    if (t === 'localization') return state.loc[i] ? text(state.loc[i].key) : null;
    var row = state[t] && state[t][i];
    if (!row) return null;
    var pairs = Core.EN_PAIRS_BY_TABLE[t] || [];
    var pair = null;
    pairs.forEach(function (p) { if (p.enField === f) pair = p; });
    return pair ? row[pair.keyField] : null;
  }

  // 同一 key 的其它 English 单元格（例如共享类别）同步显示新英文。
  function syncSharedEnInputs(source) {
    var srcCell = source.closest ? source.closest('.en-cell') : null;
    if (!srcCell) return;
    var key = boundKeyForEnCell(srcCell);
    if (!key) return;
    var en = Core.getEnForKey(state, key);
    var cells = els.tableHost.querySelectorAll('.en-cell');
    for (var j = 0; j < cells.length; j++) {
      var c = cells[j];
      if (c === srcCell) continue;
      if (boundKeyForEnCell(c) === key) {
        var inp = c.querySelector('input[data-field], textarea[data-field]');
        if (inp && inp.value !== en) {
          inp.value = en;
          if (inp.tagName === 'TEXTAREA') autoGrow(inp);
        }
      }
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
    if (table === 'items' && field === 'price_unchanged') return; // 布尔列在 change 时按布尔处理，避免写入字符串

    if (table === 'localization') {
      if (field !== 'en') return;
      Core.setLocEn(state, index, el.value);
    } else if (field === 'nameEn' || field === 'descEn') {
      Core.setTableEn(state, table, index, field, el.value);
      syncSharedEnInputs(el);
    } else {
      state[table][index][field] = el.value;
      if (table === 'settings' && field === 'expectedAmount') updateGoalPreview();
      if (table === 'upgrades' && field === 'step') updateEffectHint(index);
      if (table === 'items' && field === 'glyph') updateGlyphPreview(index, el.value);
      if (table === 'items' && (field === 'basePrice' || field === 'rarity')) updateProbabilityCells();
      if (table === 'rarities' && (field === 'baseWeight' || field === 'priceWeightExponent')) updateProbabilityCells();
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

    if (table === 'items' && field === 'price_unchanged') {
      state.items[index].price_unchanged = el.value === 'true';
      recompute();
      renderCurrentTab(true);
      return;
    }
    if (table === 'localization' && field === 'zh') {
      Core.setLocZh(state, index, el.value);
    } else if (table === 'categories' && field === 'zh') {
      Core.setCategoryZh(state, index, el.value);
    } else if (table !== 'localization') {
      Core.setTableZh(state, table, index, field, el.value);
    } else {
      return;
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
      showToast('这条词条不可删除：内置 key 不可删除；被表引用的 key 也不可删除。', 'error');
      return;
    }
    var key = state.loc[index] ? state.loc[index].key : '';
    Core.deleteLocEntry(state, index);
    recompute();
    renderCurrentTab(true);
    updateStatuses();
    showToast('已删除自定义词条：' + key, '');
  }

  // 新增类别：自动 cat_NNN（最小未用）+ 唯一默认 zh/en；不生成 localization 词条。
  function handleAddCategory() {
    if (!state) return;
    var idx = Core.addCategory(state);
    if (idx < 0) { showToast('无法新增类别', 'error'); return; }
    recompute();
    renderCurrentTab(true);
    requestAnimationFrame(function () {
      var el = els.tableHost.querySelector('[data-table="categories"][data-index="' + idx + '"][data-field="zh"]');
      if (el) {
        if (el.scrollIntoView) el.scrollIntoView({ block: 'center', inline: 'center' });
        el.focus();
      }
    });
    showToast('已新增类别 ' + state.categories[idx].id + '（默认中文 / English 可直接修改）', 'ok');
  }

  function handleDeleteCategory(index) {
    var c = state && state.categories ? state.categories[index] : null;
    if (!c) return;
    var used = Core.categoryUsageCount(state, c.id);
    if (used > 0) {
      showToast('仍被 ' + used + ' 件物品使用，不能删除该类别（' + c.id + '）', 'error');
      return;
    }
    if (!Core.deleteCategory(state, index)) {
      showToast('类别不可删除', 'error');
      return;
    }
    recompute();
    renderCurrentTab(true);
    updateStatuses();
    showToast('已删除未使用类别：' + c.id + ' · ' + c.zh, '');
  }

  // 在指定位置新增一件物品（含 2 条绑定的自定义本地化词条：名称/描述；类别引用类别表第一项）；pos 省略 = 追加到末尾。
  function addItemAt(pos) {
    if (!state) return;
    var idx = Core.addItem(state, pos);
    if (idx < 0) {
      showToast('物品表已达上限 ' + Core.ITEM_MAX + ' 条，无法继续新增', 'error');
      return;
    }
    recompute();
    renderCurrentTab(true);
    requestAnimationFrame(function () {
      var el = els.tableHost.querySelector('[data-table="items"][data-index="' + idx + '"][data-field="name"]');
      if (el) {
        if (el.scrollIntoView) el.scrollIntoView({ block: 'center', inline: 'center' });
        el.focus();
      }
    });
    showToast('已新增物品 ' + state.items[idx].id + '（并新增 2 条绑定的自定义本地化词条：名称 / 描述）', 'ok');
  }

  // 物品表「＋ 新增物品」：等价追加到末尾。
  function handleAddItem() {
    if (!state) return;
    addItemAt(state.items.length);
  }

  // 右键「插入下一行」：在该行正下方插入（新 id、3★、basePrice=当前 3★ 最高+1、glyph=唯一占位 custom_icon_N、2 条 custom 本地化：名称/描述）。
  function handleInsertAfter(index) {
    if (!state || !state.items[index]) return;
    addItemAt(index + 1);
  }

  // 删除任意物品（含原 48 件）：只清理它独占的绑定本地化词条（共享 key 保留）。
  function handleDeleteItem(index) {
    var row = state.items[index];
    if (!row) return;
    var id = text(row.id);
    var locBefore = state.loc.length;
    if (!Core.deleteItem(state, index)) return;
    var removed = locBefore - state.loc.length;
    recompute();
    renderCurrentTab(true);
    updateStatuses();
    var tail = validation.ok ? '' : '；当前校验未通过，修正后才能保存';
    showToast('已删除物品 ' + id + '（并清理独占的 ' + removed + ' 条绑定本地化词条）' + tail, '');
  }

  function handleFilterInput(value) {
    locFilter = value;
    locShownCount = 0;
    var tbody = $('loc-tbody');
    if (tbody) {
      tbody.innerHTML = buildLocRows();
      autoGrowAll();
      applyMarks();
    }
    updateLocFilterCount();
  }

  // 按中文同步英文：先查翻译记忆（命中同旧行为）；未命中则调用 deepseek-flash 翻译（唯一模型）。
  function performSync(table, index, field) {
    if (!state) return;
    var target = Core.resolveEnTarget(state, table, index, field);
    var missingMsg = table === 'categories' ? '无法按中文同步英文（未找到对应类别）' : '无法按中文同步英文（未找到对应本地化条目）';
    if (!target.ok) {
      showToast(missingMsg, 'error');
      return;
    }
    if (text(target.zh).trim() === '') {
      showToast('该格对应的中文为空，无法按中文同步英文，请先填写中文', 'error');
      return;
    }
    var busyKey = target.key;
    if (syncBusy[busyKey]) return;
    var res = Core.syncEnFromMemory(state, table, index, field);
    if (res.ok) {
      recompute();
      renderCurrentTab(true);
      showToast('已按翻译记忆同步英文：' + res.en, 'ok');
      return;
    }
    if (res.reason !== 'not-found') {
      showToast(missingMsg, 'error');
      return;
    }
    syncBusy[busyKey] = true;
    var btn = els.tableHost.querySelector('[data-action="sync-en"][data-sync-table="' + table + '"][data-sync-index="' + index + '"][data-sync-field="' + field + '"]');
    if (btn) {
      btn.disabled = true;
      btn.classList.add('is-busy');
      btn.textContent = '翻译中…';
      btn.title = 'deepseek-flash 正在翻译…';
      btn.setAttribute('aria-busy', 'true');
    }
    fetch('/api/ai/translate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
      body: JSON.stringify({ text: target.zh })
    }).then(function (res2) {
      return res2.json().catch(function () { return {}; }).then(function (body2) { return { res: res2, body: body2 }; });
    }).then(function (r) {
      delete syncBusy[busyKey];
      if (r.res.ok && r.body && r.body.ok && typeof r.body.en === 'string' && r.body.en.trim() !== '') {
        var newEn = text(r.body.en);
        if (target.kind === 'category' && target.id) {
          var catNow = Core.getCategoryById(state, target.id);
          if (!catNow) {
            renderCurrentTab(true);
            showToast('deepseek-flash 翻译完成，但当前类别已不存在，未写入：' + newEn, 'error');
            return;
          }
          catNow.en = newEn;
        } else {
          var idxNow = Core.findLocIndexByKey(state, busyKey);
          if (idxNow >= 0) state.loc[idxNow].en = newEn;
        }
        serverErrors = [];
        recompute();
        renderCurrentTab(true);
        showToast('deepseek-flash 翻译完成：' + newEn, 'ok');
      } else {
        var why = (r.body && r.body.error) ? r.body.error : ('HTTP ' + r.res.status);
        renderCurrentTab(true);
        showToast('deepseek-flash 翻译失败：' + why + '（未修改，可手动填写）', 'error');
      }
    }).catch(function (err) {
      delete syncBusy[busyKey];
      renderCurrentTab(true);
      showToast('deepseek-flash 翻译失败：无法连接本地服务器（' + (err && err.message ? err.message : err) + '）（未修改，可手动填写）', 'error');
    });
  }

  // deepseek-flash 生成物品 icon（384 PNG dataUrl）。等待期间该行按钮禁用并显示「生成中…」。
  function handleGenerateIcon(index) {
    if (!state || !state.items[index]) return;
    var row = state.items[index];
    if (iconBusy.indexOf(row) >= 0) return;
    var colors = Core.itemColors(state, row.rarity);
    var requestBody = {
      name: Core.getZhForKey(state, row.nameKey),
      category: Core.getCategoryZhForId(state, row.categoryId),
      desc: Core.getZhForKey(state, row.descKey),
      rarity: Core.toInt(row.rarity),
      glyph: text(row.glyph),
      accent: colors.accent,
      sub: colors.sub
    };
    iconBusy.push(row);
    renderCurrentTab(true);
    showToast('deepseek-flash 正在画，约 2–4 分钟…', '');
    fetch('/api/ai/icon', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
      body: JSON.stringify(requestBody)
    }).then(function (res) {
      return res.json().catch(function () { return {}; }).then(function (body) { return { res: res, body: body }; });
    }).then(function (r) {
      var pos = iconBusy.indexOf(row);
      if (pos >= 0) iconBusy.splice(pos, 1);
      var checked = (r.body && r.body.dataUrl) ? Core.validateIconDataUrl(r.body.dataUrl) : { ok: false };
      if (r.res.ok && r.body && r.body.ok && checked.ok && checked.value) {
        var idxNow = state ? state.items.indexOf(row) : -1;
        if (idxNow < 0) { renderCurrentTab(true); return; }
        row.icon = checked.value;
        serverErrors = [];
        recompute();
        renderCurrentTab(true);
        showToast('deepseek-flash 图标生成完成：已设置自定义图标（384×384 PNG），尚未保存', 'ok');
      } else {
        var why = (r.body && r.body.error) ? r.body.error : ('HTTP ' + r.res.status);
        if (why.indexOf('deepseek-flash') < 0) why = 'deepseek-flash 图标生成失败：' + why;
        recompute();
        renderCurrentTab(true);
        showToast(why, 'error');
      }
    }).catch(function (err) {
      var pos2 = iconBusy.indexOf(row);
      if (pos2 >= 0) iconBusy.splice(pos2, 1);
      recompute();
      renderCurrentTab(true);
      showToast('deepseek-flash 图标生成失败：无法连接本地服务器（' + (err && err.message ? err.message : err) + '），现有图标保留', 'error');
    });
  }

  function handleClearIcon(index) {
    if (!state || !state.items[index]) return;
    var row = state.items[index];
    if (text(row.icon) === '') return;
    row.icon = '';
    recompute();
    renderCurrentTab(true);
    showToast('已恢复 glyph 图集预览（清除自定义 icon，尚未保存）', '');
  }

  function hideCtxMenu() {
    if (els.enContextMenu && !els.enContextMenu.hidden) els.enContextMenu.hidden = true;
    ctxTarget = null;
  }

  function hideCellRevertMenu() {
    if (els.cellRevertMenu && !els.cellRevertMenu.hidden) els.cellRevertMenu.hidden = true;
    cellRevertTarget = null;
  }

  function hideGitTableCtxMenu() {
    if (els.gitTableContextMenu && !els.gitTableContextMenu.hidden) els.gitTableContextMenu.hidden = true;
    gitTableCtxTarget = null;
  }

  function positionContextMenu(menu, x, y) {
    var rect = menu.getBoundingClientRect();
    var left = Math.min(x, window.innerWidth - rect.width - 8);
    var top = Math.min(y, window.innerHeight - rect.height - 8);
    menu.style.left = Math.max(4, left) + 'px';
    menu.style.top = Math.max(4, top) + 'px';
  }

  function revertValuePreview(v) {
    var s = (v === null || v === undefined) ? '—' : String(v);
    if (s === '') s = '（空）';
    return s.length > 42 ? s.slice(0, 42) + '…' : s;
  }

  function showCtxMenu(x, y, target) {
    ctxTarget = target;
    var info = Core.cellRevertInfo(state, gitInfo, target.table, target.index, target.field);
    if (els.ctxEnRevert) {
      if (info && info.ok && info.changed) {
        els.ctxEnRevert.hidden = false;
        els.ctxEnRevert.textContent = info.addedRow ? '↩ 回退此新增行（移除整行）' : '↩ 一键回退该单元格到 HEAD';
        els.ctxEnRevert.title = info.rowLabel + ' · ' + info.fieldLabel + (info.addedRow ? '（新增行：任意可编辑格回退会移除整行）' : '');
      } else {
        els.ctxEnRevert.hidden = true;
        els.ctxEnRevert.textContent = '↩ 一键回退该单元格到 HEAD';
        els.ctxEnRevert.title = '';
      }
    }
    hideCellRevertMenu();
    hideGitTableCtxMenu();
    els.enContextMenu.hidden = false;
    positionContextMenu(els.enContextMenu, x, y);
  }

  function showCellRevertMenu(x, y, target, info) {
    cellRevertTarget = { table: target.table, index: target.index, field: target.field };
    var oldShow = info.oldValue, newShow = info.newValue;
    if (target.field === 'categoryId') {
      oldShow = info.oldValue === null || info.oldValue === undefined ? '' : categoryDisplayById(info.oldValue);
      newShow = info.newValue === null || info.newValue === undefined ? '' : categoryDisplayById(info.newValue);
    }
    els.cellRevertTarget.textContent = info.addedRow
      ? (info.rowLabel + ' · ' + info.fieldLabel + ' · 新增行：任意可编辑格回退会移除整行')
      : (info.rowLabel + ' · ' + info.fieldLabel + ' · 旧：' + revertValuePreview(oldShow) + ' → 当前：' + revertValuePreview(newShow));
    els.cellRevertTarget.title = els.cellRevertTarget.textContent;
    els.ctxCellRevert.textContent = info.addedRow ? '↩ 回退此新增行（移除整行）' : '↩ 一键回退该单元格到 HEAD';
    els.ctxCellRevert.title = info.addedRow
      ? 'HEAD 中不存在该新增行：回退任意可编辑格将移除整行（物品同时清理独占绑定本地化）'
      : ('只把该格恢复为 HEAD 值（' + info.fieldLabel + '），同行其他改动保留');
    hideCtxMenu();
    hideRowCtxMenu();
    hideGitTableCtxMenu();
    els.cellRevertMenu.hidden = false;
    positionContextMenu(els.cellRevertMenu, x, y);
  }

  function showGitTableCtxMenu(x, y, target) {
    gitTableCtxTarget = { table: target.table, label: target.label, count: target.count };
    els.gitTableRevertTarget.textContent = target.label + ' · ' + target.count + ' 项变更（含绑定本地化）';
    els.ctxGitTableRevert.textContent = '↩ 一键回退「' + target.label + '」到 HEAD';
    els.ctxGitTableRevert.title = '只回退该逻辑表的全部未提交改动；其他表与通用词条等保留';
    hideCtxMenu();
    hideRowCtxMenu();
    hideCellRevertMenu();
    els.gitTableContextMenu.hidden = false;
    positionContextMenu(els.gitTableContextMenu, x, y);
  }

  function onHostContextMenu(e) {
    var rowNum = e.target && e.target.closest ? e.target.closest('td.row-num[data-row-num]') : null;
    if (rowNum) {
      e.preventDefault();
      hideCtxMenu();
      hideCellRevertMenu();
      hideGitTableCtxMenu();
      var ri = parseInt(rowNum.dataset.rowNum, 10);
      if (!isNaN(ri)) showRowCtxMenu(e.clientX, e.clientY, ri);
      return;
    }
    var cell = e.target && e.target.closest ? e.target.closest('.en-cell') : null;
    if (cell) {
      e.preventDefault();
      hideRowCtxMenu();
      showCtxMenu(e.clientX, e.clientY, {
        table: cell.dataset.enTable,
        index: parseInt(cell.dataset.enIndex, 10),
        field: cell.dataset.enField
      });
      return;
    }
    var edit = e.target && e.target.closest ? e.target.closest('input[data-table][data-index][data-field], textarea[data-table][data-index][data-field], select[data-table][data-index][data-field]') : null;
    if (!edit) return;
    var idx = parseInt(edit.dataset.index, 10);
    if (isNaN(idx)) return;
    var t = edit.dataset.table, f = edit.dataset.field;
    var info = Core.cellRevertInfo(state, gitInfo, t, idx, f);
    if (!info || !info.ok || !info.changed) return; // 未改格 / 只读派生格不劫持原生右键
    e.preventDefault();
    hideCtxMenu();
    hideRowCtxMenu();
    hideGitTableCtxMenu();
    showCellRevertMenu(e.clientX, e.clientY, { table: t, index: idx, field: f }, info);
  }

  function hideRowCtxMenu() {
    if (els.rowContextMenu && !els.rowContextMenu.hidden) els.rowContextMenu.hidden = true;
    rowCtxTarget = null;
  }

  function showRowCtxMenu(x, y, index) {
    rowCtxTarget = index;
    els.rowContextMenu.hidden = false;
    positionContextMenu(els.rowContextMenu, x, y);
  }

  function revertTableToHead(table) {
    if (!state || !gitInfo || !gitInfo.available || !gitInfo.baseline) {
      showErrorBanner('没有可用的 HEAD 基线（Git 不可用），无法回退该表。');
      showToast('没有可用的 HEAD 基线，无法回退', 'error');
      return;
    }
    var result = Core.revertTable(state, gitInfo, table);
    if (!result || !result.ok) {
      var why = (result && result.error) ? result.error : '未知错误';
      showErrorBanner('回退失败：' + why);
      showToast('回退失败：' + why, 'error');
      return;
    }
    if (!result.changed) {
      showToast('「' + result.label + '」已经与 HEAD 一致，无需回退', '');
      return;
    }
    hideErrorBanner();
    recompute();
    renderCurrentTab(true);
    var msg = '已回退 ' + result.label + ' 的 ' + result.revertedCount + ' 项更改到 HEAD';
    if (result.remainingCount > 0) msg += '（该表仍有 ' + result.remainingCount + ' 项，可能与他表共享本地化词条）';
    if (!validation.ok && validation.errors && validation.errors.length) {
      var whyInvalid = validation.errors[0].message || '校验未通过';
      showErrorBanner('已回退' + result.label + '到 HEAD，但当前校验未通过：' + whyInvalid + '（请先修正引用，例如先改选物品类别）');
      showToast(msg + '；但校验未通过：' + whyInvalid, 'error');
      return;
    }
    showToast(msg, 'ok');
  }

  function revertCellToHead(table, index, field) {
    if (!state || !gitInfo || !gitInfo.available || !gitInfo.baseline) {
      showErrorBanner('没有可用的 HEAD 基线（Git 不可用），无法回退该单元格。');
      showToast('没有可用的 HEAD 基线，无法回退', 'error');
      return;
    }
    var info = Core.cellRevertInfo(state, gitInfo, table, index, field);
    if (!info || !info.ok || !info.changed) {
      showToast('该单元格已与 HEAD 一致，无需回退', '');
      return;
    }
    var result = Core.revertCell(state, gitInfo, table, index, field);
    if (!result || !result.ok) {
      var why = (result && result.error) ? result.error : '未知错误';
      showErrorBanner('回退失败：' + why);
      showToast('回退失败：' + why, 'error');
      return;
    }
    hideErrorBanner();
    recompute();
    renderCurrentTab(true);
    if (result.removedRow) {
      showToast('已回退新增行（移除整行）' + (result.rowLabel ? '：' + result.rowLabel : ''), 'ok');
    } else {
      showToast('已回退「' + result.fieldLabel + '」到 HEAD', 'ok');
    }
  }

  function onHostClick(e) {
    var syncBtn = e.target && e.target.closest ? e.target.closest('[data-action="sync-en"]') : null;
    if (syncBtn) {
      hideCtxMenu();
      performSync(syncBtn.dataset.syncTable, parseInt(syncBtn.dataset.syncIndex, 10), syncBtn.dataset.syncField);
      return;
    }
    var delCatBtn = e.target && e.target.closest ? e.target.closest('[data-action="delete-category"]') : null;
    if (delCatBtn) {
      var catIndex = parseInt(delCatBtn.dataset.index, 10);
      if (!isNaN(catIndex)) handleDeleteCategory(catIndex);
      return;
    }
    var delBtn = e.target && e.target.closest ? e.target.closest('[data-action="delete-loc"]') : null;
    if (delBtn) {
      var index = parseInt(delBtn.dataset.index, 10);
      if (!isNaN(index)) handleDeleteLoc(index);
      return;
    }
    var delItemBtn = e.target && e.target.closest ? e.target.closest('[data-action="delete-item"]') : null;
    if (delItemBtn) {
      var itemIndex = parseInt(delItemBtn.dataset.index, 10);
      if (!isNaN(itemIndex)) handleDeleteItem(itemIndex);
      return;
    }
    var genBtn = e.target && e.target.closest ? e.target.closest('[data-action="generate-icon"]') : null;
    if (genBtn) {
      var genIndex = parseInt(genBtn.dataset.index, 10);
      if (!isNaN(genIndex)) handleGenerateIcon(genIndex);
      return;
    }
    var clearBtn = e.target && e.target.closest ? e.target.closest('[data-action="clear-icon"]') : null;
    if (clearBtn) {
      var clearIndex = parseInt(clearBtn.dataset.index, 10);
      if (!isNaN(clearIndex)) handleClearIcon(clearIndex);
    }
  }

  // ===================== 保存 / 提交 / 重载 =====================

  function save() {
    if (!state || !loaded || saving || loading || committing || pushing) return;
    if (!validation.ok) {
      showErrorBanner('校验未通过：' + validation.errors.length + ' 项问题，未提交、未写入任何文件。');
      showToast('校验未通过，未保存', 'error');
      return;
    }
    if (!serverSupportsPriceUnchanged()) {
      checkServerCompat();
      showToast('配表服务是旧版：未保存，请重启配表工坊', 'error');
      return;
    }
    saving = true;
    serverErrors = [];
    hideErrorBanner();
    renderValidation();
    applyMarks();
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
        checkServerCompat();
        showToast('已保存回工程：' + (summary ? (summary.items + ' 物品 · ' + summary.upgrades + ' 强化 · ' + summary.consumables + ' 道具 · ' + summary.localizationEntries + ' 本地化 · ' + nf(summary.totalBytes) + ' 字节') : '写入成功') + '（尚未提交 Git）', 'ok');
      } else {
        serverErrors = (r.body && Array.isArray(r.body.errors) && r.body.errors.length)
          ? r.body.errors.map(function (e) { return typeof e === 'string' ? { message: e } : e; })
          : [{ message: (r.body && r.body.error) || ('HTTP ' + r.res.status) }];
        renderValidation();
        renderSidebar();
        applyMarks();
        updateStatuses();
        var why = (r.body && r.body.error) ? r.body.error : ('HTTP ' + r.res.status);
        showErrorBanner('保存失败：' + why + '（' + serverErrors.length + ' 项问题）。三份文件均未写入。');
        showToast('保存失败：校验未通过，未写入任何文件', 'error');
      }
    }).catch(function (err) {
      saving = false;
      updateStatuses();
      renderSidebar();
      showErrorBanner('保存失败：无法连接本地服务器（' + (err && err.message ? err.message : err) + '）。未写入任何文件，请确认 serve.py 仍在运行后重试。');
      showToast('保存失败：无法连接本地服务器', 'error');
    });
  }

  function commit() {
    if (!state || !loaded || committing || saving || loading || pushing) return;
    if (!gitInfo || !gitInfo.available) {
      showToast('未连接 Git，无法提交', 'error');
      return;
    }
    if (!validation.ok) {
      showErrorBanner('校验未通过：' + validation.errors.length + ' 项问题，无法提交（未写入、未提交）。');
      showToast('校验未通过，无法提交', 'error');
      return;
    }
    if (!serverSupportsPriceUnchanged()) {
      checkServerCompat();
      showToast('配表服务是旧版：未提交，请重启配表工坊', 'error');
      return;
    }
    if (!diff || !diff.available || diff.count === 0) {
      showToast('没有可提交的配表变更（与 HEAD 一致）', 'error');
      return;
    }
    var selected = getSelectedCommitTables();
    if (selected.length === 0) {
      setCommitError('请至少勾选一张要提交的逻辑表。');
      updateCommitControls();
      return;
    }
    var lg = logicalGroupsNow();
    var changedIds = lg.groups.filter(function (g) { return g.count > 0; }).map(function (g) { return g.id; });
    selected = selected.filter(function (id) { return changedIds.indexOf(id) >= 0; });
    if (selected.length === 0) {
      setCommitError('所选表没有可提交的变更，请改选有变更的逻辑表。');
      return;
    }
    var message = (els.commitMessage.value || '').trim();
    if (!message) {
      setCommitError('提交说明不能为空：请填写提交说明后再提交（未写入、未提交）。');
      showToast('提交说明不能为空', 'error');
      if (els.commitMessage && !els.commitMessage.disabled) els.commitMessage.focus();
      return;
    }
    if (message.length > MAX_COMMIT_MESSAGE) {
      setCommitError('提交说明过长（最多 ' + MAX_COMMIT_MESSAGE + ' 字）。');
      showToast('提交说明过长', 'error');
      return;
    }

    setCommitError('');
    committing = true;
    serverErrors = [];
    hideErrorBanner();
    updateStatuses();
    updateCommitControls();

    var payload;
    try {
      payload = Core.buildPayload(state);
    } catch (err) {
      committing = false;
      updateStatuses();
      updateCommitControls();
      showErrorBanner('构造提交数据失败：' + (err && err.message ? err.message : err));
      return;
    }

    fetch('/api/commit', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
      body: JSON.stringify({ message: message, tables: selected, workspace: payload })
    }).then(function (res) {
      return res.json().catch(function () { return {}; }).then(function (body) { return { res: res, body: body }; });
    }).then(function (r) {
      committing = false;
      if (r.res.ok && r.body && r.body.ok) {
        var summary = r.body.summary || null;
        var c = r.body.commit || {};
        applyLoaded(r.body);
        saveSummary = summary;
        renderAll();
        ensureCommitMessage(true);
        hideErrorBanner();
        closeCommitModal();
        if (c.pushed === true) {
          showToast('已提交并推送：' + (c.short || '') + ' · ' + (c.message || message) + '（已推送到 ' + ((gitInfo && gitInfo.upstream) || 'origin') + '）', 'ok');
        } else {
          var pushErr = c.pushError || '未知错误';
          showErrorBanner('已本地提交 ' + (c.short || '') + '，但 push 失败：' + pushErr + '。本地提交已保留，可稍后点侧栏「推送到远端」重试。');
          showToast('已本地提交 ' + (c.short || '') + '，但 push 失败：' + pushErr, 'error');
        }
      } else {
        if (r.body && Array.isArray(r.body.errors) && r.body.errors.length) {
          serverErrors = r.body.errors.map(function (e) { return typeof e === 'string' ? { message: e } : e; });
        } else {
          serverErrors = [];
        }
        if (r.body && r.body.saved) savedSnapshot = Core.stateSnapshot(state);
        renderValidation();
        renderSidebar();
        applyMarks();
        updateStatuses();
        var why = (r.body && r.body.error) ? r.body.error : ('HTTP ' + r.res.status);
        var extra = r.body && r.body.saved ? '配表数据已保存，但 Git 未提交；修正后可直接重试提交。' : '三份文件均未写入、未提交。';
        setCommitError(why + '。' + extra + (serverErrors.length ? '\n' + serverErrors.map(function (e) { return e.message; }).join('\n') : ''));
        showErrorBanner('提交失败：' + why + '。' + extra);
        showToast('提交失败：' + why, 'error');
        updateCommitControls();
      }
    }).catch(function (err) {
      committing = false;
      updateStatuses();
      renderSidebar();
      setCommitError('无法连接本地服务器（' + (err && err.message ? err.message : err) + '）。未提交，请确认 serve.py 仍在运行后重试。');
      showErrorBanner('提交失败：无法连接本地服务器（' + (err && err.message ? err.message : err) + '）。未提交，请确认 serve.py 仍在运行后重试。');
      showToast('提交失败：无法连接本地服务器', 'error');
      updateCommitControls();
    });
  }

  function reload() {
    if (!loaded || loading || saving || committing || pushing) return;
    if (isDirty() && !window.confirm('有未保存的修改，确定放弃并重新从磁盘载入三份配置表吗？')) return;
    loadFromServer(true);
  }

  // 手动补救：不 commit，只把本地领先的提交 push 到 upstream（自动 push 失败 / 之前留下的 unpushed 提交）。
  function pushToRemote() {
    if (!state || !loaded || pushing || committing || saving || loading) return;
    if (!gitInfo || !gitInfo.available || !gitInfo.hasUpstream) {
      showErrorBanner('无法推送：当前分支没有可用的 upstream。');
      showToast('无法推送：当前分支没有 upstream', 'error');
      return;
    }
    if ((gitInfo.ahead || 0) <= 0) return;
    pushing = true;
    hideErrorBanner();
    updateStatuses();
    updateCommitControls();
    fetch('/api/push', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
      body: JSON.stringify({})
    }).then(function (res) {
      return res.json().catch(function () { return {}; }).then(function (body) { return { res: res, body: body }; });
    }).then(function (r) {
      pushing = false;
      if (r.body && r.body.git) gitInfo = r.body.git;
      if (r.res.ok && r.body && r.body.ok && r.body.pushed === true) {
        recompute();
        hideErrorBanner();
        var h = r.body.short || ((gitInfo.head && gitInfo.head.short) || '');
        showToast('已推送到远端：' + h + '（' + ((r.body.upstream || gitInfo.upstream) || 'origin') + '）', 'ok');
      } else {
        recompute();
        var why = (r.body && r.body.error) ? r.body.error : ('HTTP ' + r.res.status);
        showErrorBanner('推送失败：' + why + '。本地提交已保留，可修正后点「推送到远端」重试。');
        showToast('推送失败：' + why, 'error');
      }
      updateStatuses();
      updateCommitControls();
    }).catch(function (err) {
      pushing = false;
      updateStatuses();
      updateCommitControls();
      showErrorBanner('推送失败：无法连接本地服务器（' + (err && err.message ? err.message : err) + '）。本地提交已保留，可稍后重试。');
      showToast('推送失败：无法连接本地服务器', 'error');
    });
  }

  // ===================== 侧栏折叠 =====================

  function setSidebarCollapsed(collapsed) {
    els.appShell.classList.toggle('sidebar-collapsed', !!collapsed);
    els.btnSidebarToggle.setAttribute('aria-expanded', collapsed ? 'false' : 'true');
  }

  // ===================== 事件绑定与初始化 =====================

  function cacheElements() {
    els = {
      appShell: $('app-shell'),
      modeBadge: $('mode-badge'),
      btnReload: $('btn-reload'),
      btnSave: $('btn-save'),
      btnSidebarToggle: $('btn-sidebar-toggle'),
      topChangeCount: $('top-change-count'),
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
      countCategories: $('count-categories'),
      countSettings: $('count-settings'),
      countRarities: $('count-rarities'),
      countUpgrades: $('count-upgrades'),
      countConsumables: $('count-consumables'),
      countLocalization: $('count-localization'),
      gitSidebar: $('git-sidebar'),
      btnSidebarClose: $('btn-sidebar-close'),
      gitChangeCount: $('git-change-count'),
      gitBranch: $('git-branch'),
      gitHead: $('git-head'),
      gitNotice: $('git-notice'),
      gitDiffWrap: $('git-diff-wrap'),
      gitEmpty: $('git-empty'),
      gitTableList: $('git-table-list'),
      btnOpenCommit: $('btn-open-commit'),
      gitPushRow: $('git-push-row'),
      btnPush: $('btn-push'),
      gitPushState: $('git-push-state'),
      commitModal: $('commit-modal'),
      commitTableList: $('commit-table-list'),
      commitTableCount: $('commit-table-count'),
      commitDiffGrid: $('commit-diff-grid'),
      commitDiffTitle: $('commit-diff-title'),
      commitDiffSummary: $('commit-diff-summary'),
      commitDiffNote: $('commit-diff-note'),
      commitError: $('commit-error'),
      btnCancelCommit: $('btn-cancel-commit'),
      btnCloseCommit: $('btn-close-commit'),
      commitMessage: $('commit-message'),
      btnCommit: $('btn-commit'),
      enContextMenu: $('en-context-menu'),
      ctxSyncEn: $('ctx-sync-en'),
      ctxEnRevert: $('ctx-en-revert'),
      cellRevertMenu: $('cell-revert-menu'),
      cellRevertTarget: $('cell-revert-target'),
      ctxCellRevert: $('ctx-cell-revert'),
      gitTableContextMenu: $('git-table-context-menu'),
      gitTableRevertTarget: $('git-table-revert-target'),
      ctxGitTableRevert: $('ctx-git-table-revert'),
      rowContextMenu: $('row-context-menu'),
      ctxRowDelete: $('ctx-row-delete'),
      ctxRowInsertNext: $('ctx-row-insert-next'),
      ctxRowAppend: $('ctx-row-append')
    };
  }

  function bindEvents() {
    els.btnSave.addEventListener('click', save);
    els.btnReload.addEventListener('click', reload);
    els.btnOpenCommit.addEventListener('click', openCommitModal);
    els.btnPush.addEventListener('click', pushToRemote);
    els.btnCancelCommit.addEventListener('click', closeCommitModal);
    els.btnCloseCommit.addEventListener('click', closeCommitModal);
    els.commitModal.addEventListener('mousedown', function (e) {
      if (e.target === els.commitModal) closeCommitModal();
    });
    els.commitTableList.addEventListener('change', updateCommitControls);
    els.commitTableList.addEventListener('click', function (e) {
      var btn = (e.target && e.target.closest) ? e.target.closest('[data-commit-preview]') : null;
      if (btn) setCommitPreview(btn.getAttribute('data-commit-preview'));
    });
    els.btnCommit.addEventListener('click', commit);
    els.commitMessage.addEventListener('input', updateCommitControls);

    els.btnSidebarToggle.addEventListener('click', function () {
      setSidebarCollapsed(!els.appShell.classList.contains('sidebar-collapsed'));
    });
    els.btnSidebarClose.addEventListener('click', function () { setSidebarCollapsed(true); });

    Array.prototype.forEach.call(document.querySelectorAll('.tab'), function (btn) {
      btn.addEventListener('click', function () { switchTab(btn.dataset.tab); });
    });

    els.tableHost.addEventListener('input', onHostInput);
    els.tableHost.addEventListener('change', onHostChange);
    els.tableHost.addEventListener('click', onHostClick);
    els.tableHost.addEventListener('contextmenu', onHostContextMenu);
    // 右键 # 行号时阻止 mousedown 默认行为，避免抢走当前输入焦点（右键不改变选中焦点）。
    els.tableHost.addEventListener('mousedown', function (e) {
      if (e.button === 2 && e.target && e.target.closest && e.target.closest('td.row-num[data-row-num]')) e.preventDefault();
    });
    els.tableScroll.addEventListener('scroll', function () { hideCtxMenu(); hideRowCtxMenu(); hideCellRevertMenu(); hideGitTableCtxMenu(); }, { passive: true });
    window.addEventListener('scroll', function () { hideCtxMenu(); hideRowCtxMenu(); hideCellRevertMenu(); hideGitTableCtxMenu(); }, { passive: true });
    window.addEventListener('resize', function () { hideCtxMenu(); hideRowCtxMenu(); hideCellRevertMenu(); hideGitTableCtxMenu(); });

    document.addEventListener('mousedown', function (e) {
      var insideEn = !!(e.target && e.target.closest && e.target.closest('#en-context-menu'));
      var insideRow = !!(e.target && e.target.closest && e.target.closest('#row-context-menu'));
      var insideCell = !!(e.target && e.target.closest && e.target.closest('#cell-revert-menu'));
      var insideGitTable = !!(e.target && e.target.closest && e.target.closest('#git-table-context-menu'));
      if (!els.enContextMenu.hidden && !insideEn) hideCtxMenu();
      if (!els.rowContextMenu.hidden && !insideRow) hideRowCtxMenu();
      if (!els.cellRevertMenu.hidden && !insideCell) hideCellRevertMenu();
      if (!els.gitTableContextMenu.hidden && !insideGitTable) hideGitTableCtxMenu();
    }, true);
    els.ctxSyncEn.addEventListener('click', function () {
      var t = ctxTarget;
      hideCtxMenu();
      if (t && !isNaN(t.index)) performSync(t.table, t.index, t.field);
    });
    els.ctxEnRevert.addEventListener('click', function () {
      var t = ctxTarget;
      hideCtxMenu();
      if (t && !isNaN(t.index)) revertCellToHead(t.table, t.index, t.field);
    });
    els.ctxCellRevert.addEventListener('click', function () {
      var t = cellRevertTarget;
      hideCellRevertMenu();
      if (t && !isNaN(t.index)) revertCellToHead(t.table, t.index, t.field);
    });
    els.ctxGitTableRevert.addEventListener('click', function () {
      var t = gitTableCtxTarget;
      hideGitTableCtxMenu();
      if (t && t.table) revertTableToHead(t.table);
    });
    els.ctxRowDelete.addEventListener('click', function () {
      var i = rowCtxTarget;
      hideRowCtxMenu();
      if (i !== null && !isNaN(i)) handleDeleteItem(i);
    });
    els.ctxRowInsertNext.addEventListener('click', function () {
      var i = rowCtxTarget;
      hideRowCtxMenu();
      if (i !== null && !isNaN(i)) handleInsertAfter(i);
    });
    els.ctxRowAppend.addEventListener('click', function () {
      hideRowCtxMenu();
      handleAddItem();
    });

    els.gitTableList.addEventListener('click', function (e) {
      var btn = e.target && e.target.closest ? e.target.closest('.git-table-btn') : null;
      if (!btn) return;
      var tab = btn.dataset.gitTable;
      if (tab && TAB_META[tab]) switchTab(tab);
    });
    els.gitTableList.addEventListener('contextmenu', function (e) {
      var btn = e.target && e.target.closest ? e.target.closest('.git-table-btn[data-git-table]') : null;
      if (!btn) return;
      e.preventDefault();
      hideCtxMenu();
      hideRowCtxMenu();
      hideCellRevertMenu();
      if (!gitInfo || !gitInfo.available || !gitInfo.baseline) {
        showToast('没有可用的 HEAD 基线，无法回退该表', 'error');
        return;
      }
      var table = btn.dataset.gitTable;
      var lg = logicalGroupsNow();
      var g = null;
      for (var gi = 0; gi < lg.groups.length; gi++) if (lg.groups[gi].id === table) g = lg.groups[gi];
      if (!g || g.count === 0) return;
      showGitTableCtxMenu(e.clientX, e.clientY, { table: table, label: g.label, count: g.count });
    });

    els.tableTools.addEventListener('input', function (e) {
      if (e.target && e.target.id === 'loc-filter') handleFilterInput(e.target.value);
    });
    els.tableTools.addEventListener('click', function (e) {
      if (e.target && e.target.id === 'btn-add-loc') handleAddLoc();
      else if (e.target && e.target.id === 'btn-add-item') handleAddItem();
      else if (e.target && e.target.id === 'btn-add-category') handleAddCategory();
    });

    els.validationList.addEventListener('click', function (e) {
      var btn = e.target && e.target.closest ? e.target.closest('.validation-link') : null;
      if (!btn) return;
      focusError(btn.dataset.errTable, btn.dataset.errIndex, btn.dataset.errField);
    });

    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape') {
        hideCtxMenu();
        hideRowCtxMenu();
        hideCellRevertMenu();
        hideGitTableCtxMenu();
        if (els.commitModal && !els.commitModal.hidden) closeCommitModal();
      }
      if ((e.ctrlKey || e.metaKey) && !e.altKey && (e.key === 's' || e.key === 'S')) {
        e.preventDefault();
        if (loaded && validation.ok && !saving && !loading && !committing) save();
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
    window.__configEditor = {
      getState: function () { return state; },
      getValidation: function () { return validation; },
      getDiff: function () { return diff; },
      getGit: function () { return gitInfo; },
      getServerInfo: function () { return serverInfo; },
      getLogicalGroups: function () { return logicalGroupsNow(); },
      isDirty: isDirty
    };
    if (window.innerWidth < 1180) setSidebarCollapsed(true);

    if (location.protocol === 'file:' || location.protocol === 'null') {
      showOffline();
      return;
    }
    loadFromServer(false);
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
