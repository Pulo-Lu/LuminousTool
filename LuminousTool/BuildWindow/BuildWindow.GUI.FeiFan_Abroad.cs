// using System;
// using HybridCLR.Editor.Settings;
// using UnityEditor;
// using UnityEngine;
//
// namespace LuminousTool.Build
// {
//     public partial class BuildWindow
//     {
//         private void DrawFull_FeiFan_Abroad(GUIStyle centerLabel)
//         {
//             // 更新选择
//             if (m_SelectChanged)
//             {
//                 if (m_BuildTarget == BuildTargetType.WebGL)
//                 {
//                     m_BuildTarget = BuildTargetType.Android;
//                 }
//                 SetCdnProfile(BuildCdnType.OfficialFeiFan);
//                 ReadSettingRecord();
//
//                 EnsureContent("com.enbf.gatling.and", ref m_PackageName);
//                 EnsureContent("Starbug Troopies", ref m_ProductName);
//                 EnsureImage("Assets/Resources/GameIcon_Feifan_2.png", ref m_ProductIconHash);
//                 EnsureImage("Assets/Resources/Splash_Feifan_1.png", ref m_SplashLogoHash);
//             }
//             // 客户端设置
//             DrawClientSettings(centerLabel);
//             // 包名&产品名
//             DrawProductInfo();
//             // 版本号
//             DrawVersion();
//             // 图标
//             DrawIconLogo();
//             // 游戏设置
//             DrawGameSettings(centerLabel);
//             // 服务端设置
//             DrawServerSettings(centerLabel);
//             
//             GUILayout.Label("构造选项", centerLabel);
//             m_JunkCode = EditorGUILayout.Toggle("是否生成垃圾代码", m_JunkCode);
//             if (m_JunkCode)
//             {
//                 EditorGUI.indentLevel++;
//                 m_JunkCodeCount = EditorGUILayout.IntField("垃圾代码数量", m_JunkCodeCount);
//                 EditorGUI.indentLevel--;
//             }
//             m_VisibleHotFix = EditorGUILayout.Toggle("是否屏蔽热更显示", m_VisibleHotFix);
//             m_Aab = m_BuildTarget == BuildTargetType.Android && EditorGUILayout.Toggle("是否转为输出AAB包", m_Aab);
//
//             DrawOpenOutput();
//             
//             if (GUILayout.Button("Build", GUILayout.Height(30)))
//             {
//                 BuildFeiFanAbroad();
//             }
//         }
//
//         private void BuildFeiFanAbroad()
//         {
//             SaveDataBeforeBuild(out var buildVersionName, out var profile, out var buildTarget);
//             
//             if (!EditorUtility.DisplayDialog("请求构建包体", $"确定要构建包体{buildVersionName}吗？", "确认", "取消")) 
//             {
//                 return;
//             }
//             
//             if (!HybridCLRSettings.Instance.enable)
//             {
//                 if (!EditorUtility.DisplayDialog("请求确认", "检测到热更未开启，是否继续", "确认", "取消"))
//                 {
//                     return;
//                 }
//             }
//
//             var exportProject = buildTarget == BuildTarget.Android;
//             
//             var data = new BuildTool.BuildData(m_CdnProfile, buildTarget, m_EnvironmentType, m_PlatformType, profile,
//                 m_ProductIconHash, m_SplashLogoHash, m_PackageName, m_ProductName, buildVersionName,
//                 m_BuildVersionName.z, exportProject, m_Aab, m_Log, m_OpenGm, m_OpenGuide, m_VisibleHotFix, BuildTool.EnableObfuz, m_JunkCodeCount);
//             
//             if (data.target == BuildTarget.Android)
//             {
//                 // targetAPi
//                 PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
//             }
//             
//             // 1.设置打包环境
//             if (!BuildTool.InitBuildSettings(data)) 
//             {
//                 Debug.LogError("环境设置失败");
//                 return;
//             }
//             // 2.生成全量代码
//             BuildTool.BuildFullScriptAsset(data.enableObfuz);
//             // 3.生成全量bundle
//             if (!BuildTool.ProcessFullBuild_BundleModify(profile, data.versionName))
//             {
//                 Debug.LogError("全量bundle生成失败");
//                 return;
//             }
//             // 4.上传全量bundle
//             {
//                 // 资源包
//                 BuildTool.UploadBundles(data.profile, data.versionName, data.versionName, data.target, true);
//                 // 版本文件
//                 BuildTool.UploadVersion(data.profile, data.versionName, data.versionName, data.target);
//             }
//             // 生成时间戳
//             var outputFileName = $"SR_{data.versionName}_{data.profile}_{data.environment}_{DateTime.Now:yyyyMMdd_HHmm}";
//             // 设置图片格式
//             EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.Generic;
//             // 5.打包
//             if (!BuildTool.ProcessBuild(data, outputFileName))
//             {
//                 return;
//             }
//             // 6.打包后处理
//             switch (data.target)
//             {
//                 case BuildTarget.Android:
//                     const string sourceFolderName = "FixedAsForApk";
//                     const string insertContent = "\n namespace 'com.unity3d.player'";
//                     const string aabKeyName = "om";
//                     BuildTool.ProcessAfterBuild_Android(data, outputFileName, sourceFolderName, insertContent, aabKeyName);
//                     break;
//                 case BuildTarget.iOS:
//                     BuildTool.ProcessAfterBuild_iOS(data, outputFileName);
//                     break;
//             }
//         }
//     }
// }