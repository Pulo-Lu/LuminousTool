using System;
using HybridCLR.Editor.Settings;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using WeChatWASM;

namespace LuminousTool.Build
{
    public partial class BuildWindow
    {
        private string m_AppId;

        private void DrawFull_Wechat(GUIStyle centerLabel)
        {
            // 强行设置为非凡相关信息
            ForceSet_Wechat();
            // 客户端设置
            GUILayout.Label("客户端设置", centerLabel);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.EnumPopup("Cdn地址", m_CdnProfile);
            EditorGUILayout.EnumPopup("客户端平台", m_BuildTarget);
            EditorGUI.EndDisabledGroup();
            // 包名&产品名
            DrawProductInfo();
            // 版本号
            DrawVersion();
            // 图标
            DrawIconLogo();
            // 游戏设置
            DrawGameSettings(centerLabel);
            // 服务端设置
            DrawServerSettings(centerLabel);

            GUILayout.Label("构造选项", centerLabel);
            m_AppId = EditorGUILayout.TextField("游戏AppId", m_AppId);

            DrawOpenOutput();

            if (GUILayout.Button("Build", GUILayout.Height(30)))
            {
                ProcessFullBuild_Wechat();
            }
        }

        private void ForceSet_Wechat()
        {
            SetCdnProfile(BuildCdnType.OfficialWechat);
            SetBuildTarget(BuildTargetType.WebGL);
            if (string.IsNullOrEmpty(m_AppId))
            {
                m_AppId = PlayerPrefs.GetString(c_WechatAppId);
            }
            m_Aab = false;
        }

        private void ProcessFullBuild_Wechat()
        {
            SaveDataBeforeBuild(out var buildVersionName, out var profile, out var buildTarget);

            if (!EditorUtility.DisplayDialog("请求确认", $"确定要构建包体{buildVersionName}吗？", "确认", "取消"))
            {
                return;
            }

            if (HybridCLRSettings.Instance.enable)
            {
                if (!EditorUtility.DisplayDialog("请求确认", "检测到热更处于开启状态，是否继续", "确认", "取消"))
                {
                    return;
                }
            }

            PlayerPrefs.SetString(c_WechatAppId, m_AppId);

            // 固定输出名_时间戳
            var outputFileName = $"WX_{DateTime.Now:yyyyMMdd_HHmm}/webgl";

            var data = new BuildTool.BuildData(m_CdnProfile, buildTarget, m_EnvironmentType, m_PlatformType, profile,
                m_ProductIconHash, m_SplashLogoHash, m_PackageName, m_ProductName, buildVersionName,
                m_BuildVersionName.z, false, false, m_Log, m_OpenGm, m_OpenGuide, false, BuildTool.EnableObfuz, 0);

            if (!CheckBeforeBuild(profile, outputFileName, buildTarget.ToString(), data.versionName))
            {
                EditorUtility.DisplayDialog("构建失败", "未找到对应的微信构建配置", "确定");
                return;
            }

            // 1.设置打包环境
            if (!BuildTool.InitBuildSettings(data))
            {
                Debug.LogError("环境设置失败");
                return;
            }

            // 3.激活指定的profile
            BuildTool.ActivateProfile(profile);
            // 设置图片格式
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;
            // 5.打包
            if (!BuildTool.ProcessBuild(data, outputFileName))
            {
                return;
            }

            // 6.打包后处理
            ProcessAfterBuild_Wechat(data.profile, outputFileName, data.target.ToString(), data.versionName);
        }

        private bool CheckBeforeBuild(string profile, string outputFileName, string platform, string buildVersion)
        {
            var assets = AssetDatabase.FindAssets("t:WXEditorScriptObject");
            if (assets.Length > 0)
            {
                var configPath = AssetDatabase.GUIDToAssetPath(assets[0]);
                var buildConfig = AssetDatabase.LoadAssetAtPath<WXEditorScriptObject>(configPath);

                var settings = AddressableAssetSettingsDefaultObject.Settings;
                var profileId = settings.profileSettings.GetProfileId(profile);
                var cdnProfilePath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath")
                    .Replace("[BuildTarget]", platform);

                // 基本信息
                buildConfig.ProjectConf.Appid = m_AppId;
                buildConfig.ProjectConf.CDN = $"{cdnProfilePath}/{buildVersion}";
                buildConfig.ProjectConf.projectName = m_ProductName;
                buildConfig.ProjectConf.DST = $"{BuildTool.c_RealOutputPath}/{profile}/{BuildTool.Platform}/{outputFileName}/../";
                buildConfig.ProjectConf.preloadFiles = string.Empty;
                buildConfig.ProjectConf.bundlePathIdentifier = "StreamingAssets";
                buildConfig.ProjectConf.bundleExcludeExtensions = "settings.json;catalog.json";

                // 调试编译选项
                buildConfig.CompileOptions.Webgl2 = true;
                buildConfig.CompileOptions.Il2CppOptimizeSize = true;
                buildConfig.CompileOptions.enableIOSPerformancePlus = true;
                buildConfig.CompileOptions.profilingFuncs = false;
                buildConfig.CompileOptions.CleanBuild = false;
                buildConfig.CompileOptions.brotliMT = false;
                buildConfig.CompileOptions.DeleteStreamingAssets = false;
                buildConfig.CompileOptions.enableProfileStats = false;

                EditorUtility.SetDirty(buildConfig);
                AssetDatabase.SaveAssets();

                return true;
            }
            else
            {
                return false;
            }
        }

