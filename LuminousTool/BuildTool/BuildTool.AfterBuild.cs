using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

#if UNITY_IOS
using UnityEditor.iOS.Xcode;
using UnityEditor.Localization.Platform.iOS;
#endif

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        private const string c_NameSpaceKey = "@namespace";
        private const string c_ApplicationId = "@applicationId";
        private const string c_VersionCodeKey = "@versionCode";
        private const string c_VersionNameKey = "@versionName";
        private const string c_BuildPathKey = "@buildPath";
        
        public static void ProcessAfterBuild_Android(BuildData data, string outputFileName, string sourceFolderName, 
            string insertContent, string aabKeyName, string bundleDstFolder)
        {
            // 输出文件夹
            var tempOutputDir = $"{c_TempOutputPath}/{data.profile}/{Platform}";
            var realOutputDir = $"{c_RealOutputPath}/{data.profile}/{Platform}";
            
            if (!Directory.Exists(realOutputDir))
            {
                Directory.CreateDirectory(realOutputDir);
            }

            var outputSuffix = ToolUtils.GetBuildOutputSuffix(data);

            // 复制一个母体到指定位置
            var destFolder = $"{tempOutputDir}/{outputFileName}/TempAsForApk";
            var motherSourceDir = $"{ProjectPath}/{sourceFolderName}";
            ToolUtils.CopyDirectoryRecursively(motherSourceDir, destFolder);
            // 复制输出
            ModifyBeforeCopy(tempOutputDir, outputFileName, insertContent);
            // 拉起前复制输出的文件到固定输出目录
            ToolUtils.CopyDirectoryRecursively($"{tempOutputDir}/{outputFileName}/unityLibrary", $"{destFolder}/unityLibrary");
            // 复制远程bundle到包体
            var bundlePath = $"{ProjectPath}/ServerData/{data.profile}/{Platform}/{data.versionName}";
            string destPath;
            if (data.aab)
            {
                destPath = $"{destFolder}/{bundleDstFolder}/src/main/assets/aa/{Platform}/{data.versionName}";
            }
            else
            {
                destPath = $"{destFolder}/unityLibrary/src/main/assets/aa/{Platform}/{data.versionName}";
            }
            ToolUtils.CopyFile(bundlePath, destPath, ".bundle");
            // 修改对应的BundleVersionName和VersionCode
            ModifyFatherName(destFolder, data.productName);
            ModifyFatherVersion(destFolder, data.packageName);
            // 修改Icon和SplashLogo
            ModifyLogoAndIcon(destFolder);
            // 拉起AndroidStudio
            var realOutputPath = $"{realOutputDir}/{outputFileName}";
            CallAndroidStudio(destFolder, realOutputPath, outputSuffix, false);
            // 如果输出aab包，同时转为输出apks + apk
            if (data.aab)
            {
                CallAndroidStudio(destFolder, realOutputPath, outputSuffix, true);
                ConvertAabToApks(destFolder, realOutputPath, aabKeyName);
            }
        }

        
        public static void ProcessAfterBuild_iOS(BuildData data, string outputFileName)
        {
#if UNITY_IOS
            var realOutputDir = $"{c_RealOutputPath}/{data.profile}/{Platform}/{outputFileName}";
            // 复制远程bundle到包体
            var bundlePath = $"{ProjectPath}/ServerData/{data.profile}/{Platform}/{data.versionName}";
            var destPath = $"{realOutputDir}/Data/Raw/aa/{Platform}/{data.versionName}";
            ToolUtils.CopyFile(bundlePath, destPath, ".bundle");
            // 额外文件地址
            var extraSourceFolderPath = $"{ProjectPath}/iOSBuild_FeiFan";
            // 复制Info.plist到包体
            var sourceFilePath = $"{extraSourceFolderPath}/Info.plist";
            var destFilePath = $"{realOutputDir}/Info.plist";
            ToolUtils.CopyFile(sourceFilePath, destFilePath);
            // 更换子体的版本号
            var plist = new PlistDocument();
            plist.ReadFromFile(destFilePath);
            var rootDict = plist.root;
            rootDict["CFBundleShortVersionString"] = new PlistElementString(data.versionName);
            rootDict["CFBundleVersion"] = new PlistElementString($"{data.versionCode}");
            plist.WriteToFile(destFilePath);
            // 打开xcode文件夹
            var projPath = PBXProject.GetPBXProjectPath(realOutputDir);
            var project = new PBXProject();
            project.ReadFromFile(projPath);
            // 获取两个target的Guid
            var targetUnityFramework   = project.GetUnityFrameworkTargetGuid();
            var targetUnityIPhone  = project.GetUnityMainTargetGuid();
            // 添加swift文件和绑定Header
            AddSwift(extraSourceFolderPath, realOutputDir, project, targetUnityFramework, targetUnityIPhone);
            // 添加Sdk文件
            AddSdkFolder(extraSourceFolderPath, realOutputDir, project, targetUnityFramework, targetUnityIPhone, out var frameworkFolders, out var libraryFolders);
            // 杂项设置
            MiscSettings(project, targetUnityFramework, targetUnityIPhone, frameworkFolders, libraryFolders);
            // 添加框架
            AddFrameworks(project, targetUnityFramework, targetUnityIPhone);
            // Embed标记
            // var appLovinSdk = project.FindFileGuidByRealPath("SDK\\Extension\\Ad\\AppLovin\\AppLovinSDK.framework");
            // project.AddFileToEmbedFrameworks(targetUnityIPhone, appLovinSdk);
            // project.AddFileToEmbedFrameworks(targetUnityFramework, appLovinSdk);
            // 保存
            project.WriteToFile(projPath);
            // 最后一步命令
            File.WriteAllText($"{realOutputDir}/aCommand.txt", $"cd Downloads/{outputFileName}&&chmod +x process_symbols.sh&&xattr -d -r com.apple.quarantine ./*");
            Debug.Log("\u2705输出命令文件");
#endif
        }

        private static void CallAndroidStudio(string destFolder, string realOutputPath, string outputSuffix, bool aab)
        {
            var subPath = aab ? "bundle" : "apk";

            // 打apk
            var modeMark = "Release";
            var commandContent = aab ? "bundle" : "assemble";
            var command = $"cd /d \"{destFolder}\" && gradle {commandContent}{modeMark}";
            ToolUtils.ExecuteCommandByAdmins(command, $"请求输出{subPath}包：{command}", string.Empty);

            // aab 选择修复包输出
            if (aab)
            {
                // 移动输出
                var sourceFile2 =
                    $"{destFolder}/launcher/build/outputs/{subPath}/{modeMark.ToLower()}/launcher-{modeMark.ToLower()}.patched{outputSuffix}";
                if (File.Exists(sourceFile2))
                {
                    Debug.Log($"{outputSuffix}修复包输出成功");
                    File.Copy(sourceFile2, $"{realOutputPath}.patched{outputSuffix}", true);
                }
                else
                {
                    Debug.LogError($"{outputSuffix}修复包输出失败");
                }
            }
            else
            {
                // 移动输出
                var sourceFile =
                    $"{destFolder}/launcher/build/outputs/{subPath}/{modeMark.ToLower()}/launcher-{modeMark.ToLower()}{outputSuffix}";
                if (File.Exists(sourceFile))
                {
                    Debug.Log($"{outputSuffix}输出成功");
                    File.Copy(sourceFile, $"{realOutputPath}{outputSuffix}", true);
                }
                else
                {
                    Debug.LogError($"{outputSuffix}输出失败");
                }
            }
        }

        private static void ModifyBeforeCopy(string tempOutputDir, string outputFileName, string insertContent)
        {
            if (string.IsNullOrEmpty(insertContent))
            {
                return;
            }

            var sdkVersion = (int)PlayerSettings.Android.targetSdkVersion;
            var gradleFilePath = $"{tempOutputDir}/{outputFileName}/unityLibrary/build.gradle";
            var gradleContent = File.ReadAllText(gradleFilePath);
            var pattern = @$"(compileSdkVersion {sdkVersion}\s+buildToolsVersion '34.0.0'\s*)(compileOptions)";
            var replacement = $"$1{insertContent}\n    $2";
            gradleContent = Regex.Replace(gradleContent, pattern, replacement, RegexOptions.Multiline);

            pattern = @"^\s*ndkPath\s*""[^""]*""\s*\r?\n?";
            gradleContent = Regex.Replace(gradleContent, pattern, string.Empty, RegexOptions.Multiline);
            
            File.WriteAllText(gradleFilePath, gradleContent);
        }
        
        private static void ModifyFatherVersion(string destFolder, string packageName)
        {
            if (string.IsNullOrEmpty(packageName))
            {
                return;
            }

            var path = $"{destFolder}/launcher/build.gradle";
            var content = File.ReadAllText(path);
            content = content.Replace(c_VersionCodeKey, $"{PlayerSettings.Android.bundleVersionCode}");
            content = content.Replace(c_VersionNameKey, $"\'{PlayerSettings.bundleVersion}\'");
            content = content.Replace(c_NameSpaceKey, $"namespace \"{packageName}\"");
            content = content.Replace(c_ApplicationId, $"\'{packageName}\'");

            // 打aab
            var modeMark = "Release";
            var sourceFile = $"{destFolder}/launcher/build/outputs/bundle/{modeMark.ToLower()}";
            content = content.Replace(c_BuildPathKey, $"\'{sourceFile}\'");
            File.WriteAllText(path, content);
            
            path = $"{destFolder}/launcher/google-services.json";
            if (File.Exists(path))
            {
                var pattern = "\\\"package_name\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"";
                var replacement = $@"""package_name"": ""{packageName}""";
                content = File.ReadAllText(path);
                content = Regex.Replace(content, pattern, replacement);
                File.WriteAllText(path, content);
            }
            
            Debug.Log($"替换包名为：{packageName}");
        }

        private static void ModifyFatherName(string destFolder, string productName)
        {
            if (string.IsNullOrEmpty(productName))
            {
                return;
            }
            
            var path = $"{destFolder}/launcher/src/main/res/values/strings.xml";
            var pattern = @"<string name=""app_name"">.*?</string>";
            var replacement = $"<string name=\"app_name\">{productName}</string>";
            try
            {
                var fileContent = File.ReadAllText(path);
                var updatedContent = Regex.Replace(fileContent, pattern, replacement);
                File.WriteAllText(path, updatedContent);
                Debug.Log($"替换产品名为：{productName}");
            }
            catch (Exception ex)
            {
                Debug.LogError("发生错误：" + ex.Message);
            }
        }

        private static void ModifyLogoAndIcon(string destFolder)
        {
            var folderNames = new List<string>() { "mipmap-hdpi", "mipmap-ldpi", "mipmap-mdpi", "mipmap-xhdpi", "mipmap-xxhdpi", "mipmap-xxxhdpi" };
            folderNames.ForEach(folderName =>
            {
                var originPath = $"{destFolder}/../launcher/src/main/res/{folderName}";
                if (!Directory.Exists(originPath))
                {
                    return;
                }
                
                var destPath = $"{destFolder}/launcher/src/main/res/{folderName}";
                ToolUtils.CopyFile(originPath, destPath, ".png");
            });
        }
        
        private static void ConvertAabToApks(string destFolder, string realOutputPath, string aabKeyName)
        {
            var aabPath = $"{realOutputPath}.patched.aab";
            var outputPath = $"{realOutputPath}.patched.apks";
            
            if (!File.Exists(aabPath))
            {
                Debug.Log($"{aabPath}修复包不存在");
                return;
            }
            
            if (!string.IsNullOrEmpty(aabKeyName))
            {
                var keyPath = $"{destFolder}/launcher/{aabKeyName}.jks";
                var command =$"cd /d \"{c_AabToApksPath}\" && java -jar bundletool-all-1.15.6.jar build-apks --bundle={aabPath} --output={outputPath} --ks={keyPath} --mode=universal --ks-pass=pass:gt123456 --key-pass=pass:gt123456 --ks-key-alias=GT";
                ToolUtils.ExecuteCommandByAdmins(command, "转化aab为apks包成功", $"转化aab为apks包失败:{command}");
            }
            else
            {
                var command =$"cd /d \"{c_AabToApksPath}\" && java -jar bundletool-all-1.15.6.jar build-apks --bundle={aabPath} --output={outputPath} --mode=universal --ks-pass=pass:gt123456 --key-pass=pass:gt123456 --ks-key-alias=GT";
                ToolUtils.ExecuteCommandByAdmins(command, "转化aab为apks包成功", $"转化aab为apks包失败:{command}");
            }
        }


