using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatchDoll.Editor
{
    /// <summary>异步预约本机Windows构建，结果写入文件；连接超时后不能重复发起构建。</summary>
    public static class BuildDelivery
    {
        private const string RunningKey = "CatchDoll_WindowsBuildRunning";
        private const string ReportPath = "docs/reports/windows-build-result.txt";
        public static string StartWindows()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling) return "拒绝构建：请先退出Play并等待编译完成。";
            // PlushFabric 的附加灯循环按当前 Forward 管线编写；如改到 Forward+/Deferred，先补 shader 再允许构建。
            foreach (var renderer in new[]{"Assets/Settings/URP-HighFidelity-Renderer.asset","Assets/Settings/URP-Balanced-Renderer.asset","Assets/Settings/URP-Performant-Renderer.asset"})
                if (File.Exists(renderer) && !File.ReadAllText(renderer).Contains("m_RenderingMode: 0")) return "拒绝构建：PlushFabric 仅支持 Forward，渲染器不是 Forward：" + renderer;
            if (SessionState.GetBool(RunningKey,false) || BuildPipeline.isBuildingPlayer) return "已有构建任务，读取结果文件，不要重复发起。";
            foreach(var name in new[]{"CatchDoll/PlushFabric","CatchDoll/UIHoloFoil"})
            {
                var shader=Shader.Find(name);
                if(shader==null || ShaderUtil.ShaderHasError(shader)) return "拒绝构建：着色器缺失或有错误："+name;
            }
            EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();
            Directory.CreateDirectory("docs/reports");
            File.WriteAllText(ReportPath,"构建中，开始时间："+DateTime.Now.ToString("O"));
            SessionState.SetBool(RunningKey,true);
            EditorApplication.delayCall += Build;
            return "构建已预约。输出 Builds/Windows/PlushReserve.exe；结果 docs/reports/windows-build-result.txt。";
        }
        private static void Build()
        {
            try
            {
                Directory.CreateDirectory("Builds/Windows");
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone,ScriptingImplementation.Mono2x);
                PlayerSettings.runInBackground=true;
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                    locationPathName="Builds/Windows/PlushReserve.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None
                });
                var s=result.summary;
                string text="结果="+s.result+"\n错误="+s.totalErrors+"\n警告="+s.totalWarnings+"\n字节="+s.totalSize+"\n耗时="+s.totalTime+"\n路径="+s.outputPath;
                if(s.result==BuildResult.Succeeded)
                {
                    Directory.CreateDirectory("Builds/Windows/ThirdPartyNotices");
                    File.Copy("Assets/Fonts/Licensed/OFL.txt","Builds/Windows/ThirdPartyNotices/Noto-Sans-OFL.txt",true);
                    if(File.Exists("Assets/Fonts/Licensed/OFL-ZCOOLKuaiLe.txt")) File.Copy("Assets/Fonts/Licensed/OFL-ZCOOLKuaiLe.txt","Builds/Windows/ThirdPartyNotices/ZCOOLKuaiLe-OFL.txt",true);
                    if(File.Exists("Assets/Fonts/Licensed/OFL-ZCOOLXiaoWei.txt")) File.Copy("Assets/Fonts/Licensed/OFL-ZCOOLXiaoWei.txt","Builds/Windows/ThirdPartyNotices/ZCOOLXiaoWei-OFL.txt",true);
                    if(File.Exists("docs/第三方资源与字体许可.md")) File.Copy("docs/第三方资源与字体许可.md","Builds/Windows/ThirdPartyNotices/资源与字体许可.md",true);
                    if(File.Exists("docs/交付说明.md")) File.Copy("docs/交付说明.md","Builds/Windows/使用说明.md",true);
                }
                File.WriteAllText(ReportPath,text);Debug.Log(text);
            }
            catch(Exception e){File.WriteAllText(ReportPath,"构建异常："+e);Debug.LogException(e);}
            finally{SessionState.SetBool(RunningKey,false);}
        }
    }
}