        private void ProcessAfterBuild_Wechat(string profile, string outputFileName, string platform,
            string buildVersion)
        {
            var assets = AssetDatabase.FindAssets("t:WXEditorScriptObject");
            if (assets.Length > 0)
            {
                var configPath = AssetDatabase.GUIDToAssetPath(assets[0]);
                var buildConfig = AssetDatabase.LoadAssetAtPath<WXEditorScriptObject>(configPath);
                var bundles = ToolUtils.GetBundlesByLabel("Login");
                buildConfig.ProjectConf.preloadFiles = string.Join(";", bundles);
            }

            var localPath = $"{BuildTool.c_RealOutputPath}/{profile}/{platform}/{outputFileName}";

            // // 从输出移动到项目路径下
            if (WXConvertCore.DoExport(false) == WXConvertCore.WXExportError.SUCCEED)
            {
                Debug.Log($"转换小程序成功：{localPath}");
            }

            // 上传文件
            UploadUnionFolder(m_CdnProfile, profile, buildVersion, localPath, platform);
            
            // // 压缩纹理，构建新的webgl
            // var miniGameConf = UnityUtil.GetEditorConf();
            // WXAssetsTextTools.CompressText((success, message) => 
            // {
            //     if (success)
            //     {
            //         // 新的根目录
            //         var sourceMinFolder = $"{localPath}/../";
            //         var destMinFolder = $"{localPath}/../webgl-min";
            //
            //         // 构建webgl-min文件夹
            //         // BuildFolder
            //         var buildFolder = $"{destMinFolder}/Build";
            //         if (!Directory.Exists(buildFolder))
            //         {
            //             Directory.CreateDirectory(buildFolder);
            //         }
            //
            //         ToolUtils.MoveFile(sourceMinFolder, buildFolder, "webgl-mingl.data");
            //         ToolUtils.MoveFile(sourceMinFolder, buildFolder, "webgl-mingl.framework.js");
            //         ToolUtils.MoveFile(sourceMinFolder, buildFolder, "webgl-mingl.loader.js");
            //         ToolUtils.MoveFile(sourceMinFolder, buildFolder, "webgl-mingl.symbols.json");
            //         ToolUtils.MoveFile(sourceMinFolder, buildFolder, "webgl-mingl.wasm");
            //         // StreamingAssetsFolder
            //         var sourceDir = $"{sourceMinFolder}/webgl-minAssets";
            //         var destinationDir = $"{destMinFolder}/StreamingAssets";
            //         if (Directory.Exists(sourceDir))
            //         {
            //             ToolUtils.CopyDirectoryRecursively(sourceDir, destinationDir);
            //         }
            //
            //         // html
            //         ToolUtils.MoveFile(sourceMinFolder, destMinFolder, "webgl-minl", "webgl-minl.html");
            //         // br文件和binTxt
            //         // 原生文件名字
            //         var originalBrFileName = ToolUtils.GetFileName(localPath, "*.webgl.wasm.code.unityweb.wasm.br");
            //         var originalBinTxtName = ToolUtils.GetFileName(localPath, "*.webgl.data.unityweb.bin.txt");
            //         // 新生文件名字
            //         var minBrFileName = ToolUtils.GetFileName(sourceMinFolder, "*.webgl.wasm.code.unityweb.wasm.br");
            //         var minBinTxtName = ToolUtils.GetFileName(sourceMinFolder, "*.webgl.data.unityweb.bin.txt");
            //         // 移动文件
            //         ToolUtils.MoveFile(sourceMinFolder, destMinFolder, minBrFileName, originalBrFileName);
            //         ToolUtils.MoveFile(sourceMinFolder, destMinFolder, minBinTxtName, originalBinTxtName);
            //
            //         // 上传文件
            //         UploadUnionFolder(m_CdnProfile, profile, buildVersion, destMinFolder, platform);
            //     }
            //     else
            //     {
            //         Debug.LogError($"纹理压缩失败：{message}");
            //     }
            // }, miniGameConf.CompressTexture.bundleDir, debug: miniGameConf.CompressTexture.debugMode, force: miniGameConf.CompressTexture.force);
        }

        private void UploadUnionFolder(BuildCdnType type, string profile, string buildVersion, string localPath, string platform)
        {
            // Oss云端路径
            var remotePath = type switch
            {
                // 腾讯云 - WebGL
                BuildCdnType.OfficialWechat => $"{profile}/WebGL/{buildVersion}",
                _ => $"oss://hotfix-napoo-0/{profile}/WebGL/{buildVersion}"
            };
            // 要执行的完整命令
            var command = BuildTool.GetCommand(m_CdnProfile, false, localPath, remotePath);
            ToolUtils.ExecuteCommandByAdmins(command, $"{profile}-{platform}小程序上传Cdn成功", "上传Cdn失败");
        }
    }
}