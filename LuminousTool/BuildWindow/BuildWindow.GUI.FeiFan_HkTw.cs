using System;
using HybridCLR.Editor.Settings;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildWindow
    {
        private void DrawFull_FeiFan_HkTw(GUIStyle centerLabel)
        {
            // 更新选择
            if (m_SelectChanged)
            {
                if (m_BuildTarget == BuildTargetType.WebGL)
                {
                    m_BuildTarget = BuildTargetType.Android;
                }
                
                SetCdnProfile(BuildCdnType.OfficialFeiFan);
                ReadSettingRecord();

                EnsureContent(m_BuildTarget == BuildTargetType.Android ? "com.enbf.gatling.and" : "com.twgatling.ios", ref m_PackageName);
                EnsureContent("砰砰！打爆蟲蟲！", ref m_ProductName);
                EnsureImage("Assets/Resources/GameIcon_Feifan_3.png", ref m_ProductIconHash);
                EnsureImage("Assets/Resources/Splash_Feifan_3.png", ref m_SplashLogoHash);
            }
            // 客户端设置
            DrawClientSettings(centerLabel);
            // 包名&产品名
            DrawProductInfo();
            // 版本号
            DrawHkTwiOSVersion();
            // 图标
            DrawIconLogo();
            // 游戏设置
            DrawGameSettings(centerLabel);
            // 服务端设置
            DrawServerSettings(centerLabel);
            // 构造选项
            GUILayout.Label("构造选项", centerLabel);
            m_JunkCode = EditorGUILayout.Toggle("是否生成垃圾代码", m_JunkCode);
            if (m_JunkCode)
            {
                EditorGUI.indentLevel++;
                m_JunkCodeCount = EditorGUILayout.IntField("垃圾代码数量", m_JunkCodeCount);
                EditorGUI.indentLevel--;
            }
            m_VisibleHotFix = EditorGUILayout.Toggle("是否屏蔽热更显示", m_VisibleHotFix);
            m_Aab = m_BuildTarget == BuildTargetType.Android && EditorGUILayout.Toggle("是否转为输出AAB包", m_Aab);

            DrawOpenOutput();
            
            if (GUILayout.Button("Build", GUILayout.Height(30)))
            {
                BuildFeiFanHkTw();
            }
        }

        // private void ForceSet_FeiFan_HK()
        // {
        //     SetCdnProfile(BuildCdnType.OfficialFeiFanHK);
        // }

        private void DrawHkTwiOSVersion()
        {
            if (m_BuildTarget == BuildTargetType.iOS)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("版本号（大版本.迭代版本.构建版本.svn版本）");
                    using (var check = new EditorGUI.ChangeCheckScope())
                    {
                        var num1 = EditorGUILayout.IntField(m_BuildVersionName.x, GUILayout.Width(50));
                        EditorGUILayout.LabelField(".", GUILayout.Width(4));
                        var num3 = EditorGUILayout.IntField(m_BuildVersionName.z, GUILayout.Width(50));
                        EditorGUILayout.LabelField(".", GUILayout.Width(4));
                        EditorGUI.BeginDisabledGroup(true);
                        EditorGUILayout.IntField(m_SvnVersion, GUILayout.Width(60));
                        EditorGUI.EndDisabledGroup();
                        if (check.changed)
                        {
                            m_BuildVersionName = new Vector3Int(num1, 0, num3);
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
            else
            {
                DrawVersion();
            }
        }

        private void BuildFeiFanHkTw()
        {
            SaveDataBeforeBuild(out var buildVersionName, out var profile, out var buildTarget);

            if (m_BuildTarget == BuildTargetType.iOS)
            {
                // iOS只允许三位，覆写
                buildVersionName = $"{m_BuildVersionName.x}.{m_BuildVersionName.z}.{m_SvnVersion}";
            }
            
            if (!EditorUtility.DisplayDialog("请求构建包体", $"确定要构建包体{buildVersionName}吗？", "确认", "取消")) 
            {
                return;
            }
            
            if (!HybridCLRSettings.Instance.enable)
            {
                if (!EditorUtility.DisplayDialog("请求确认", "检测到热更未开启，是否继续", "确认", "取消"))
                {
                    return;
                }
            }

            var exportProject = buildTarget == BuildTarget.Android;
            
            var data = new BuildTool.BuildData(m_CdnProfile, buildTarget, m_EnvironmentType, m_PlatformType, profile,
                m_ProductIconHash, m_SplashLogoHash, m_PackageName, m_ProductName, buildVersionName,
                m_BuildVersionName.z, exportProject, m_Aab, m_Log, m_OpenGm, m_OpenGuide, m_VisibleHotFix, BuildTool.EnableObfuz, m_JunkCodeCount);
            
            if (data.target == BuildTarget.Android)
            {
                // targetAPi
                PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
            }
            
            // 1.设置打包环境
            if (!BuildTool.InitBuildSettings(data)) 
            {
                Debug.LogError("环境设置失败");
                return;
            }

            // 2.生成全量代码
            BuildTool.BuildFullScriptAsset(data.enableObfuz);
            // 3.生成全量bundle
            if (!BuildTool.ProcessFullBuild_BundleModify(profile, data.versionName))
            {
                Debug.LogError("全量bundle生成失败");
                return;
            }
            // 4.上传全量bundle
            {
                // 资源包
                BuildTool.UploadBundles(data.profile, data.versionName, data.versionName, data.target, true);
                // 版本文件
                BuildTool.UploadVersion(data.profile, data.versionName, data.versionName, data.target);
            }
            // 生成时间戳
            var outputFileName = $"SR_{data.versionName}_{data.profile}_{data.environment}_{DateTime.Now:yyyyMMdd_HHmm}";
            // 设置图片格式
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.Generic;
            // 5.打包
            if (!BuildTool.ProcessBuild(data, outputFileName))
            {
                return;
            }
            // 6.打包后处理
            switch (data.target)
            {
                case BuildTarget.Android:
                    const string sourceFolderName = "FixedAsForApk_TW";
                    const string insertContent = "ndkVersion \"28.2.13676358\" \n";
                    const string aabKeyName = "gt";
                    const string bundleDstFolderName = "install_time_asset_pack";
                    BuildTool.ProcessAfterBuild_Android(data, outputFileName, sourceFolderName, insertContent, aabKeyName, bundleDstFolderName);
                    break;
                case BuildTarget.iOS:
                    BuildTool.ProcessAfterBuild_iOS(data, outputFileName);
                    break;
            }
        }
    }
}