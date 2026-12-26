using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using CatchDoll.Data;
using CatchDoll.UI;

namespace CatchDoll.Editor
{
    /// <summary>
    /// 配表自动刷新（v0.2.8）：轮询网页写入的三份 JSON；变化时自动 AssetDatabase 重新导入。
    /// 处于 Play 时再把 catalog / game-config / localization 热重载进运行时并刷新 HUD，
    /// 不再要求停止 Play 或手动 Ctrl+R（首次安装本脚本需要 Unity 编译一次）。
    /// </summary>
    [InitializeOnLoad]
    public static class ConfigAutoRefresh
    {
        private const string CatalogPath = "Assets/Resources/Catalog/catalog.json";
        private const string ConfigPath = "Assets/Resources/Config/game-config.json";
        private const string LocalizationPath = "Assets/Resources/Config/localization.json";
        private static readonly string[] RelPaths = { CatalogPath, ConfigPath, LocalizationPath };

        private static string _signature;
        private static string _pendingSignature;
        private static double _nextCheckAt;
        private static double _pendingSince = -1;
        private static bool _applying;
        private static bool _reloadQueued;

        public static int ReloadCount { get; private set; }
        public static string LastStatus { get; private set; } = "尚未触发";

        static ConfigAutoRefresh()
        {
            _signature = ComputeSignature();
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static string ComputeSignature()
        {
            var sb = new StringBuilder();
            foreach (var rel in RelPaths)
            {
                try
                {
                    string full = Path.GetFullPath(rel);
                    if (File.Exists(full))
                    {
                        var fi = new FileInfo(full);
                        sb.Append(fi.LastWriteTimeUtc.Ticks).Append(':').Append(fi.Length);
                    }
                    else sb.Append("missing");
                }
                catch (Exception)
                {
                    sb.Append("error");
                }
                sb.Append('|');
            }
            return sb.ToString();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            // 进入/退出 Play 时脚本静态状态会重新初始化即可；这里只清待处理标记，避免切态瞬间误触发。
            _pendingSince = -1;
            _pendingSignature = null;
            _signature = ComputeSignature();
        }

        private static void Tick()
        {
            if (_applying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextCheckAt) return;
            _nextCheckAt = now + 0.35;
            string sig = ComputeSignature();
            if (sig == _signature)
            {
                _pendingSignature = null;
                _pendingSince = -1;
                return;
            }
            if (sig != _pendingSignature)
            {
                _pendingSignature = sig;
                _pendingSince = now;
                return;
            }
            if (now - _pendingSince < 0.25) return;
            _signature = sig;
            _pendingSignature = null;
            _pendingSince = -1;
            Apply();
        }

        private static void Apply()
        {
            _applying = true;
            try
            {
                // ImportAsset 同步导入三份 JSON；AssetDatabase.Refresh 兜底触发依赖刷新。
                foreach (var rel in RelPaths) AssetDatabase.ImportAsset(rel, ImportAssetOptions.ForceUpdate);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
            catch (Exception e)
            {
                LastStatus = "自动导入失败：" + e.Message;
                Debug.LogError("[ConfigAutoRefresh] " + LastStatus);
                _applying = false;
                return;
            }
            _applying = false;

            if (!EditorApplication.isPlaying)
            {
                LastStatus = "已自动导入 Unity（EditMode），下次 Play 生效：" + DateTime.Now.ToString("HH:mm:ss");
                Debug.Log("[ConfigAutoRefresh] 配表已自动导入 Unity；EditMode 下次 Play 生效（无需 Ctrl+R）。");
                return;
            }

            // 在 Play 中：等导入结束后热重载运行时，不退出 Play。
            if (_reloadQueued) return;
            _reloadQueued = true;
            EditorApplication.delayCall += ReloadInPlay;
        }

        private static void ReloadInPlay()
        {
            _reloadQueued = false;
            if (EditorApplication.isUpdating || EditorApplication.isCompiling)
            {
                _reloadQueued = true;
                EditorApplication.delayCall += ReloadInPlay;
                return;
            }
            if (!EditorApplication.isPlaying) return;
            try
            {
                CollectibleIconFactory.ClearCache();
                string err = CollectibleDatabase.ReloadFromResources();
                if (!string.IsNullOrEmpty(err))
                {
                    LastStatus = "重载失败，保留旧配表：" + err;
                    Debug.LogWarning("[ConfigAutoRefresh] " + LastStatus);
                    return;
                }
                GameConfig.Apply(GameStore.UpgradeDefs, GameStore.ConsumableDefs);
                GameLocalization.ReloadConfigOverrides();
                if (GameBootstrap.Instance != null) GameBootstrap.Instance.RefreshAfterConfigHotReload();
                ReloadCount++;
                LastStatus = "Play 热重载完成：" + DateTime.Now.ToString("HH:mm:ss");
                Debug.Log("[ConfigAutoRefresh] Play 热重载完成：物品 " + CollectibleDatabase.AllItems.Count +
                          " 件；game-config Loaded=" + GameConfig.Loaded + "；本地化覆盖=" + GameLocalization.ConfigOverrideCount);
            }
            catch (Exception e)
            {
                LastStatus = "热重载异常（保留旧配表）：" + e.Message;
                Debug.LogError("[ConfigAutoRefresh] " + e);
            }
        }

        /// <summary>立即重新导入（Play 中同时热重载）；菜单与自动化测试入口。</summary>
        public static string ForceReload()
        {
            _signature = ComputeSignature();
            _pendingSignature = null;
            _pendingSince = -1;
            Apply();
            return LastStatus;
        }

        [MenuItem("亿万娃娃屋/立即热重载配表")]
        private static void MenuForceReload()
        {
            string status = ForceReload();
            Debug.Log("[ConfigAutoRefresh] 手动触发：" + status);
        }
    }
}
