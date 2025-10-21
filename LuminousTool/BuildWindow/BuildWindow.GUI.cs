using System;
using System.IO;
using System.Linq;
using AOT.Settings;
using BestHTTP;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildWindow
    {
        private int m_PageCount;                    // 页签数量
        
        private bool m_Aab;                         // 是否输出AAB包
        private bool m_VisibleHotFix;               // 是否屏蔽热更显示
        private bool m_JunkCode;                    // 是否包含垃圾代码
        private int m_JunkCodeCount;                // 垃圾代码数量
        
        private bool m_Log;                         // 是否开启Log
        private bool m_OpenGuide = true;            // 是否开启新手引导
        private bool m_OpenGm;                      // 是否打开GM工具

        private bool m_SelectChanged;
        
        private void OnGUI()
        {
            // ToggleGroup
            using (new GUILayout.HorizontalScope())
            {
                for (var i = 0; i < m_PageCount; i++)
                {
                    var pageType = (BuildPageType)i;
                    var choose = i == (int)m_PageType;
                    GUI.backgroundColor = choose ? Color.green : Color.gray;
                    GUI.contentColor = choose ? Color.white : Color.gray;
                    if (GUILayout.Button(m_PageNameMap[pageType], GUILayout.Height(30)))
                    {
                        PlayerPrefs.SetInt(c_BuildPageKey, (int)pageType);
                        
                        m_PageType = pageType;
                        m_SelectChanged = true;
                    }
                }

                // 恢复背景颜色
                GUI.contentColor = Color.white;
                GUI.backgroundColor = Color.white;
            }

            var centerLabel = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter
            };

            switch (m_PageType)
            {
                // case BuildPageType.FullBuildFeiFanAbroad:
                //     DrawFull_FeiFan_Abroad(centerLabel);
                //     break;
                case BuildPageType.FullBuildFeiFanHkTw:
                    DrawFull_FeiFan_HkTw(centerLabel);
                    break;
                case BuildPageType.FullBuildWechat:
                    DrawFull_Wechat(centerLabel);
                    break;
                case BuildPageType.FullBuildTanYou:
                    DrawFull_TanYou(centerLabel);
                    break;
                case BuildPageType.HotFix:
                    DrawHotFix(centerLabel);
                    break;
                case BuildPageType.ForceUpdate:
                    DrawForceUpdate(centerLabel);
                    break;
            }

            m_SelectChanged = false;
        }
        
        private void DrawOpenOutput()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("打开临时build文件夹", GUILayout.Height(30)))
                {
                    ShowOutputInExplorer(BuildTool.c_TempOutputPath);
                }
                if (GUILayout.Button("打开输出文件夹", GUILayout.Height(30)))
                {
                    ShowOutputInExplorer(BuildTool.c_RealOutputPath);
                }
            }
        }

        private void DrawVersion()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("版本号（大版本.迭代版本.构建版本.svn版本）");
                using (var check = new EditorGUI.ChangeCheckScope())
                {
                    var num1 = EditorGUILayout.IntField(m_BuildVersionName.x, GUILayout.Width(50));
                    EditorGUILayout.LabelField(".", GUILayout.Width(4));
                    var num2 = EditorGUILayout.IntField(m_BuildVersionName.y, GUILayout.Width(50));
                    EditorGUILayout.LabelField(".", GUILayout.Width(4));
                    var num3 = EditorGUILayout.IntField(m_BuildVersionName.z, GUILayout.Width(50));
                    EditorGUILayout.LabelField(".", GUILayout.Width(4));
                    EditorGUI.BeginDisabledGroup(true);
                    EditorGUILayout.IntField(m_SvnVersion, GUILayout.Width(60));
                    EditorGUI.EndDisabledGroup();
                    if (check.changed)
                    {
                        m_BuildVersionName = new Vector3Int(num1, num2, num3);
                    }
                    if (GUILayout.Button("获取svn"))
                    {
                        if (BuildTool.GetSvnVersion(out var svnVersion))
                        {
                            m_SvnVersion = int.Parse(svnVersion);
                        }
                    }
                }
            }
        }

        private void DrawIconLogo()
        {
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var imageRecord = AssetDatabase.GUIDToAssetPath(m_ProductIconHash);
                var image = string.IsNullOrEmpty(imageRecord) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(imageRecord);
                image = (Texture2D)EditorGUILayout.ObjectField("产品图标", image, typeof(Texture2D), false);
                if (check.changed)
                {
                    m_ProductIconHash = image ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(image)) : string.Empty;
                }
            }
            
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var imageRecord = AssetDatabase.GUIDToAssetPath(m_SplashLogoHash);
                var image = string.IsNullOrEmpty(imageRecord) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(imageRecord);
                image = (Texture2D)EditorGUILayout.ObjectField("开屏Logo", image, typeof(Texture2D), false);
                if (check.changed)
                {
                    m_SplashLogoHash = image ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(image)) : string.Empty;
                }
            }
        }

        private void DrawGameSettings(GUIStyle centerLabel)
        {
            GUILayout.Label("游戏设置", centerLabel);
            m_Log = EditorGUILayout.Toggle("开启Log", m_Log);
            m_OpenGm = EditorGUILayout.Toggle("打开GM工具", m_OpenGm);
            m_OpenGuide = EditorGUILayout.Toggle("开启新手引导", m_OpenGuide);
        }

        private void DrawClientSettings(GUIStyle centerLabel)
        {
            GUILayout.Label("客户端设置", centerLabel);
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                // Cdn枚举
                var newProfile = (BuildCdnType)EditorGUILayout.EnumPopup("Cdn地址", m_CdnProfile);
                if (check.changed)
                {
                    SetCdnProfile(newProfile);
                }
            }

            using (var check = new EditorGUI.ChangeCheckScope())
            {
                // 平台枚举
                var newBuildTarget = (BuildTargetType)EditorGUILayout.EnumPopup("客户端平台", m_BuildTarget);
                if (check.changed)
                {
                    SetBuildTarget(newBuildTarget);
                }
            }
        }

        private void DrawProductInfo()
        {
            // 包名&产品名
            m_PackageName = EditorGUILayout.TextField("包名", m_PackageName);
            m_ProductName = EditorGUILayout.TextField("产品名", m_ProductName);
        }
        
        private void DrawServerSettings(GUIStyle centerLabel)
        {
            GUILayout.Label("服务端设置", centerLabel);
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var newType = (EnvironmentType)EditorGUILayout.EnumPopup("服务器环境", m_EnvironmentType);
                if (check.changed)
                {
                    m_EnvironmentType = newType;
                    PlayerPrefs.SetInt(c_BuildEnvironmentKey, (int)newType);
                }
            }
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var newType = (PlatformType)EditorGUILayout.EnumPopup("服务器平台", m_PlatformType);
                if (check.changed)
                {
                    m_PlatformType = newType;
                    PlayerPrefs.SetInt(c_BuildPlatformKey, (int)newType);
                }
            }
        }
        
        private void ShowOutputInExplorer(string folder)
        {
            // 自行查找最新输出的文件夹名字
            var tempOutputDir = $"{folder}/{m_CdnProfile.ToString()}/{GetBuildTarget().ToString()}/";
            var folders = new DirectoryInfo(tempOutputDir).GetDirectories();
            // 根据最后修改时间排序并获取最新的文件夹
            var latest = folders.Where(x => !x.Name.Contains("DebugInformation")).OrderByDescending(d => d.LastWriteTime).FirstOrDefault();
            var outputFileName = latest?.Name;
            EditorUtility.RevealInFinder(string.IsNullOrEmpty(outputFileName) ? tempOutputDir : $"{tempOutputDir}{outputFileName}/");
        }
        
        private void GetRemoteForceVersion(string profile, string platform, Action<HTTPResponse> getCallback, Action<HTTPResponse> errorCallback)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var profileId = settings.profileSettings.GetProfileId(profile);
            var remoteLoadPath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath").Replace("[BuildTarget]", platform);
            var remoteVersionUrl = $"{remoteLoadPath}/VersionInfo.json?t={DateTime.Now:yyyyMMddHHmmss}";
            Debug.Log($"请求远端强更信息：{remoteVersionUrl}");
            ToolUtils.SendHttpRequest(remoteVersionUrl, false, getCallback, errorCallback);
        }
        
        private void GetRemoteVersion(string profile, string platform, string buildVersion, Action<HTTPResponse> getCallback, Action<HTTPResponse> errorCallback)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var profileId = settings.profileSettings.GetProfileId(profile);
            var remoteLoadPath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath").Replace("[BuildTarget]", platform);
            var remoteVersionUrl = $"{remoteLoadPath}/{buildVersion}/version/Version.txt?t={DateTime.Now:yyyyMMddHHmmss}";
            Debug.Log($"请求远端版本号：{remoteVersionUrl}");
            ToolUtils.SendHttpRequest(remoteVersionUrl, false, getCallback, errorCallback);
        }

        private string GetRemoteUrl(string profile, string platform, string buildVersion, string bundleVersion, string bundleName)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var profileId = settings.profileSettings.GetProfileId(profile);
            var remoteLoadPath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath").Replace("[BuildTarget]", platform);
            var remoteVersionUrl = $"{remoteLoadPath}/{buildVersion}/{bundleVersion}/{bundleName}.bundle?t={DateTime.Now:yyyyMMddHHmmss}";
            
            return remoteVersionUrl;
        }
        
        private void RequestRemote(string remoteUrl, Action<string> getCallback, Action<string, HTTPResponse> errorCallback)
        {
            ToolUtils.SendHttpRequestByHead(remoteUrl, getCallback, errorCallback);
        }
        
        private void EnsureContent(string content, ref string record)
        {
            if (string.IsNullOrEmpty(record))
            {
                record = content;
            }
        }

        private void EnsureImage(string imagePath, ref string record)
        {
            if (string.IsNullOrEmpty(record))
            {
                record = AssetDatabase.AssetPathToGUID(imagePath);
            }
        }

        private BuildTarget GetBuildTarget()
        {
            return m_BuildTarget switch
            {
                BuildTargetType.Android => BuildTarget.Android,
                BuildTargetType.iOS => BuildTarget.iOS,
                BuildTargetType.WebGL => BuildTarget.WebGL,
                _ => BuildTarget.NoTarget
            };
        }
    }
}