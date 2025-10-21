using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BuiltIn;
using HybridCLR.Editor;
using HybridCLR.Editor.Settings;
using Obfuz.Settings;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.ResourceManagement.Util;
using UnityEngine.SceneManagement;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        public static bool InitBuildSettings(BuildData data)
        {
            var target = data.target;
            var targetGroup = BuildPipeline.GetBuildTargetGroup(target);
            
            // 检查当前平台是否为目标平台，如果不是，则切换
            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(targetGroup, target);
            }
            
            // 执行平台差异
            DifferByPlatform(data);
            // 执行Cdn差异
            DifferByCdn(data.cdnType, targetGroup);
            // 开关代码混淆
            OnObfuz(data.enableObfuz, targetGroup);

            PlayerSettings.productName = data.productName;
            PlayerSettings.SetApplicationIdentifier(targetGroup, data.packageName);
            
            // 设置productIcon
            var productIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(data.productIcon));
            if (productIcon)
            { 
                // 获取当前的图标尺寸设置
                var icons = PlayerSettings.GetIconsForTargetGroup(targetGroup);
                // 修改所有尺寸的图标
                for (var i = 0; i < icons.Length; i++)
                {
                    icons[i] = productIcon;
                }
                // 同样可以为其他平台设置
                PlayerSettings.SetIconsForTargetGroup(targetGroup, icons);
            }
            // 设置SplashLogo
            var splashLogo = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(data.splashLogo));
            if (splashLogo)
            {
                PlayerSettings.SplashScreen.logos = new[]
                {
                    new PlayerSettings.SplashScreenLogo
                    {
                        logo = splashLogo,
                    }
                };
            }

            // 是否export project
            EditorUserBuildSettings.exportAsGoogleAndroidProject = data.exportProject;
            
            // 刷新settings
            EditorApplication.ExecuteMenuItem("File/Save Project");
            
            // 是否生成垃圾代码
            if (data.junkCodeCount > 0)
            {
                var usedList = new List<string>();
                for (var i = 0; i < data.junkCodeCount; i++)
                {
                    var scriptName = JunkCodeGenerator.RandomClassName(usedList);
                    JunkCodeGenerator.CreateCode($"{ProjectPath}/Assets/Scripts/AOT/AtCode", scriptName);
                    JunkCodeGenerator.CreateCode($"{ProjectPath}/Assets/Scripts/HotFix/AtCode", scriptName);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            
            return true;
        }
        
        public static void WebLink()
        {
            SettingsUtil.HybridCLRSettings.useGlobalIl2cpp = true;
            
            var command = $"cd /d \"{c_EditorIL2Cpp}\" && ren libil2cpp libil2cpp-origin && mklink /D libil2cpp \"{LocalIL2Cpp}\"";
            
            ToolUtils.ExecuteCommandByAdmins(command, $"链接命令{command}执行成功", $"链接命令{command}执行失败");
        }
        
        public static void RevertWebLink()
        {
            SettingsUtil.HybridCLRSettings.useGlobalIl2cpp = false;
            
            var command = $"cd /d \"{c_EditorIL2Cpp}\" && rmdir /s /q libil2cpp && ren libil2cpp-origin libil2cpp";
            
            ToolUtils.ExecuteCommandByAdmins(command, "反链接命令执行成功", "反链接命令执行失败");
        }

        private static void DifferByPlatform(BuildData data)
        {
            switch (data.target)
            {
                case BuildTarget.Android:
                case BuildTarget.iOS:
                {
                    PlayerSettings.bundleVersion = data.versionName;
                    if (data.target == BuildTarget.Android)
                    {
                        PlayerSettings.Android.bundleVersionCode = data.versionCode;
                    }
                    else
                    {
                        PlayerSettings.iOS.buildNumber = data.versionCode.ToString();
                    }
                    ToolUtils.RewriteScriptByContent("DateTimeUtilities", "(UNITY_WEBGL || UNITY_EDITOR)", "(!UNITY_WEBGL || UNITY_EDITOR)");
                    SetShadowVisible(true);
                }
                    break;
                case BuildTarget.WebGL:
                {
                    ToolUtils.RewriteScriptByContent("DateTimeUtilities", "(!UNITY_WEBGL || UNITY_EDITOR)", "(UNITY_WEBGL || UNITY_EDITOR)");
                    SetShadowVisible(false);
                }
                    break;
            }

            // 重置设置组件数值
            ModifyScripts(data);
        }

        private static void DifferByCdn(BuildCdnType cdnType, BuildTargetGroup targetGroup)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            
            // 远程包体的切换也放在这里
            switch (cdnType)
            {
                case BuildCdnType.OfficialWechat:
                    // 打开自动打bundle
                    settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                    // 关闭远程目录
                    settings.BuildRemoteCatalog = false;
                    // 强制目录版本取消
                    settings.OverridePlayerVersion = string.Empty;
                    // 关闭热更插件
                    HybridCLRSettings.Instance.enable = false;
                    // 确保关键字正确
                    EnableScriptKeyword(targetGroup, "SR_Wechat");
                    DisableScriptKeyword(targetGroup, "SR_Android");
                    DisableScriptKeyword(targetGroup, "SR_iOS");
                    // 确保bundleGroup设置
                    ModifyBundleGroupSettings(true);
                    break;
                default:
                    // 关闭自动打bundle
                    settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer;
                    // 打开远程目录
                    settings.BuildRemoteCatalog = true;
                    // 强制目录版本             
                    settings.OverridePlayerVersion = "7777";
                    // 打开热更插件
                    HybridCLRSettings.Instance.enable = true;
                    // 确保关键字正确
                    DisableScriptKeyword(targetGroup, "SR_Wechat");
                    switch (targetGroup)
                    {
                        case BuildTargetGroup.Android:
                            EnableScriptKeyword(targetGroup, "SR_Android");
                            DisableScriptKeyword(targetGroup, "SR_iOS");
                            break;
                        case BuildTargetGroup.iOS:
                            DisableScriptKeyword(targetGroup, "SR_Android");
                            EnableScriptKeyword(targetGroup, "SR_iOS");
                            break;
                    }
                    // 确保bundleGroup设置
                    ModifyBundleGroupSettings(false);
                    break;
            }

            EditorUtility.SetDirty(HybridCLRSettings.Instance);
            AssetDatabase.SaveAssets();
        }

        private static void EnableScriptKeyword(BuildTargetGroup targetGroup, string stringKeyword)
        {
            var symbols = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup);
            if (!symbols.Contains(stringKeyword))
            {
                symbols += $";{stringKeyword}";
                PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, symbols);
                Debug.Log($"启用关键字{stringKeyword}");
            }
        }

        private static void DisableScriptKeyword(BuildTargetGroup targetGroup, string stringKeyword)
        {
            var symbols = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup);
            if (symbols.Contains(stringKeyword))
            {
                symbols = symbols.Replace(stringKeyword, "");
                symbols = string.Join(";", symbols.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
                PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, symbols);
                Debug.Log($"取消关键字{stringKeyword}");
            }
        }
        
        private static void ModifyScripts(BuildData data)
        {
            var go = GameObject.Find("Settings");
            if (go && go.TryGetComponent(out SettingsComponent component))
            {
                component.environment = data.environment;
                component.platform = data.platform;
                component.disableLog = !data.log;
                component.openGm = data.openGm;
                component.openGuide = data.openGuide;
                
                // 标记为已修改
                EditorUtility.SetDirty(component);
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                Debug.Log("更新SettingsComponent参数");
            }
            else
            {
                Debug.LogError("没找到SettingsComponent");
            }
            
            var oldPattern = "public string UrlPrefix { get; private set; } = \\s*\"[^\"]*\"";
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var profileId = settings.profileSettings.GetProfileId(data.profile);
            var remoteLoadPath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath");
            // 防止脏了，校正它
            remoteLoadPath = Regex.Replace(remoteLoadPath, @"(/\[BuildTarget\])/.*", "$1");
            var newCode = ($"public string UrlPrefix {{ get; private set; }} = \"{remoteLoadPath}\"").Replace("/[BuildTarget]", "");
            ToolUtils.RewriteScriptByPattern("SettingsComponent", oldPattern, newCode);
            
            oldPattern = "public string BuildVersion { get; private set; } = \\s*\"[^\"]*\"";
            newCode = $"public string BuildVersion {{ get; private set; }} = \"{data.versionName}\"";
            ToolUtils.RewriteScriptByPattern("SettingsComponent", oldPattern, newCode);

            var enableHotFix = data.disableHotFix ? "false" : "true";
            oldPattern = @"public bool VisibleHotFix\s*{\s*get;\s*private\s*set;\s*}\s*=\s*(true|false)";
            newCode = $"public bool VisibleHotFix {{ get; private set; }} = {enableHotFix}";
            ToolUtils.RewriteScriptByPattern("SettingsComponent", oldPattern, newCode);
        }
        
        private static void SetShadowVisible(bool flag)
        {
            var checkList = AssetDatabase.FindAssets("Entity_ t: Prefab");
            foreach (var guid in checkList)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (!prefab)
                {
                    continue;
                }
                
                var shadow = prefab.transform.Find("pre_entity_shadow");
                if (shadow && shadow.gameObject.activeSelf != flag)
                {
                    shadow.gameObject.SetActive(flag);
                    Debug.Log($"{prefab.name}{(shadow.gameObject.activeSelf ? "打开" : "关闭")}了阴影");
                    EditorUtility.SetDirty(prefab);
                }
            }
            
            AssetDatabase.SaveAssets();
        }

        private static void ModifyBundleGroupSettings(bool wechat)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var type = typeof(BundledAssetGroupSchema);
            settings.MaxConcurrentWebRequests = 500;
            
            settings.groups.ForEach(group =>
            {
                var schema = group.GetSchema<BundledAssetGroupSchema>();
                if (!schema)
                {
                    return;
                }
                
                var field = type.GetField("m_BundledAssetProviderType", BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(schema, new SerializedType { Value = typeof(BundledAssetProvider) });
                    // field.SetValue(schema, wechat ? new SerializedType { Value = typeof(WXBundledAssetProvider) } : new SerializedType { Value = typeof(BundledAssetProvider) });
                }
                
                field = type.GetField("m_AssetBundleProviderType", BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    // field.SetValue(schema, wechat ? new SerializedType { Value = typeof(WXAssetBundleProvider) } : new SerializedType { Value = typeof(AssetBundleProvider) });
                    field.SetValue(schema, new SerializedType { Value = typeof(AssetBundleProvider) });
                }
                
                var buildPathField = type.GetField("m_BuildPath", BindingFlags.NonPublic | BindingFlags.Instance);
                var loadPathField = type.GetField("m_LoadPath", BindingFlags.NonPublic | BindingFlags.Instance);

                if (buildPathField != null && loadPathField != null)
                {
                    var buildProfile = new ProfileValueReference();
                    buildProfile.SetVariableByName(settings, wechat ? "Local.BuildPath" : "Remote.BuildPath");
                    buildPathField.SetValue(schema, buildProfile);

                    var loadProfile = new ProfileValueReference();
                    loadProfile.SetVariableByName(settings, wechat ? "Local.LoadPath" : "Remote.LoadPath");
                    loadPathField.SetValue(schema, loadProfile);
                }
                
                schema.Timeout = 60;
                schema.RetryCount = 10;

                schema.IncludeInBuild = !wechat || !group.name.Contains("_Dll");
                schema.UseAssetBundleCache = !wechat;
                schema.UseAssetBundleCrc = !wechat;
                schema.UseUnityWebRequestForLocalBundles = schema.HostingServicesContentRoot.Contains("Server");

                EditorUtility.SetDirty(schema);
            });
            
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static void OnObfuz(bool enableObfuz, BuildTargetGroup targetGroup)
        {
            if (enableObfuz)
            {
                var folder = $"{ProjectPath}/Assets/Obfuz/SymbolObfus";
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
                
                EnableScriptKeyword(targetGroup, "SR_Obfuz");
            }
            else
            {
                DisableScriptKeyword(targetGroup, "SR_Obfuz");
            }
        }
        
        public static void GetSvnVersionCode(ref string inputVersion)
        {
            // 获取输入版本号最后一位
            var subVersion = ToolUtils.GetSubVersion(inputVersion);
            if (GetSvnVersion(out var svnVersion))
            {
                if (svnVersion.Equals(subVersion))
                {
                    var svnVersionInt = int.Parse(svnVersion);
                    svnVersion = $"{++svnVersionInt}";
                }

                inputVersion = ToolUtils.GetFullVersion(inputVersion, svnVersion);
            }
        }

        public static bool GetSvnVersion(out string svnVersion)
        {
            ToolUtils.ExecuteCommandGetOutput($"cd /d {ProjectPath} && svn info", out var output);
            // 使用正则表达式匹配 Revision 后面的数字
            var pattern = @"Revision:\s*(\d+)";
            var match = Regex.Match(output, pattern);
            if (match.Success)
            {
                svnVersion = match.Groups[1].Value;
                return true;
            }
            else
            {
                svnVersion = string.Empty;
                return false;
            }
        }
    }
}