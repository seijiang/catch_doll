using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace CatchDoll.UI
{
    public enum GameLanguage { Chinese = 0, English = 1 }
    [Serializable]
    public class LocalizationEntryRecord { public string key; public string zh; public string en; }
    [Serializable]
    public class LocalizationConfigFile { public LocalizationEntryRecord[] entries; }

    /// <summary>
    /// 界面文本的中英本地化。中文为原文与默认语言；首次启动按 Steam 语言决定，
    /// 读取失败或未登录 Steam 时回退中文；手动切换后写入 PlayerPrefs。
    /// </summary>
    public static partial class GameLocalization
    {
        public const string LanguagePrefKey = "CatchDoll_Language";
        public static event Action LanguageChanged;

        private static bool _initialized;
        static GameLocalization() { AddExtra(); LoadConfigOverrides(); }
        static partial void AddExtra();
        public const string BrandKey = "亿万娃娃屋";
        private static readonly Dictionary<string, string> _enByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _zhByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _enByZh = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>加载网页配表工坊写入的精确词条覆盖；内置字典继续作为未覆盖词条与回退。</summary>
        private static void LoadConfigOverrides()
        {
            ConfigOverrideCount = 0;
            _enByKey.Clear(); _zhByKey.Clear(); _enByZh.Clear();
            LoadCategoryTranslations();
            var asset = Resources.Load<TextAsset>("Config/localization");
            if (asset == null || string.IsNullOrEmpty(asset.text)) return;
            try
            {
                var file = JsonUtility.FromJson<LocalizationConfigFile>(asset.text);
                if (file == null || file.entries == null) return;
                foreach (var e in file.entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.zh) || string.IsNullOrEmpty(e.en)) continue;
                    string key = string.IsNullOrEmpty(e.key) ? e.zh : e.key;
                    _enByKey[key] = e.en;
                    _zhByKey[key] = e.zh;
                    _enByZh[e.zh] = e.en;
                    if (e.zh != key || !Exact.TryGetValue(key, out var old) || old != e.en) ConfigOverrideCount++;
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("localization.json 解析失败，使用内置词典：" + e.Message); }
        }
        /// <summary>类别表（game-config.json categories）的 zh→en：物品仍只存 category=中文显示值，英文显示在本地化词典里补上。</summary>
        private static void LoadCategoryTranslations()
        {
            try
            {
                var asset = Resources.Load<TextAsset>("Config/game-config");
                if (asset == null || string.IsNullOrEmpty(asset.text)) return;
                var file = JsonUtility.FromJson<CatchDoll.Data.GameConfigFile>(asset.text);
                if (file == null || file.categories == null) return;
                foreach (var c in file.categories)
                {
                    if (c == null || string.IsNullOrEmpty(c.zh) || string.IsNullOrEmpty(c.en)) continue;
                    _enByZh[c.zh] = c.en;
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("game-config.json categories 解析失败，类别英文可能缺失：" + e.Message); }
        }
        /// <summary>配表热重载：重新读取 localization.json 覆盖并通知所有本地化文本刷新。</summary>
        public static void ReloadConfigOverrides()
        {
            _bakedBrand = null;
            LoadConfigOverrides();
            LanguageChanged?.Invoke();
        }
        public static int ConfigOverrideCount { get; private set; }
        /// <summary>稳定本地化键的当前中文显示文本；未配置时返回 key 本身。</summary>
        public static string ChineseDisplay(string key)
        {
            if (string.IsNullOrEmpty(key)) return key;
            return _zhByKey.TryGetValue(key, out var zh) && !string.IsNullOrEmpty(zh) ? zh : key;
        }
        public static string BrandChinese => ChineseDisplay(BrandKey);
        public static string BrandCurrent => Translate(BrandKey);
        /// <summary>品牌中文显示是否已被配表改过（用于决定是否用文字标题替换烘焙的 Logo 图）。</summary>
        public static bool IsBrandCustomized => BrandChinese != BrandKey;
        private static string _bakedBrand;
        private static void EnsureBakedBrand()
        {
            if (_bakedBrand != null) return;
            var asset = Resources.Load<TextAsset>("Config/brand-logo");
            string text = asset != null ? asset.text.Trim() : "";
            _bakedBrand = string.IsNullOrEmpty(text) ? BrandKey : text;
        }
        /// <summary>当前烘焙 Marquee.png 字标所写的品牌文字（来自 Resources/Config/brand-logo.txt）。</summary>
        public static string BakedBrand { get { EnsureBakedBrand(); return _bakedBrand; } }
        /// <summary>烘焙字标图上的文字与当前配表品牌中文一致时，直接用图片标题；否则才退回可本地化文字。</summary>
        public static bool IsBakedLogoCurrent => string.Equals(BrandChinese, BakedBrand, StringComparison.Ordinal);
        private static GameLanguage _current = GameLanguage.Chinese;
        public static GameLanguage Current { get { Initialize(); return _current; } }
        public static bool IsEnglish { get { return Current == GameLanguage.English; } }
        public static string LanguageButtonLabel { get { return IsEnglish ? "语言：English" : "语言：中文"; } }

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _current = LoadInitialLanguage();
        }

        private static bool IsQaProcess()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                    if (string.Equals(args[i], "-fairqa", StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        private static GameLanguage LoadInitialLanguage()
        {
            if (PlayerPrefs.HasKey(LanguagePrefKey))
                return PlayerPrefs.GetInt(LanguagePrefKey, 0) == 1 ? GameLanguage.English : GameLanguage.Chinese;
            if (IsQaProcess()) return GameLanguage.Chinese;
            return DetectSteamDefault();
        }

        /// <summary>非中文的 Steam 语言默认英文；中文（含简/繁）为中文；读不到或未登录时中文。</summary>
        public static GameLanguage LanguageFromSteamCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return GameLanguage.Chinese;
            string s = code.Trim().ToLowerInvariant();
            if (s.StartsWith("zh") || s == "schinese" || s == "tchinese" || s == "chinese") return GameLanguage.Chinese;
            return GameLanguage.English;
        }

        private static string TrySteamworksLanguage()
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var apps = asm.GetType("Steamworks.SteamApps", false);
                    if (apps == null) continue;
                    var api = asm.GetType("Steamworks.SteamAPI", false);
                    if (api != null)
                    {
                        var run = api.GetMethod("IsSteamRunning", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                        if (run != null)
                        {
                            object running = run.Invoke(null, null);
                            if (running is bool b && !b) continue;
                        }
                    }
                    var method = apps.GetMethod("GetCurrentGameLanguage", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                    if (method == null) continue;
                    string value = method.Invoke(null, null) as string;
                    if (!string.IsNullOrEmpty(value)) return value;
                }
            }
            catch { }
            return null;
        }

        private static string TrySteamRegistryLanguage()
        {
            try
            {
                string account = QuerySteamRegistryValue("AutoLoginUser");
                if (string.IsNullOrEmpty(account)) return null;
                return QuerySteamRegistryValue("Language");
            }
            catch { return null; }
        }

        // Unity 的 Mono 默认引用不含 Microsoft.Win32.Registry；用系统只读查询，避免新增依赖。
        private static string QuerySteamRegistryValue(string name)
        {
            try
            {
                var psi = new ProcessStartInfo("reg.exe", "query \"HKCU\\Software\\Valve\\Steam\" /v " + name)
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return null;
                    string output = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(800)) { try { p.Kill(); } catch { } return null; }
                    if (p.ExitCode != 0) return null;
                    var m = Regex.Match(output, @"REG_SZ\s+(\S+)");
                    return m.Success ? m.Groups[1].Value : null;
                }
            }
            catch { return null; }
        }

        public static GameLanguage DetectSteamDefault()
        {
            string code = TrySteamworksLanguage();
            if (string.IsNullOrEmpty(code)) code = TrySteamRegistryLanguage();
            return string.IsNullOrEmpty(code) ? GameLanguage.Chinese : LanguageFromSteamCode(code);
        }

        public static void SetLanguage(GameLanguage language, bool persist = true)
        {
            Initialize();
            _current = language;
            if (persist)
            {
                PlayerPrefs.SetInt(LanguagePrefKey, language == GameLanguage.English ? 1 : 0);
                PlayerPrefs.Save();
            }
            try { LanguageChanged?.Invoke(); } catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }

        public static string T(string chinese) { return Translate(chinese); }

        /// <summary>用于打开设置时刷新依赖语言的按钮标签；不改变语言。</summary>
        public static void Refresh() { try { LanguageChanged?.Invoke(); } catch (Exception e) { UnityEngine.Debug.LogException(e); } }

        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "亿万娃娃屋", "Giant Dollhouse" },
            { "抓空娃娃山，凑齐一亿就逃跑", "Clear the dolls. Make ¥100M. Escape!" },
            { "开始游戏", "Start Game" },
            { "自由模式", "Free Mode" },
            { "设置", "Settings" },
            { "游戏设置", "Game Settings" },
            { "退出游戏", "Quit Game" },
            { "暂停", "Paused" },
            { "继续游戏", "Resume" },
            { "音效设置", "Audio Settings" },
            { "图鉴", "Collection" },
            { "操作说明", "Controls" },
            { "重新开始", "Restart" },
            { "关闭", "Close" },
            { "返回", "Back" },
            { "语言", "Language" },
            { "全屏", "Fullscreen" },
            { "分辨率", "Resolution" },
            { "分辨率：全屏", "Resolution: Fullscreen" },
            { "分辨率：1920×1080", "Resolution: 1920×1080" },
            { "分辨率：1600×900", "Resolution: 1600×900" },
            { "分辨率：1366×768", "Resolution: 1366×768" },
            { "分辨率：1280×720", "Resolution: 1280×720" },
            { "分辨率：1024×768", "Resolution: 1024×768" },
            { "全屏：开", "Fullscreen: On" },
            { "全屏：关", "Fullscreen: Off" },
            { "全屏：On", "Fullscreen: On" },
            { "全屏：Off", "Fullscreen: Off" },
            { "语言：中文", "Language: Chinese" },
            { "语言：English", "Language: English" },
            { "语言：英文", "Language: English" },
            { "中文", "中文" },
            { "跳过", "Skip" },
            { "跳过 · Esc", "Skip · Esc" },
            { "这是哪？", "Where am I?" },
            { "我怎么在这？", "Why am I here?" },
            { "欢迎来到巨型娃娃屋", "Welcome to the Giant Doll House." },
            { "只有赚到一个亿才能离开哦", "You need one hundred million to leave." },
            { "往前走看看吧", "Go ahead and take a look around." },
            { "鼠标", "Mouse" },
            { "滚轮", "Wheel" },
            { "空格", "Space" },
            { "移动（自由区 / 天车）", "Move (roam / crane)" },
            { "接管 / 退出操控台", "Take over / exit console" },
            { "移动环视，抓取时拖动转向", "Look around; drag to turn while grabbing" },
            { "抓取时缩放视角", "Scroll to zoom while grabbing" },
            { "下爪，再按一次停止", "Drop claw; press again to stop" },
            { "切换视角", "Switch camera" },
            { "暂停 / 继续", "Pause / resume" },
            { "打开/关闭商店", "Open / close shop" },
            { "按Tab打开商店", "Tab: Shop" },
            { "大门钥匙", "Gate Key" },
            { "我：", "Me:" },
            { "欢迎来到新的试炼", "Welcome to your next trial." },
            { "试着活下来吧", "Try to survive." },
            { "敬请期待", "Coming Soon" },
            { "更大的娃娃屋", "A Bigger Dollhouse" },
            { "新目标：10 亿", "New goal: ¥1 billion" },
            { "所有的钱，凝成一把钥匙", "All that money becomes one key." },
            { "钥匙飞向大门", "The key flies to the door." },
            { "门开了……", "The door opens..." },
            { "打开娃娃", "Open Dolls" },
            { "能力强化", "Upgrades" },
            { "稀有品相：开卡 4★ 起", "Rare grade: cards 4★ and up" },
            { "珍品品相：开卡 5★ 起", "Treasure grade: cards 5★ and up" },
            { "单抽", "Single" },
            { "十连", "Ten" },
            { "全开", "Open All" },
            { "仓库需 10 只", "Need 10 dolls in stock" },
            { "仓库暂无娃娃", "No dolls in stock" },
            { "可用余额", "Balance" },
            { "夹取中：爪类强化将在本次夹取结束后生效", "Grabbing: claw upgrades apply after this grab" },
            { "全部", "All" },
            { "3★ 精良", "3★ Fine" },
            { "4★ 史诗", "4★ Epic" },
            { "5★ 传说", "5★ Legend" },
            { "6★ 神话", "6★ Mythic" },
            { "精良", "Fine" },
            { "史诗", "Epic" },
            { "传说", "Legend" },
            { "神话", "Mythic" },
            { "成功逃离娃娃屋！", "You escaped the Dollhouse!" },
            { "继续收集", "Keep Collecting" },
            { "重新开始？", "Restart?" },
            { "继续当前旅程", "Keep Playing" },
            { "确认重新开始", "Confirm Restart" },
            { "重新开始会清空资金、强化、图鉴与娃娃仓库，\n且无法恢复。\n\n确定要重新开始吗？", "Restarting clears your money, upgrades, collection and doll stock.\nThis cannot be undone.\n\nAre you sure you want to restart?" },
            { "重新开始！新的 1 亿挑战来了", "Restarted! A fresh ¥100 million challenge awaits." },
            { "重新开始会清空资金、强化、娃娃仓库和其他进度，\n图鉴会保留，并继续留在自由模式。\n\n确定要重新开始吗？", "Restarting clears money, upgrades, doll stock and other progress.\nYour collection is kept, and you stay in Free Mode.\n\nAre you sure?" },
            { "重新开始会清空资金、强化、娃娃仓库和其他进度，\n图鉴会保留，将从新档继续游戏。\n\n确定要重新开始吗？", "Restarting clears money, upgrades, doll stock and other progress.\nYour collection is kept. You will continue from a fresh save.\n\nAre you sure?" },
            { "自由模式重新开始：资金与强化已重置，图鉴保留", "Free Mode restarted: money and upgrades reset. Collection kept." },
            { "WASD或者滑动左下角轮盘选择抓取位置", "Use WASD or drag the joystick at the bottom left to choose where to grab." },
            { "按空格或者点击下方按钮开始抓取，可再按一次提前结束抓取", "Press Space or tap the button below to start grabbing. Press again to end early." },
            { "按Tab或者点击右下角打开商店，可以抽卡或者进行强化", "Press Tab or tap the bottom-right shop to pull cards and upgrade." },
            { "下一步", "Next" },
            { "知道了", "Got it" },
            { "再看一遍", "Show again" },
            { "本批藏品", "This Batch" },
            { "一键全翻", "Reveal All" },
            { "再拆", "Open Again" },
            { "收钱离场", "Collect & Leave" },
            { "点击拆开", "Tap to Open" },
            { "点击翻开", "Tap to flip" },
            { "暂无描述", "No description" },
            { "单抽拆封", "Single Pull" },
            { "点击礼盒或按回车拆开", "Click the gift or press Enter to open" },
            { "草莓奶油下，藏着一件了不得的宝贝！", "Something precious is hiding below!" },
            { "咦，有件藏品在闪闪发光～", "Ooh, something is sparkling!" },
            { "软乎乎的，好像藏着惊喜。", "So soft... a nice surprise!" },
            { "拆开看看，里面藏着什么？", "Open it and see what's inside." },
            { "幸运加成已激活！", "Lucky boost activated!" },
            { "1亿到手！大门钥匙已到手", "¥100M reached! The gate key is yours." },
            { "出口禁夹", "No drop at exit" },
            { "停止", "Stop" },
            { "夹紧中", "Gripping" },
            { "上升中", "Rising" },
            { "送往出口", "Delivering" },
            { "放下中", "Lowering" },
            { "下爪", "Drop" },
            { "尚未入藏", "Not collected yet" },
            { "累计成交", "Total sales" },
            { "收藏旅程", "Collector journey" },
            { "抓获", "Dolls caught" },
            { "开启", "Opened" },
            { "最高单件", "Best single item" },
            { "未发现 · ", "Unknown · " },
            { " · 已入藏", " · Collected" },
            { " · 尚未入藏，抽到后解锁记录", " · Not collected; pull to unlock records" },
            { "成交价 ", "Sale price " },
            { "最高成交 ", "Best sale " },
            { " · 已收藏 ×", " · Owned ×" },
            { "触发富豪竞价 · 整批加价 +", "Lucky bidder bonus: +" },
            { "（不计入面价）", " (not included in face value)" },
            { "已满级", "MAX" },
            { "升级", "Upgrade" },
            { "使用", "Use" },
            { "强化成功！", "Upgraded!" },
            { "无", "None" },
            { "已强化 · ", "Upgraded: " },
            { "（本次夹取结束后生效）", " (applies after this grab)" },
            { "点金已生效 · ", "Golden blessing: " },
            { " 只娃娃升品质", " dolls upgraded" },
            { "幸运加成剩余 ", "Lucky boost: " },
            { "最近获得：还没有入仓记录", "Recent: No items yet" },
            { "最近获得：", "Recent: " },
            { "还没有娃娃，先去抓一只", "No dolls yet. Catch one first!" },
            { "F  接管操控台", "F  Use console" },
            { "F  用钥匙打开大门", "F  Use gate key" },
            { "仓库空了", "Stock empty" },
            { "再拆 ", "Open " },
            { " 件", " more" },
            { "跳过演出", "Skip Intro" },
            { "继续", "Continue" },
            { "确定", "Confirm" },
            { "取消", "Cancel" },
            { "图鉴详情", "Collection Details" },
            { "稀有度", "Rarity" },
            { "已入藏", "Collected" },
            { "未发现", "Undiscovered" },
            { "极品", "Treasure" },
            { "普通娃", "Normal dolls" },
            { "优质娃", "Quality dolls" },
            { "稀有娃", "Rare dolls" }
        };

        private static string MatchPattern(string text)
        {
            Match m;
            m = Regex.Match(text, @"^新目标：([\d.]+) 亿$");
            if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double nextYi))
            {
                double yuan = nextYi * 100_000_000d;
                return yuan >= 1_000_000_000d
                    ? "New goal: ¥" + (yuan / 1_000_000_000d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " billion"
                    : "New goal: ¥" + (yuan / 1_000_000d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "M";
            }
            m = Regex.Match(text, @"^抓空娃娃山，凑齐([\d.]+)亿就逃跑$");
            if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tagYi))
                return "Clear the dolls. Make ¥" + (tagYi * 100d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "M. Escape!";
            m = Regex.Match(text, @"^([\d.]+)亿到手！大门钥匙已到手$");
            if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double reachedYi))
                return "¥" + (reachedYi * 100d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "M reached! The gate key is yours.";
            m = Regex.Match(text, @"^重新开始！新的 ([\d.]+) 亿挑战来了$");
            if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double restartYi))
                return "Restarted! A fresh ¥" + (restartYi * 100d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " million challenge awaits.";
            m = Regex.Match(text, @"^新目标 (¥[\d,]+)  ·  (.+)%$");
            if (m.Success) return $"New goal {m.Groups[1].Value}  ·  {m.Groups[2].Value}%";
            m = Regex.Match(text, @"^逃离目标 (¥[\d,]+)  ·  (.+)%$");
            if (m.Success) return $"Goal {m.Groups[1].Value}  ·  {m.Groups[2].Value}%";
            m = Regex.Match(text, @"^音效 (\d+)$");
            if (m.Success) return $"Audio {m.Groups[1].Value}";
            m = Regex.Match(text, @"^等级 (\d+) / (\d+)$");
            if (m.Success) return $"Level {m.Groups[1].Value} / {m.Groups[2].Value}";
            m = Regex.Match(text, @"^1-24只，本次升(\d+)只$");
            if (m.Success) return $"1-24 dolls; this use: {m.Groups[1].Value}";
            m = Regex.Match(text, @"^从上往下升级普通娃\n1-24只，本次升(\d+)只$");
            if (m.Success) return $"Upgrade top dolls\n1-24 · use: {m.Groups[1].Value}";
            if (text == "1-24只，不足24只全升") return "Upgrade normal dolls from the top\n1-24 dolls; all if fewer than 24";
            m = Regex.Match(text, @"^最近获得：入仓 \+(\d+) 只（含优质、稀有娃娃）$");
            if (m.Success) return $"Recent: Collected +{m.Groups[1].Value} dolls (including Quality & Rare dolls)";
            m = Regex.Match(text, @"^最近获得：入仓 \+(\d+) 只（含优质娃娃）$");
            if (m.Success) return $"Recent: Collected +{m.Groups[1].Value} dolls (including Quality dolls)";
            m = Regex.Match(text, @"^最近获得：入仓 \+(\d+) 只（含稀有娃娃）$");
            if (m.Success) return $"Recent: Collected +{m.Groups[1].Value} dolls (including Rare dolls)";
            m = Regex.Match(text, @"^最近获得：入仓 \+(\d+) 只$");
            if (m.Success) return $"Recent: Collected +{m.Groups[1].Value} dolls";
            m = Regex.Match(text, @"^已收集 (\d+) / (\d+) 件 · 点击查看详情$");
            if (m.Success) return $"Collected {m.Groups[1].Value} / {m.Groups[2].Value} · Tap for details";
            m = Regex.Match(text, @"^最高 (¥[\d.,]+[KMB]?) · ×(\d+)$");
            if (m.Success) return $"Best {m.Groups[1].Value} · ×{m.Groups[2].Value}";
            m = Regex.Match(text, @"^最高成交 (¥[\d.,]+[KMB]?) · 已收藏 ×(\d+)$");
            if (m.Success) return $"Best sale {m.Groups[1].Value} · Owned ×{m.Groups[2].Value}";
            m = Regex.Match(text, @"^幸运加成剩余 (\d+) 抽$");
            if (m.Success) return $"Lucky boost: {m.Groups[1].Value} draws left";
            m = Regex.Match(text, @"^在仓品质 · 普通×(\d+) 优质×(\d+) 稀有×(\d+)$");
            if (m.Success) return $"In stock · Common×{m.Groups[1].Value} Quality×{m.Groups[2].Value} Rare×{m.Groups[3].Value}";
            m = Regex.Match(text, @"^入仓 \+(\d+) 只(.+)?$");
            if (m.Success)
            {
                string suffix = m.Groups[2].Success ? m.Groups[2].Value : "";
                if (suffix == "（含优质娃娃）") suffix = " (including Quality dolls)";
                else if (suffix == "（含稀有娃娃）") suffix = " (including Rare dolls)";
                else if (suffix == "（含优质、稀有娃娃）") suffix = " (including Quality & Rare dolls)";
                return $"Collected +{m.Groups[1].Value} dolls{suffix}";
            }
            m = Regex.Match(text, @"^整批拆封 ×(\d+)$");
            if (m.Success) return $"Open batch ×{m.Groups[1].Value}";
            m = Regex.Match(text, @"^再拆 (\d+) 件$");
            if (m.Success) return $"Open {m.Groups[1].Value} more";
            m = Regex.Match(text, @"^(\d+) 件$");
            if (m.Success) return $"{m.Groups[1].Value} more";
            m = Regex.Match(text, @"^([3-6])★ (精良|史诗|传说|神话)出货！$");
            if (m.Success) return $"{m.Groups[1].Value}★ {Translate(m.Groups[2].Value)} pull!";
            m = Regex.Match(text, @"^已强化 · (.+)（本次夹取结束后生效）$");
            if (m.Success) return $"Upgraded: {Translate(m.Groups[1].Value)} (applies after this grab)";
            m = Regex.Match(text, @"^爪径 ×([\d.]+) · (\d+) 瓣$");
            if (m.Success) return $"Claw span ×{m.Groups[1].Value} · {m.Groups[2].Value} prongs";
            m = Regex.Match(text, @"^×([\d.]+) · (\d+) 瓣$");
            if (m.Success) return $"×{m.Groups[1].Value} · {m.Groups[2].Value} prongs";
            m = Regex.Match(text, @"^整批加价概率 ([\d.]+)%$");
            if (m.Success) return $"Batch bonus chance {m.Groups[1].Value}%";
            m = Regex.Match(text, @"^([\d.]+)%（\+面价）$");
            if (m.Success) return $"{m.Groups[1].Value}% (+face value)";
            m = Regex.Match(text, @"^已收集 (\d+) / (\d+) 件$");
            if (m.Success) return $"Collected {m.Groups[1].Value} / {m.Groups[2].Value}";
            return null;
        }

        public static string Translate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (Current != GameLanguage.English)
                return _zhByKey.TryGetValue(text, out var zhDisplay) && !string.IsNullOrEmpty(zhDisplay) ? zhDisplay : text;
            bool hasChinese = false;
            for (int i = 0; i < text.Length; i++) if (text[i] >= '\u4e00' && text[i] <= '\u9fff') { hasChinese = true; break; }
            if (!hasChinese) return text;
            text = NormalizeCurrencyForEnglish(text);
            // 配表覆盖优先：既支持代码用的稳定 key，也支持表格里改过中文后的当前文本。
            if (_enByKey.TryGetValue(text, out var cfgEn)) return cfgEn;
            if (_enByZh.TryGetValue(text, out cfgEn)) return cfgEn;
            if (Exact.TryGetValue(text, out var exact)) return exact;
            string pattern = MatchPattern(text);
            if (pattern != null) return pattern;
            // 动态组合文本：先匹配完整缩写，再做长片段替换（只替换中文，不动价格/数字/标签）。
            string result = text;
            result = result.Replace("分辨率：", "Resolution: ");
            if (result.Contains("售价 ")) result = result.Replace("售价 ", "Sale price ");
            result = result.Replace("爪径 ", "Claw span ").Replace("夹持力 ", "Grip ").Replace("幸运权重 ", "Luck weight ")
                .Replace("整批加价概率 ", "Batch bonus chance ").Replace("整批加价 +", "Batch bonus +")
                .Replace("速度 ", "Speed ").Replace(" 瓣", " prongs").Replace("（+面价）", "% (+face value)").Replace("（+面价）", " (+face value)")
                .Replace("（含优质、稀有娃娃）", " (including Quality & Rare dolls)")
                .Replace("（含优质娃娃）", " (including Quality dolls)")
                .Replace("（含稀有娃娃）", " (including Rare dolls)")
                .Replace("入仓 +", "Collected +")
                .Replace("稀有娃娃 × ", "Rare dolls × ").Replace("珍品娃娃 × ", "Treasure dolls × ")
                .Replace("在仓品质 · ", "In stock · ").Replace("普通×", "Common×").Replace("优质×", "Quality×").Replace("稀有×", "Rare×")
                .Replace("未发现 · ", "Unknown · ").Replace("已强化 · ", "Upgraded: ")
                .Replace("点金已生效 · ", "Golden blessing: ").Replace(" 只娃娃升品质", " dolls upgraded")
                .Replace("（本次夹取结束后生效）", " (applies after this grab)")
                .Replace("尚未入藏", "Not collected yet").Replace("暂无描述", "No description").Replace("已收藏 ×", "Owned ×");
            result = result.Replace(" · 整批加价 +", " · Batch bonus +");
            result = result.Replace("出货！", " pull!");
            foreach (var kv in Exact)
            {
                if (kv.Key.Length < 2 || !result.Contains(kv.Key)) continue;
                if (kv.Key == "精良" || kv.Key == "史诗" || kv.Key == "传说" || kv.Key == "神话" || kv.Key == "关闭") continue;
                result = result.Replace(kv.Key, kv.Value);
            }
            return result;
        }

        /// <summary>英文界面把「¥20.61万」这类中文单位改成更短的 K/M 写法，避免数字行变长溢出。</summary>
        private static string NormalizeCurrencyForEnglish(string text)
        {
            if (text.IndexOf('¥') < 0 || (text.IndexOf('万') < 0 && text.IndexOf('亿') < 0)) return text;
            text = Regex.Replace(text, @"¥(\d+(?:\.\d+)?)亿", m =>
            {
                double v; if (!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return m.Value;
                return "¥" + (v * 100d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "M";
            });
            text = Regex.Replace(text, @"¥(\d+(?:\.\d+)?)万", m =>
            {
                double v; if (!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return m.Value;
                double yuan = v * 10000d;
                if (yuan >= 1000000d) return "¥" + (yuan / 1000000d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "M";
                if (yuan >= 1000d) return "¥" + (yuan / 1000d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "K";
                return "¥" + yuan.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            });
            return text;
        }
    }

    /// <summary>
    /// 挂在所有界面 TMP 文本上：记录中文原文，按当前语言自动显示；支持运行中即时切换。
    /// 游戏脚本继续写中文原文，无需在每处调用翻译。
    /// </summary>
    public sealed class LocalizedText : MonoBehaviour
    {
        private TMP_Text _label;
        private string _source = "";
        private string _shown = "";
        private bool _subscribed, _captured;

        private void Awake() { Capture(); }
        private void OnEnable()
        {
            Capture();
            if (_label != null && _shown != null)
            {
                string now = _label.text ?? "";
                if (now != _shown && now != GameLocalization.Translate(_source)) _source = now;
            }
            if (!_subscribed) { GameLocalization.LanguageChanged += Refresh; _subscribed = true; }
            Refresh();
        }
        private void OnDisable()
        {
            if (_subscribed) { GameLocalization.LanguageChanged -= Refresh; _subscribed = false; }
        }
        private void Capture()
        {
            if (_label == null) _label = GetComponent<TMP_Text>();
            if (_label != null && !_captured)
            {
                _source = _label.text ?? "";
                _shown = _source;
                _captured = true;
            }
        }
        private void LateUpdate()
        {
            if (_label == null) return;
            string now = _label.text ?? "";
            if (now != _shown)
            {
                // 游戏脚本重新写入了原文（如刷新 HUD/商店行），以新原文为准再翻译。
                string translatedOld = GameLocalization.Translate(_source);
                if (now != translatedOld) _source = now;
                Refresh();
            }
        }
        private void Refresh()
        {
            if (_label == null) return;
            string target = GameLocalization.Translate(_source);
            _shown = target;
            if (_label.text != target) _label.text = target;
        }
        /// <summary>由脚本提供一篇新的中文原文并立刻刷新到当前语言（用于按钮状态等动态标签）。</summary>
        public void SetSource(string source)
        {
            _source = source ?? "";
            Refresh();
        }
        public string SourceText => _source;
    }
}
