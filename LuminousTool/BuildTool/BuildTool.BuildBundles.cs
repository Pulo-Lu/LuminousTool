using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BuiltIn;
using Newtonsoft.Json;
using Obfuz.Settings;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        #region 全量包

        public static bool ProcessFullBuild_BundleModify(string profile, string buildVersion)
        {
            if (!ActivateProfile(profile))
            {
                return false;
            } 

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            
            // build记录文件夹
            var profileFolder = $"{ProjectPath}/ServerData/{profile}/{Platform}";
            // bundle文件夹
            var bundleFolder = $"{profileFolder}/{buildVersion}";
            if (!Directory.Exists(bundleFolder))
            {
                Directory.CreateDirectory(bundleFolder);
            }
            // 清除AsBundle旧缓存
            settings.ActivePlayerDataBuilder.ClearCachedData();
            // bin文件输出
            settings.ContentStateBuildPath = $"{ProjectPath}/ServerData/{profile}";
            // 重定向云端加载和构造路径
            var profileId = settings.profileSettings.GetProfileId(profile);
            var remoteLoadPath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath");
            var remoteBuildPath = settings.profileSettings.GetValueByName(profileId, "Remote.BuildPath");
            // 防止脏了，校正它
            var pattern = @"(/\[BuildTarget\])/.*";
            remoteLoadPath = Regex.Replace(remoteLoadPath, pattern, "$1");
            remoteBuildPath = Regex.Replace(remoteBuildPath, pattern, "$1");
            // 设置新的地址
            settings.profileSettings.SetValue(profileId, "Remote.LoadPath", $"{remoteLoadPath}/{buildVersion}");
            settings.profileSettings.SetValue(profileId, "Remote.BuildPath", $"{remoteBuildPath}/{buildVersion}");
            
            // 开始Build
            Debug.Log("请求AsBundle的构建");
            AddressableAssetSettings.BuildPlayerContent(out var result);
            
            // ----------------------------------------bundle文件夹------------------------------------------------------
            MoveBundles(bundleFolder, buildVersion);
            
            // ----------------------------------------local文件夹-------------------------------------------------------
            // 移动一下binFile
            MoveBinFile(bundleFolder, result);
            // 移动一下混淆映射
            MoveObfuzFile(bundleFolder);
            // 记录一下bundle的版本
            WriteBundleVersion(bundleFolder, buildVersion);
            // 记录bundle的hash
            WriteBundleRecord(bundleFolder, result);
            
            // ----------------------------------------version文件夹-----------------------------------------------------
            // 写入云端版本信息
            WriteRemoteVersionFile(bundleFolder, buildVersion);
            // 初始化校正内容的记录
            WriteRemoteModifyRecord(bundleFolder, buildVersion, buildVersion, string.Empty);
            
            // ----------------------------------------本地打包记录-------------------------------------------------------
            // 更新build记录
            if (GetBuildRecord(profile, Platform, out var buildVersions))
            {
                buildVersions.Add(buildVersion);
            }
            else
            {
                buildVersions = new List<string>() { buildVersion };
            }
            // 写入记录
            File.WriteAllText($"{profileFolder}/BuildRecord.txt", string.Join(";", buildVersions));
            
            // 重置profile的地址记录
            settings.profileSettings.SetValue(profileId, "Remote.LoadPath", remoteLoadPath);
            settings.profileSettings.SetValue(profileId, "Remote.BuildPath", remoteBuildPath);
            
            Debug.Log("Bundle构建完成");
            
            return true;
        }
        
        public static bool ProcessFullBuild_WebGL(string profile, string buildVersion)
        {
            if (!ActivateProfile(profile))
            {
                return false;
            }
            
            var bundleFolder = $"{ProjectPath}/ServerData/{profile}/{Platform}";
            if (!Directory.Exists(bundleFolder))
            {
                Directory.CreateDirectory(bundleFolder);
            }
            // 写入云端版本信息
            WriteRemoteVersionFile(bundleFolder, buildVersion);
            // 清除AsBundle旧缓存
            AddressableAssetSettingsDefaultObject.Settings.ActivePlayerDataBuilder.ClearCachedData();
            // bin文件输出
            AddressableAssetSettingsDefaultObject.Settings.ContentStateBuildPath = $"{ProjectPath}/ServerData/{profile}";
            // 开始Build
            Debug.Log("请求AsBundle的构建");
            AddressableAssetSettings.BuildPlayerContent(out var result);
            // ----------------------------------------bundle文件夹------------------------------------------------------
            MoveBundles(bundleFolder, buildVersion);
            // 移动一下binFile
            MoveBinFile(bundleFolder, result);
            // 移动一下混淆映射
            MoveObfuzFile(bundleFolder);
            
            Debug.Log("Bundle构建完成");
            
            return true;
        }

        public static bool GetBuildRecord(string profile, string platform, out List<string> buildVersions)
        {
            var profileFolder = $"{ProjectPath}/ServerData/{profile}/{platform}";
            
            if (!Directory.Exists(profileFolder))
            {
                Directory.CreateDirectory(profileFolder);
            }

            var filePath = $"{profileFolder}/BuildRecord.txt";
            if (!File.Exists(filePath))
            {
                buildVersions = null;
                return false;
            }
            
            var buildRecord = File.ReadAllText(filePath);
            if (string.IsNullOrEmpty(buildRecord))
            {
                buildVersions = null;
                return false;
            }
            else
            {
                buildVersions = buildRecord.Split(';').ToList();
                return true;
            }
        }
        
        private static void MoveBinFile(string bundleFolder, AddressablesPlayerBuildResult result)
        {
            var binFilePath = result.FileRegistry.GetFilePaths().First(file => file.Contains(c_BinFile));
            var destinationFolder = $"{bundleFolder}/local";
            if (!Directory.Exists(destinationFolder))
            {
                Directory.CreateDirectory(destinationFolder);
            }
            
            var destFilePath = $"{destinationFolder}/{c_BinFile}";
            if (File.Exists(destFilePath))
            {
                File.Delete(destFilePath);
            }
            
            File.Move(binFilePath, destFilePath);
        }

        private static void MoveObfuzFile(string bundleFolder)
        {
            if (!EnableObfuz)
            {
                return;
            }
            
            var destinationFolder = $"{bundleFolder}/local";
            if (!Directory.Exists(destinationFolder))
            {
                Directory.CreateDirectory(destinationFolder);
            }

            var fileName = ObfuzSettings.Instance.symbolObfusSettings.debug ? "symbol-mapping-debug" : "symbol-mapping";
            var sourceFilePath = $"{ProjectPath}/Assets/Obfuz/SymbolObfus/{fileName}.xml";
            var destFilePath = $"{destinationFolder}/{fileName}.xml";
            File.Copy(sourceFilePath, destFilePath, true);
        }

        private static void MoveBundles(string bundleFolder, string bundleVersion)
        {
            var destinationDir = $"{bundleFolder}/{bundleVersion}/bundles";
            ToolUtils.CopyDirectory(bundleFolder, destinationDir);
        }

        private static void WriteBundleVersion(string bundleFolder, string bundleVersion)
        {
            var destinationDir = $"{bundleFolder}/local";
            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            var versionFile = $"{destinationDir}/BundleVersion.txt";
            var bundleRecord = new List<string>();
            if (File.Exists(versionFile))
            {
                bundleRecord.AddRange(File.ReadAllText(versionFile).Split(';').Select(ToolUtils.ClearString));
            }

            bundleRecord.Add(bundleVersion);
            File.WriteAllText(versionFile, string.Join(";\n", bundleRecord));
        }
        
        public static void WriteForceUpdateRecord(string profile, string platform, ForceUpdateInfo forceUpdateInfo)
        {
            var profileFolder = $"{ProjectPath}/ServerData/{profile}/{platform}";
            
            if (!Directory.Exists(profileFolder))
            {
                Directory.CreateDirectory(profileFolder);
            }

            var filePath = $"{profileFolder}/VersionInfo.json";
            if (!File.Exists(filePath))
            {
                // 创建空文件并关闭句柄
                using (File.Create(filePath)) { }
            }
            
            // 写入记录
            var json = JsonConvert.SerializeObject(forceUpdateInfo, Formatting.Indented);
            File.WriteAllText(filePath, json);
        }
        
        private static void WriteBundleRecord(string bundleFolder, AddressablesPlayerBuildResult result)
        {
            var destinationDir = $"{bundleFolder}/local";
            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            var recordFile = $"{destinationDir}/BundleRecord.txt";
            var recordContent = new List<string>();

            var bundleFiles = result.FileRegistry.GetFilePaths().Where(x => x.EndsWith(".bundle")).Select(Path.GetFileNameWithoutExtension);
            foreach (var bundleFile in bundleFiles)
            {
                var splitIndex = bundleFile.LastIndexOf('_');
                var bundleName = bundleFile.Substring(0, splitIndex);
                var bundleHash = bundleFile.Substring(splitIndex + 1, bundleFile.Length - splitIndex - 1);
                recordContent.Add($"{bundleName}-{bundleHash}");
            }

            File.WriteAllText(recordFile, string.Join(";\n", recordContent));
        }

        private static void WriteBundleRecord(string bundleFolder, Dictionary<string, string> bundleHashMap)
        {
            // 把新的hashMap写入到本地
            var newRecordContent = bundleHashMap.Select(kvp => $"{kvp.Key}-{kvp.Value}").ToList();
            File.WriteAllText($"{bundleFolder}/local/BundleRecord.txt", string.Join(";\n", newRecordContent));
        }

        private static void ReadBundleRecord(string bundleFolder, out Dictionary<string, string> bundleHashMap)
        {
            bundleHashMap = new Dictionary<string, string>();
            var bundleHashFilePath = $"{bundleFolder}/local/BundleRecord.txt";
            if (!File.Exists(bundleHashFilePath))
            {
                return;
            }

            var bundleInfos = File.ReadAllText(bundleHashFilePath).Split(';');
            foreach (var bundleInfo in bundleInfos)
            {
                var info = bundleInfo.Split('-');
                var bundleName = ToolUtils.ClearString(info[0]);
                var bundleHash = info[1];
                bundleHashMap[bundleName] = bundleHash;
            }
        }

        #endregion

        #region 增量包

        public static void ProcessHotBuild_Version(string profile, string buildVersion, string newVersion, string oldVersion, BuildTarget target)
        {
            var platform = target.ToString();
            
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var profileId = settings.profileSettings.GetProfileId(profile);
            var remoteLoadPath = settings.profileSettings.GetValueByName(profileId, "Remote.LoadPath");
            var remoteBuildPath = settings.profileSettings.GetValueByName(profileId, "Remote.BuildPath");
            
            settings.profileSettings.SetValue(profileId, "Remote.LoadPath", $"{remoteLoadPath}/{buildVersion}");
            settings.profileSettings.SetValue(profileId, "Remote.BuildPath", $"{remoteBuildPath}/{buildVersion}");
            
            // bundle文件夹
            var bundleFolder = $"{ProjectPath}/ServerData/{profile}/{platform}/{buildVersion}";
            
            // 读取热更前的Bundle记录
            ReadBundleRecord(bundleFolder, out var bundleHashMap);
            
            // 增量包构造
            var result = ContentUpdateScript.BuildContentUpdate(AddressableAssetSettingsDefaultObject.Settings, Path.Combine(bundleFolder, $"local/{c_BinFile}"));
            // 检查结果
            if (result == null)
            {
                Debug.LogError("检查结果为空");
                return;
            }
            
            // ----------------------------------------bundle文件夹------------------------------------------------------
            MoveBundles(bundleFolder, newVersion);
            
            // ----------------------------------------local文件夹-------------------------------------------------------
            // 读取Bundle校正文件记录
            var modifyRecord = ReadRemoteModifyRecord(bundleFolder, buildVersion);
            // 比对更新内容
            CheckBundleModify(result, bundleHashMap, modifyRecord, bundleFolder, out var hotFixLog, out var deltaContents);
            // 写入热更日志
            WriteHotFixLog(hotFixLog, deltaContents, profile, buildVersion, oldVersion, newVersion);
            // 写入bundle的hash
            WriteBundleRecord(bundleFolder, bundleHashMap);

            // ----------------------------------------version文件夹-----------------------------------------------------
            // 写入修改后的校正内容
            WriteRemoteModifyRecord(bundleFolder, buildVersion, newVersion, string.Join(";", modifyRecord));
            // 写入云端版本文件
            WriteRemoteVersionFile(bundleFolder, newVersion);
            
            // 重新写入
            settings.profileSettings.SetValue(profileId, "Remote.LoadPath", remoteLoadPath);
            settings.profileSettings.SetValue(profileId, "Remote.BuildPath", remoteBuildPath);
            
            // 上传
            UploadBundles(profile, buildVersion, newVersion, target, false);
        }

        public static void ProcessHotBuild_WebGL(string profile, string newVersion, BuildTarget target)
        {
            var platform = target.ToString();
            // bundle文件夹
            var bundleFolder = $"{ProjectPath}/ServerData/{profile}/{platform}";
            // 云端版本文件
            WriteRemoteVersionFile(bundleFolder, newVersion);
            // 对应的bin文件记录
            var filePath = Path.Combine(bundleFolder, $"local/{c_BinFile}");
            // 增量包构造
            var result = ContentUpdateScript.BuildContentUpdate(AddressableAssetSettingsDefaultObject.Settings, filePath);
            // 检查结果
            if (result == null)
            {
                Debug.LogError("检查结果为空");
                return;
            }
            
            Debug.Log("请求上传AsBundle到Cdn");
            
            // 阿里云
            // 资源路径
            var bundlePath = $"{ProjectPath}/ServerData/{profile}/{platform}";
            // Oss云端路径
            var ossCloudPath = $"oss://hotfix-napoo-0/{profile}/{platform}";
            // 更新模式
            var updatePattern = "--update --delete --force";
            // 要执行的完整命令
            var command = $"cd /d {c_OssPath} && ossutil --config-file {c_OssPath}/.ossutilconfig sync {bundlePath} {ossCloudPath} {updatePattern}";

            ToolUtils.ExecuteCommandByAdmins(command, $"{profile}-{platform}上传到Cdn成功", "上传Cdn失败");
            
            Debug.Log("AsBundle上传CDN完成");
        }

        #endregion

        #region 上传资源包

        public static void UploadBundles(string profile, string buildVersion, string bundleVersion, BuildTarget target, bool force)
        {
            var cdnType = (BuildCdnType)Enum.Parse(typeof(BuildCdnType), profile);
            var localFolder = GetLocalFolderPath(profile, buildVersion, bundleVersion, target);
            var localPath = GetLocalBundlePath(cdnType, localFolder);
            var remotePath = GetRemoteBundlePath(cdnType, profile, buildVersion, bundleVersion, target);
            var command = GetCommand(cdnType, force, localPath, remotePath);
            Debug.Log($"请求上传Bundle到Cdn：{command}");
            ToolUtils.ExecuteCommandByAdmins(command, $"{profile}-{target}上传到Cdn成功", "上传Cdn失败");
            Debug.Log("Bundle上传Cdn完成");
        }

        public static void UploadOneBundle(string bundleName, string profile, string buildVersion, string bundleVersion, BuildTarget target)
        {
            var cdnType = (BuildCdnType)Enum.Parse(typeof(BuildCdnType), profile);
            var localFolder = GetLocalFolderPath(profile, buildVersion, bundleVersion, target);
            var localPath = $"{localFolder}/bundles/{bundleName}.bundle";
            var remoteFolder = GetRemoteBundlePath(cdnType, profile, buildVersion, bundleVersion, target);
            var remotePath = $"{remoteFolder}/{bundleName}.bundle";
            
            var command = GetCommand(cdnType, true, localPath, remotePath);
            
            Debug.Log($"请求上传{bundleName}到Cdn：{command}");
            ToolUtils.ExecuteCommandByAdmins(command, $"{profile}-{target}-{bundleName}上传到Cdn成功", "上传Cdn失败");
            Debug.Log($"{bundleName}上传Cdn完成");
        }

        private static string GetLocalFolderPath(string profile, string buildVersion, string bundleVersion, BuildTarget target)
        {
            var platform = target.ToString();
            return target == BuildTarget.WebGL ? GetWebUploadFolderPath(profile, buildVersion, platform) : GetAndroidIosUploadFolderPath(profile, buildVersion, bundleVersion, platform);
        }

        private static string GetLocalBundlePath(BuildCdnType type, string localFolder)
        {
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialFeiFan:
                {
                    // 腾讯云 - Android & iOS
                    return $"{localFolder}/bundles";
                }
                case BuildCdnType.OfficialWechat:
                {
                    // 腾讯云 - WebGL
                    return $"{localFolder}/StreamingAssets";
                }
                default:
                {
                    return $"{localFolder}/bundles";
                }
            }
        }

        private static string GetRemoteBundlePath(BuildCdnType type, string profile, string buildVersion, string bundleVersion, BuildTarget target)
        {
            var platform = target.ToString();
            
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialFeiFan:
                {
                    // 腾讯云 - Android & iOS
                    return $"{profile}/{platform}/{buildVersion}/{bundleVersion}";
                }
                case BuildCdnType.OfficialWechat:
                {
                    // 腾讯云 - WebGL
                    return $"{profile}/{platform}/{buildVersion}/StreamingAssets";
                }
                default:
                {
                    // 阿里云
                    if (target == BuildTarget.WebGL)
                    {
                        return $"oss://hotfix-napoo-0/{profile}/{platform}";
                    }
                    else
                    {
                        return $"oss://hotfix-napoo-0/{profile}/{platform}/{buildVersion}/{bundleVersion}";
                    }
                }
            }
        }

        /// <summary>
        /// 拼接上传命令（文件夹上传）
        /// </summary>
        /// <param name="type"></param>
        /// <param name="force"></param>
        /// <param name="localPath"></param>
        /// <param name="remotePath"></param>
        /// <returns></returns>
        public static string GetCommand(BuildCdnType type, bool force, string localPath, string remotePath)
        {
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialWechat:
                {
                    // 更新模式
                    var updatePattern = force ? "-rs -f --delete" : "-rs -f";
                    var config = $"{c_OssPath}/coscmd/.guangzhou.conf";
                    // 腾讯云
                    return $"coscmd -c {config} upload {updatePattern} {localPath} {remotePath}";
                }
                case BuildCdnType.OfficialFeiFan:
                {
                    // 更新模式
                    var updatePattern = force ? "-rs -f --delete" : "-rs -f";
                    var config = $"{c_OssPath}/coscmd/.taiwan.conf";
                    // 腾讯云
                    return $"coscmd -c {config} upload {updatePattern} {localPath} {remotePath}";
                }
                default:
                {
                    // 更新模式
                    var updatePattern = force ? "--delete --force" : "--update --delete --force";
                    // 阿里云
                    return $"cd /d {c_OssPath} && ossutil --config-file {c_OssPath}/.ossutilconfig sync {localPath} {remotePath} {updatePattern}";
                }
            }
        }

        /// <summary>
        /// 拼接上传命令（单文件上传）
        /// </summary>
        /// <param name="type"></param>
        /// <param name="force"></param>
        /// <param name="localPath"></param>
        /// <param name="remotePath"></param>
        /// <returns></returns>
        private static string GetUploadForceCommand(BuildCdnType type, bool force, string localPath, string remotePath)
        {
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialWechat:
                {
                    // 更新模式
                    var updatePattern = "-rs -f";
                    var config = $"{c_OssPath}/coscmd/.guangzhou.conf";
                    // 腾讯云
                    return $"coscmd -c {config} upload {updatePattern} {localPath} {remotePath}";
                }
                case BuildCdnType.OfficialFeiFan:
                {
                    // 更新模式
                    var updatePattern = "-rs -f";
                    var config = $"{c_OssPath}/coscmd/.taiwan.conf";
                    // 腾讯云
                    return $"coscmd -c {config} upload {updatePattern} {localPath} {remotePath}";
                }
                default:
                {
                    // 更新模式
                    var updatePattern = force ? "--force" : "--update --force";
                    // 阿里云
                    return
                        $"cd /d {c_OssPath} && ossutil --config-file {c_OssPath}/.ossutilconfig cp {localPath} {remotePath} {updatePattern}";
                }
            }
        }

        #endregion

        #region 上传版本文件
        
        public static void UploadForceVersion(string profile, BuildTarget target)
        {
            
            var cdnType = (BuildCdnType)Enum.Parse(typeof(BuildCdnType), profile);
            var localFolder = $"{ProjectPath}/ServerData/{profile}/{target.ToString()}";
            var localPath = $"{localFolder}/VersionInfo.json";
            
            var remoteFolder = GetRemoteForceVersionPath(cdnType, profile, target);
            var remotePath = $"{remoteFolder}/VersionInfo.json";
            
            var command = GetUploadForceCommand(cdnType, true, localPath, remotePath);
           
            Debug.Log($"请求上传强更版本文件到Cdn：{command}");
            ToolUtils.ExecuteCommandByAdmins(command, $"{profile}-{target}强更版本文件上传到Cdn成功", "上传Cdn失败");
            Debug.Log("强更版本文件上传Cdn完成");
        }

        public static void UploadVersion(string profile, string buildVersion, string bundleVersion, BuildTarget target)
        {
            var cdnType = (BuildCdnType)Enum.Parse(typeof(BuildCdnType), profile);
            var localFolder = GetLocalFolderPath(profile, buildVersion, bundleVersion, target);
            var localPath = GetLocalVersionPath(cdnType, localFolder, buildVersion);
            
            var remotePath = GetRemoteVersionPath(cdnType, profile, buildVersion, target);
            var command = GetCommand(cdnType, true, localPath, remotePath);
            Debug.Log($"请求上传版本文件到Cdn：{command}");
            ToolUtils.ExecuteCommandByAdmins(command, $"{profile}-{target}版本文件上传到Cdn成功", "上传Cdn失败");
            Debug.Log("版本文件上传Cdn完成");
        }

        private static string GetLocalVersionPath(BuildCdnType type, string localFolder, string buildVersion)
        {
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialFeiFan:
                {
                    // 腾讯云 - Android & iOS
                    return $"{localFolder}/version";
                }
                case BuildCdnType.OfficialWechat:
                {
                    // 腾讯云 - WebGL
                    return $"{localFolder}/{buildVersion}/version";
                }
                default:
                {
                    return $"{localFolder}/version";
                }
            }
        }
        
        private static string GetRemoteVersionPath(BuildCdnType type, string profile, string buildVersion, BuildTarget target)
        {
            var platform = target.ToString();
            
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialWechat:
                case BuildCdnType.OfficialFeiFan:
                {
                    // 腾讯云 - Android & iOS & WebGL
                    return $"{profile}/{platform}/{buildVersion}/version";
                }
                default:
                {
                    // 阿里云
                    return $"oss://hotfix-napoo-0/{profile}/{platform}/{buildVersion}/version";
                }
            }
        }
        
        private static string GetRemoteForceVersionPath(BuildCdnType type, string profile, BuildTarget target)
        {
            var platform = target.ToString();
            
            // @ 添加cdn
            switch (type)
            {
                case BuildCdnType.OfficialWechat:
                case BuildCdnType.OfficialFeiFan:
                {
                    // 腾讯云 - Android & iOS & WebGL
                    return $"{profile}/{platform}";
                }
                default:
                {
                    // 阿里云
                    return $"oss://hotfix-napoo-0/{profile}/{platform}";
                }
            }
        }

        #endregion

        private static string GetWebUploadFolderPath(string profile, string buildVersion, string platform)
        {
            return $"{ProjectPath}/ServerData/{profile}/{platform}/{buildVersion}";
        }

        private static string GetAndroidIosUploadFolderPath(string profile, string buildVersion, string bundleVersion, string platform)
        {
            return $"{ProjectPath}/ServerData/{profile}/{platform}/{buildVersion}/{bundleVersion}";
        }
     
        /// <summary>
        /// 写入云端版本号文件
        /// </summary>
        private static void WriteRemoteVersionFile(string bundleFolder, string newVersion)
        {
            // 新版本子文件夹存一份
            var destinationDir = $"{bundleFolder}/{newVersion}/version";
            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }
            
            File.WriteAllText($"{destinationDir}/Version.txt", newVersion);
            Debug.Log($"写入版本号到云端: {newVersion}");
        }

        /// <summary>
        /// 写入校正内容文件
        /// </summary>
        private static void WriteRemoteModifyRecord(string bundleFolder, string buildVersion, string newVersion, string content)
        {
            // 新版本子文件夹存一份
            var destinationDir = $"{bundleFolder}/{newVersion}/version";
            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            // local文件夹存一份
            var localDir = $"{bundleFolder}/local";
            if (!Directory.Exists(localDir))
            {
                Directory.CreateDirectory(localDir);
            }
            
            File.WriteAllText($"{localDir}/{buildVersion}.txt", content);
            File.WriteAllText($"{destinationDir}/{buildVersion}.txt", content);
        }

        /// <summary>
        /// 读取Bundle校正记录文件
        /// </summary>
        private static HashSet<string> ReadRemoteModifyRecord(string bundleFolder, string buildVersion)
        {
            var sourceFile = $"{bundleFolder}/local/{buildVersion}.txt";
            if (File.Exists(sourceFile))
            {
                var oldModifyRecord = File.ReadAllText(sourceFile).Split(';').Where(str => !string.IsNullOrEmpty(str));
                return new HashSet<string>(oldModifyRecord);
            }
            else
            {
                return new HashSet<string>();
            }
        }

        /// <summary>
        /// 写入热更日志
        /// </summary>
        private static void WriteHotFixLog(List<string> logContents, List<string> deltaContents, string profile, string buildVersion, string oldVersion, string newVersion)
        {
            // 输出修改记录
            var deltaContent = deltaContents.Count > 0 ? string.Join(";", deltaContents) : "无修改";
            var hotFixLog = string.Join("\n", logContents) ;
            var hotFixFolder = $"{c_HotFixLog}/{profile}/{buildVersion}";
            if (!Directory.Exists(hotFixFolder))
            {
                Directory.CreateDirectory(hotFixFolder);
            }
            
            File.WriteAllText($"{c_HotFixLog}/{profile}/{buildVersion}/{oldVersion}-{newVersion}.txt", $"{deltaContent}\n=\n{hotFixLog}");
        }
        
        /// <summary>
        /// 比对出哪里有校正内容
        /// </summary>
        private static void CheckBundleModify(AddressablesPlayerBuildResult result, Dictionary<string, string> bundleHashMap, 
            HashSet<string> modifyRecords, string bundleFolder, out List<string> hotFixLog, out List<string> deltaContents)
        {
            hotFixLog = new List<string>();
            deltaContents = new List<string>();
            
            var bundlePaths = result.FileRegistry.GetFilePaths().Where(x => x.EndsWith(".bundle"));
            var changeSize = 0f;
            foreach (var bundlePath in bundlePaths)
            {
                // 获取bundle名字
                var bundleFile = Path.GetFileNameWithoutExtension(bundlePath);
                // 解析bundle内容
                var splitIndex = bundleFile.LastIndexOf('_');
                var bundleName = bundleFile.Substring(0, splitIndex);
                var newBundleHash = bundleFile.Substring(splitIndex + 1, bundleFile.Length - splitIndex - 1);
                // 新的完整bundleName
                var newFullBundleName = $"{bundleName}_{newBundleHash}";
                // 查验现存的记录
                if (bundleHashMap.TryGetValue(bundleName, out var oldBundleHash))
                {
                    if(oldBundleHash == newBundleHash)
                    {
                        // 没变化
                    }
                    else
                    {
                        // 修改了Bundle
                        modifyRecords.Add(bundleName);
                        var logContent = $"修改了bundle：{newFullBundleName}，删除了旧的{oldBundleHash}";
                        Debug.LogError(logContent);
                        hotFixLog.Add(logContent);
                        deltaContents.Add(newFullBundleName);
                        // 更新bundle的hash
                        bundleHashMap[bundleName] = newBundleHash;
                        // 删掉旧的bundle
                        var oldBundlePath = $"{bundleFolder}/{bundleName}_{oldBundleHash}.bundle";
                        File.Delete(oldBundlePath);
                        // 统计新bundle的大小
                        changeSize += new FileInfo(bundlePath).Length;
                    }
                }
                else
                {
                    // 新增Bundle
                    modifyRecords.Add(bundleName);
                    // 更新bundle的hash
                    bundleHashMap[bundleName] = newBundleHash;
                    var logContent = $"新增了bundle：{newFullBundleName}";
                    Debug.LogError(logContent);
                    hotFixLog.Add(logContent);
                    deltaContents.Add(newFullBundleName);
                    // 统计新bundle的大小
                    changeSize += new FileInfo(bundlePath).Length;
                }
            }
            
            // 打印出热更大小
			var log = $"本次热更涉及的大小：{changeSize / (1024 * 1024)}MB";
			hotFixLog.Add(log);
            Debug.LogError(log);
        }
        
        /// <summary>
        /// 激活选中的profile
        /// </summary>
        public static bool ActivateProfile(string profile)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings)
            {
                Debug.LogError("Addressable Asset Settings not found.");
                return false;
            }
            
            var profileId = settings.profileSettings.GetProfileId(profile);
            if (string.IsNullOrEmpty(profileId))
            {
                Debug.LogError($"无效Profile名字：{profile}");
                return false;
            }
            
            // 设置当前激活的Profile
            settings.activeProfileId = profileId;
            return true;
        }
    }
}