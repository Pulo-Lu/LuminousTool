using System.Collections.Generic;
using System.IO;
using Obfuz.Settings;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        // -------------------------Jenkins的传递key----------------------------------
        // private const string c_BuildTargetKey = "BuildTarget";
        // private const string c_BuildEnvironmentKey = "BuildEnvironment";
        // private const string c_BuildPlatformKey = "BuildPlatform";
        // private const string c_ExportProjectKey = "ExportProject";        
        // private const string c_ExportAabKey = "ExportAAB";
        // private const string c_DevelopmentKey = "Development";
        // private const string c_ProfileKey = "Profile";
        // private const string c_LogKey = "Log";
        // private const string c_BuildVersionKey = "BuildVersion";

        // AddressableBin文件名
        private const string c_BinFile = "addressables_content_state.bin";
        
        // 生成热更代码时需要管理的dll集合
        // 热更Dll
        private const string c_HotFixDllName = "Game.dll";
        // AotDll
        private static readonly List<string> AotList = new()
        {
            "mscorlib.dll",
            "System.Core.dll",
            "System.dll",
            "BuiltIn.dll",
            "UniTask.dll",
            "spine-unity.dll",
            "Obfuz.Runtime.dll",
        };
        
        // 当前平台
        public static string Platform => EditorUserBuildSettings.activeBuildTarget.ToString();
        // AotDll 存放地址
        private static string AotDllPath => $"{Application.dataPath}/AddressableScripts/Aot";
        // HotDll 存放地址
        private static string HotDllPath => $"{Application.dataPath}/AddressableScripts/Hot";
        // 项目地址 - 不是Asset开头
        public static string ProjectPath => $"{Path.GetFullPath(Path.Combine(Application.dataPath, ".."))}";
        // AotDll 来源地址
        private static string AotOriginPath =>  $"{ProjectPath}/HybridCLRData/AssembliesPostIl2CppStrip/{Platform}";
        // private static string AotObfuzOriginPath => $"{ProjectPath}/Library/Obfuz/{Platform}/ObfuscatedAssemblies";
        // HotDll 来源地址
        private static string HotOriginPath => $"{ProjectPath}/HybridCLRData/HotUpdateDlls/{Platform}";
        private static string HotObfuzOriginPath => $"{ProjectPath}/Library/Obfuz/{Platform}/ObfuscatedHotUpdateAssemblies";
        // bin文件工程内备份路径
        // private static readonly string InnerBackUpPath = $"{Application.dataPath}/AddressableAssetsData/Bin";
        public static bool EnableObfuz => ObfuzSettings.Instance.enable;
        
        // ------------------------需要根据机子配置的路径------------------------------
        // OSS权限路径
        private const string c_OssPath = "D:\\Work\\AOSS";
        // OSS权限路径
        public const string c_HotFixLog = "D:\\Work\\HotFixLog";
        // 暂存路径 - Unity打包输出路径
        public const string c_TempOutputPath = "D:/Work/TempOutput";
        // 实际输出路径
        public const string c_RealOutputPath = "D:/Work/Output";
        // 实际输出路径
        private const string c_AabToApksPath = "D:/Work/AabToApks";
        // WebLink相关
        private const string c_EditorIL2Cpp = "D:/Work/Unity/Editor/2021.3.31f1/Editor/Data/il2cpp";
        private static readonly string LocalIL2Cpp = $"{ProjectPath}/HybridCLRData/LocalIl2CppData-WindowsEditor/il2cpp/libil2cpp";
    }
}