#if UNITY_IOS
        #region FeiFan_iOS
        
        private static void AddSwift(string extraFolder, string outputFolder, PBXProject proj, string targetUnityFramework, string targetUnityIPhone)
        {
            // 添加 Swift 文件
            var swiftFileName = "MySwift.swift";
            var swiftSrcPath = $"{extraFolder}/{swiftFileName}";
            var swiftDstPath = $"{outputFolder}/{swiftFileName}";
            ToolUtils.CopyFile(swiftSrcPath, swiftDstPath);
            
            var swiftFileGuid = proj.AddFile(swiftFileName, swiftFileName);
            proj.AddFileToBuild(targetUnityFramework, swiftFileGuid);
            proj.AddFileToBuild(targetUnityIPhone, swiftFileGuid);

            // 设置 Swift 支持和 Bridging Header
            var headerFileName = "Unity-iPhone-Bridging-Header.h";
            var headerSrcPath = $"{extraFolder}/{headerFileName}";
            var headerDstPath = $"{outputFolder}/{headerFileName}";
            ToolUtils.CopyFile(headerSrcPath, headerDstPath);
            
            proj.SetBuildProperty(targetUnityIPhone, "SWIFT_VERSION", "6.0");
            proj.SetBuildProperty(targetUnityFramework, "SWIFT_VERSION", "6.0");
            proj.SetBuildProperty(targetUnityIPhone, "ENABLE_BITCODE", "NO");
            proj.SetBuildProperty(targetUnityIPhone, "SWIFT_OBJC_BRIDGING_HEADER", headerFileName);
            
            Debug.Log("\u2705添加Swift文件和修改Bridging Header引用");
        }

        private static void AddSdkFolder(string extraFolder, string outputPath, PBXProject proj, string targetUnityFramework, string targetUnityIPhone, 
            out HashSet<string> frameworkFolders, out HashSet<string> libraryFolders)
        {
            var dstSdkPath = Path.Combine(outputPath, "SDK");
            var srcSdkPath = Path.Combine(extraFolder, "SDK");
            if (Directory.Exists(dstSdkPath))
            {
                Directory.Delete(dstSdkPath, true);
            }
            
            FileUtil.CopyFileOrDirectory(srcSdkPath, dstSdkPath);
            
            frameworkFolders = new HashSet<string>();
            libraryFolders = new HashSet<string>();
            
            // 递归添加所有文件
            AddSdkFilesRecursively(proj, dstSdkPath, "SDK", targetUnityFramework, targetUnityIPhone, ref frameworkFolders, ref libraryFolders);
            
            Debug.Log("\u2705添加Sdk文件夹");
        }
        
        private static void AddSdkFilesRecursively(PBXProject proj, string folderPath, string groupPath, string targetFramework, string targetUnityIPhone, 
            ref HashSet<string> frameworkFolders, ref HashSet<string> libraryFolders)
        {
            var pass = folderPath.EndsWith(".bundle");
            if (pass)
            {
                var fileGuid = proj.AddFile(groupPath, groupPath);
                var targetGuid = folderPath.Contains("NPNeonovaPlatform.bundle") || folderPath.Contains("PAGAdSDK.bundle") ? targetUnityIPhone : targetFramework;
                proj.AddFileToBuild(targetGuid, fileGuid);
                
                return;
            }

            pass = folderPath.EndsWith(".framework");
            if (pass)
            {
                var bothFiles = new[]
                {
                    "AppLovinSDK.framework",
                };

                var frameworkName = Path.GetFileName(folderPath);
                // 添加文件夹结构
                var fileGuid = proj.AddFile(groupPath, groupPath);
                if (bothFiles.Any(f => f.Equals(frameworkName)))
                {
                    proj.AddFileToBuild(targetUnityIPhone, fileGuid);
                    proj.AddFileToBuild(targetFramework, fileGuid);
                }
                else
                {
                    proj.AddFileToBuild(targetFramework, fileGuid);
                }
                
                // 添加framework到工程构建
                fileGuid = proj.AddFile(groupPath, groupPath, PBXSourceTree.Sdk);
                proj.AddFileToBuild(targetFramework, fileGuid);
                // Debug.Log($"添加了{frameworkName}");
                
                // 添加framework目录
                frameworkFolders.Add(groupPath.Replace($"/{frameworkName}", string.Empty));

                return;
            }
            
            var onlyUnityIPhoneFiles = new[]
            {
                "GoogleService-Info.plist",
                "NeonovaGames.MP4",
            };
            
            foreach (var file in Directory.GetFiles(folderPath))
            {
                var fileName = Path.GetFileName(file);
                if (fileName.Equals(".DS_Store"))
                {
                    continue;
                }

                if (fileName.EndsWith(".a") && fileName.Contains("lib"))
                {
                    // 说明要纳入libraryFolders
                    libraryFolders.Add(groupPath);
                }
                
                var localPath = Path.Combine(groupPath, fileName);
                var fileGuid = proj.AddFile(localPath, localPath);

                var targetGuid = onlyUnityIPhoneFiles.Any(f => fileName.Equals(f)) ? targetUnityIPhone : targetFramework;
                proj.AddFileToBuild(targetGuid, fileGuid);
            }
            
            // 递归子文件夹
            foreach (var dir in Directory.GetDirectories(folderPath))
            {
                var dirName = Path.GetFileName(dir);
                AddSdkFilesRecursively(proj, dir, $"{groupPath}/{dirName}", targetFramework, targetUnityIPhone, ref frameworkFolders, ref libraryFolders);
            }
        }

        private static void MiscSettings(PBXProject proj, string targetFramework, string targetUnityIPhone, HashSet<string> frameworkFolders, HashSet<string> libraryFolders)
        {
            proj.AddKnownRegion("zh-Hant");
            proj.AddBuildProperty(targetFramework, "OTHER_LDFLAGS", "-ObjC");
            proj.AddBuildProperty(targetUnityIPhone, "OTHER_LDFLAGS", "-ObjC");
            
            foreach (var frameworkFolder in frameworkFolders)
            {
                proj.AddBuildProperty(targetFramework, "FRAMEWORK_SEARCH_PATHS", $"$(PROJECT_DIR)/{frameworkFolder}");
            }
            
            proj.AddBuildProperty(targetUnityIPhone, "FRAMEWORK_SEARCH_PATHS", "$(PROJECT_DIR)/SDK");
            proj.AddBuildProperty(targetUnityIPhone, "FRAMEWORK_SEARCH_PATHS", "$(PROJECT_DIR)/SDK/Extension/Ad/AppLovin");
            
            foreach (var libraryFolder in libraryFolders)
            {
                proj.AddBuildProperty(targetFramework, "LIBRARY_SEARCH_PATHS", $"$(PROJECT_DIR)/{libraryFolder}");
            }
            proj.AddBuildProperty(targetFramework, "LIBRARY_SEARCH_PATHS", "$(PROJECT_DIR)/Frameworks");
            
            Debug.Log("\u2705设置杂项属性");
        }

        private static void AddFrameworks(PBXProject proj, string targetFramework, string targetUnityIPhone)
        {
            // 要添加的 framework 列表（默认必选）
            var requiredFrameworks = new List<string>
            {
                "AppTrackingTransparency.framework",
                "MediaPlayer.framework",
                "DeviceCheck.framework",
                "MobileCoreServices.framework",
                "WebKit.framework",
                "CoreMedia.framework",
                "AVFoundation.framework",
                "CoreGraphics.framework",
                "CoreTelephony.framework",
                "AdSupport.framework",
                "Security.framework",
                "SystemConfiguration.framework",
                "JavaScriptCore.framework",
                "StoreKit.framework",
                "SafariServices.framework",
                "Accelerate.framework",
                "LocalAuthentication.framework",
                "AuthenticationServices.framework",
                "MessageUI.framework",
                "libz.tbd",
                "libc++.tbd",
                "libresolv.tbd"
            };
            
            // 必须标记为 Optional 的框架
            var optionalFrameworks = new List<string>
            {
                "AdServices.framework",
                "UserNotificationsUI.framework",
                "UserNotifications.framework",
                "SwiftUI.framework"
            };

            // 广告变现时才需，但脚本中按需求总是添加（你可在外层判断）
            var adOptionalFrameworks = new List<string>
            {
                "CoreMotion.framework",
                "CFNetwork.framework",
                "VideoToolbox.framework",
                "libresolv.9.tbd",
                "libsqlite3.tbd",
                "libbz2.tbd",
                "libxml2.tbd",
                "libiconv.tbd",
                "libc++abi.tbd",
                "libxml2.2.tbd"
            };
            
            void AddAll(string filePath, bool isOptional)
            {
                if (filePath.EndsWith(".tbd"))
                {
                    var fileGuid = proj.AddFile($"usr/lib/{filePath}", $"Frameworks/{filePath}", PBXSourceTree.Sdk);
                    proj.AddFileToBuild(targetUnityIPhone, fileGuid);
                    proj.AddFileToBuild(targetFramework, fileGuid);
                }
                else
                {
                    proj.AddFrameworkToProject(targetUnityIPhone, filePath, isOptional);
                    proj.AddFrameworkToProject(targetFramework, filePath, isOptional);
                }
            }

            foreach (var fw in requiredFrameworks)
                AddAll(fw, false);

            foreach (var fw in optionalFrameworks)
                AddAll(fw, true);

            foreach (var fw in adOptionalFrameworks)
                AddAll(fw, false);
            
            Debug.Log("\u2705添加框架文件");
        }

        #endregion
#endif
    }
}
