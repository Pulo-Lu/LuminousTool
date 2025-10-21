using System.Collections.Generic;
using System.IO;
using System.Linq;
using BestHTTP;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildWindow
    {
        // 包体版本号 - (云端最新版本号，下个热更版本号)
        // BuildVersion - (NewestVersion, NextVersion)
        private readonly Dictionary<string, (string, string)> m_BuildMap = new();
        private string m_CheckingLogName;
        private struct CheckingState
        {
            public string profile;
            public string buildVersion;
            public string bundleVersion;
            public string url;          // 请求地址
            public int stateMark;       // 标记：0-待返回，1-已核查，-1-没找到
        }
        // 检查bundle列表的Scroll
        private Vector2 m_ScrollPos;
        // 检查bundle列表 - (bundleName, 状态数据)
        private readonly Dictionary<string, CheckingState> m_CheckingBundleMap = new();
        // HotFixKey
        private string m_HotFixKey;
        
        // bundleVersions
        private string m_CheckBundleVersionBuild;
        private List<string> m_BundleVersions = new();

        private Vector2 m_ScrollPosition;
        
        private void AwakeForHotFix()
        {
            m_BuildMap.Clear();
            m_ForceVersions.Clear(); 
            m_PreviewVersions.Clear();
            m_ForceUpdateInfo = null;
            
            m_ScrollPos = default;
            m_CheckingLogName = string.Empty;
            m_CheckingBundleMap.Clear();
            
            m_HotFixKey = string.Empty;
            m_ForceUpdateKey = string.Empty;
            
            m_BundleVersions.Clear();
            m_CheckBundleVersionBuild = string.Empty;

            m_ScrollPosition = Vector2.zero;
        }

        private void DrawHotFix(GUIStyle centerLabel)
        {
            DrawClientSettings(centerLabel);
            
            var profile = m_CdnProfile.ToString();
            var buildTarget = GetBuildTarget().ToString();

            using (new GUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("打包记录", GUILayout.Width(590));
                if (GUILayout.Button("获取"))
                {
                    StopCheckHotFixResult();
                    StopCheckHotFixVersion();
                    
                    BuildTool.GetBuildRecord(profile, buildTarget, out var buildVersions);
                    if (buildVersions == null)
                    {
                        EditorUtility.DisplayDialog("查询失败", $"{profile}-{buildTarget}未查询到打包记录", "确认");
                    }
                    else
                    {
                        foreach (var buildVersion in buildVersions)
                        {
                            m_BuildMap[buildVersion] = (string.Empty, string.Empty);
                            GetRemoteVersion(profile, buildTarget, buildVersion, (response)=>
                            {
                                var remoteVersion = response.DataAsText;
                                var nextVersion = remoteVersion;
                                // 经过svn来校正
                                BuildTool.GetSvnVersionCode(ref nextVersion);
                                m_BuildMap[buildVersion] = (remoteVersion, nextVersion);
                            }, OnRemoteVersionFail);
                        }
                    }
                }
            }

            if (m_BuildMap.Count > 0)
            {
                using (new GUILayout.HorizontalScope())
                {
                    m_HotFixKey = EditorGUILayout.PasswordField("热更密钥", m_HotFixKey);
                }
            }

            var buildKeys = m_BuildMap.Keys.ToList();
            foreach (var buildVersion in buildKeys)
            {
                var record = m_BuildMap[buildVersion];
                var newestVersion = record.Item1;
                var nextHotVersion = record.Item2;
                
                using (new GUILayout.HorizontalScope())
                {
                    var content = string.IsNullOrEmpty(newestVersion) ? "获取中" : $"{newestVersion}          热更至->";
                    EditorGUILayout.LabelField($"包体{buildVersion}-云端版本号{content}");
                    EditorGUI.indentLevel++;
                    EditorGUI.indentLevel--;
                    if (!string.IsNullOrEmpty(nextHotVersion))
                    {
                        using var check = new EditorGUI.ChangeCheckScope();
                        var newNextVersion = EditorGUILayout.TextField("", nextHotVersion, GUILayout.Width(140));
                        if (check.changed)
                        {
                            nextHotVersion = newNextVersion;
                            m_BuildMap[buildVersion] = (newestVersion, nextHotVersion);
                        }
                        
                        if (GUILayout.Button("热更此包体", GUILayout.Width(80)))
                        {
                            if (!EditorUtility.DisplayDialog("请求热更", $"确定要热更包体{buildVersion}-云端版本号{content}到{nextHotVersion}吗？", "确认", "取消")) 
                            {
                                return;
                            }

                            if (!string.Equals(m_HotFixKey, "dabaoji"))
                            {
                                EditorUtility.DisplayDialog("热更失败", "热更密钥错误，热更失败", "确认");
                                return;
                            }

                            ProcessHotFix(buildVersion, nextHotVersion, newestVersion, GetBuildTarget(), BuildTool.EnableObfuz);
                        }

                        var lastHotFixLogPath = GetLastHotFixLogPath(profile, buildVersion, out m_CheckingLogName);
                        var checkFullBundle = string.IsNullOrEmpty(lastHotFixLogPath);
                        var buttonName = checkFullBundle ? "核查全量bundle" : "核查上传结果";
                        var doubleCheckContent = checkFullBundle ? "确定要核查全量bundle上传结果吗？" : $"确定要核查{m_CheckingLogName}上传结果吗？";
                        if (GUILayout.Button(buttonName, GUILayout.Width(80)))
                        {
                            if (!EditorUtility.DisplayDialog("核查上传结果", doubleCheckContent, "确认", "取消")) 
                            {
                                return;
                            }

                            StopCheckHotFixVersion();

                            string[] modifyBundleNames;
                            string toVersion;
                            if (checkFullBundle)
                            {
                                var bundleFiles = Directory.GetFiles($"{BuildTool.ProjectPath}/ServerData/{profile}/{buildTarget}/{buildVersion}/{buildVersion}/bundles", "*.bundle");
                                modifyBundleNames = bundleFiles.Select(Path.GetFileNameWithoutExtension).ToArray();
                                toVersion = buildVersion;
                            }
                            else
                            {
                                var info = File.ReadAllText(lastHotFixLogPath).Split('=');
                                modifyBundleNames = info[0].Split(';');
                                toVersion = m_CheckingLogName.Split('-')[1];
                            }
                            
                            m_CheckingBundleMap.Clear();
                            foreach (var modifyBundleName in modifyBundleNames)
                            {
                                var bundleName = ToolUtils.ClearString(modifyBundleName);
                                if (string.Equals(bundleName, "无修改"))
                                {
                                    continue;
                                }
                                
                                var url = GetRemoteUrl(profile, buildTarget, buildVersion, toVersion, bundleName);
                                RequestRemote(url, OnRemoteBundleSuccess, OnRemoteBundleFail);
                                m_CheckingBundleMap[bundleName] = new CheckingState
                                {
                                    url = url,
                                    stateMark = 0,
                                    profile = profile,
                                    buildVersion = buildVersion,
                                    bundleVersion = toVersion,
                                };
                            }
                        }
                        
                        if (GUILayout.Button("核查版本记录", GUILayout.Width(80)))
                        {
                            StopCheckHotFixResult();
                            GetBundleVersions(profile, buildVersion, m_BuildTarget.ToString(), out m_BundleVersions);
                            if (m_BundleVersions.Count > 0)
                            {
                                m_CheckBundleVersionBuild = buildVersion;
                            }
                        }
                    }
                }
            }

            CheckHotFixResult(centerLabel);
            CheckHotFixVersion(centerLabel);
        }

        /// <summary>
        /// 核查版本记录
        /// </summary>
        private void CheckHotFixVersion(GUIStyle centerLabel)
        {
            if (m_BundleVersions.Count <= 0 || string.IsNullOrEmpty(m_CheckBundleVersionBuild))
            {
                return;
            }

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label($"核查包体{m_CheckBundleVersionBuild}的Bundle版本", centerLabel);
                if (GUILayout.Button("结束核查", GUILayout.Width(80)))
                {
                    StopCheckHotFixVersion();
                }
            }

            m_ScrollPosition = GUILayout.BeginScrollView(m_ScrollPosition);
            for (var index = 0; index < m_BundleVersions.Count; index++)
            {
                using (new GUILayout.HorizontalScope())
                {
                    var bundleVersion = m_BundleVersions[index];
                    GUILayout.Label($"{index}. Bundle版本：{bundleVersion}");
                    var currentCode = int.Parse(ToolUtils.GetSubVersion(bundleVersion));
                    var remoteCode = int.Parse(ToolUtils.GetSubVersion(m_BuildMap[m_CheckBundleVersionBuild].Item1));
                    if (remoteCode > currentCode)
                    {
                        EditorGUI.BeginDisabledGroup(true);
                        GUILayout.Button("历史版本", GUILayout.Width(80));
                        EditorGUI.EndDisabledGroup();
                    }
                    else if(remoteCode == currentCode)
                    {
                        EditorGUI.BeginDisabledGroup(true);
                        GUI.contentColor = Color.green;
                        GUILayout.Button("当前版本", GUILayout.Width(80));
                        EditorGUI.EndDisabledGroup();
                        
                        GUI.contentColor = Color.white;
                    }
                    else
                    {
                        if (GUILayout.Button("推送此版本", GUILayout.Width(80)))
                        {
                            var buildVersion = m_CheckBundleVersionBuild;
                            
                            if (!EditorUtility.DisplayDialog("请求推送版本号", $"确定把包体{buildVersion}的远端版本号热更为{bundleVersion}吗？", "确认", "取消")) 
                            {
                                return;
                            }

                            var profile = m_CdnProfile.ToString();
                            var buildTarget = GetBuildTarget();
                            var platform = buildTarget.ToString();
                            
                            BuildTool.UploadVersion(profile, buildVersion, bundleVersion, buildTarget);
                            
                            var record = m_BuildMap[buildVersion];
                            GetRemoteVersion(profile, platform, buildVersion, (response)=>
                            {
                                record.Item1 = response.DataAsText;
                                m_BuildMap[buildVersion] = record;
                            }, OnRemoteVersionFail);
                        }
                    }
                }
            }
            GUILayout.EndScrollView();
        }

        /// <summary>
        /// 中止核查remote版本
        /// </summary>
        private void StopCheckHotFixVersion()
        {
            m_BundleVersions.Clear();
            m_CheckBundleVersionBuild = string.Empty;
        }

        /// <summary>
        /// 中止核查热更结果
        /// </summary>
        private void StopCheckHotFixResult()
        {
            m_CheckingBundleMap.Clear();
            m_CheckingLogName = string.Empty;
        }
        
        /// <summary>
        /// 中止核查强更结果
        /// </summary>
        private void StopCheckForceUpdateResult()
        {
            m_CheckingBundleMap.Clear();
            m_CheckingLogName = string.Empty;
        }

        /// <summary>
        /// 核查推送结果
        /// </summary>
        private void CheckHotFixResult(GUIStyle centerLabel)
        {
            if (m_CheckingBundleMap.Count <= 0)
            {
                return;
            }
            
            using (new GUILayout.HorizontalScope())
            {
                var totalCount = m_CheckingBundleMap.Count;
                var successCount = m_CheckingBundleMap.Count(kvp => kvp.Value.stateMark == 1);
                GUILayout.Label($"核查上传结果{m_CheckingLogName}({successCount}/{totalCount})", centerLabel);
                if (GUILayout.Button("结束核查", GUILayout.Width(80)))
                {
                    StopCheckHotFixResult();
                }
            }

            var index = 1;
                
            m_ScrollPos = GUILayout.BeginScrollView(m_ScrollPos);
            foreach (var checkingInfo in m_CheckingBundleMap)
            {
                var bundleName = checkingInfo.Key;
                var stateData = checkingInfo.Value;
                var stateMark = stateData.stateMark;
                var result = stateMark switch
                {
                    1 => "核查成功",
                    -1 => "核查失败，未找到资源",
                    _ => "等待远端结果"
                };

                var originalColor = GUI.contentColor;
                var color = stateMark switch
                {
                    1 => Color.green,
                    -1 => Color.red,
                    _ => originalColor
                };

                using (new GUILayout.HorizontalScope())
                {
                    GUI.contentColor = color;
                    GUILayout.Label($"{index}. Bundle名字：{bundleName}");
                    GUI.contentColor = originalColor;
                        
                    if (stateMark == -1)
                    {
                        GUI.backgroundColor = Color.red;
                        if (GUILayout.Button("再次核查", GUILayout.Width(80)))
                        {
                            RequestRemote(checkingInfo.Value.url, OnRemoteBundleSuccess, OnRemoteBundleFail);
                        }
                        if (GUILayout.Button("重新上传", GUILayout.Width(80)))
                        {
                            BuildTool.UploadOneBundle(bundleName, stateData.profile, stateData.buildVersion, stateData.bundleVersion, GetBuildTarget());
                        }
                        GUI.backgroundColor = Color.white;
                    }
                    else
                    {
                        if (stateMark == 1)
                        {
                            GUI.backgroundColor = Color.green;
                        }
                        GUILayout.Button($"{result}", GUILayout.Width(80));
                        GUI.backgroundColor = Color.white;
                    }
                }
                index++;
            }
            GUILayout.EndScrollView();
        }

        /// <summary>
        /// 启动热更流程
        /// </summary>
        private void ProcessHotFix(string buildVersion, string newestVersion, string oldVersion, BuildTarget target, bool enableObfuz)
        {
            var profile = m_CdnProfile.ToString();
            if (!BuildTool.ActivateProfile(profile))
            {
                return;
            }
            // 打包热更代码
            BuildTool.BuildHotScriptAsset(enableObfuz);
            // 增量热更，让代码随资源更出去
            if (target == BuildTarget.WebGL)
            {
                BuildTool.ProcessHotBuild_WebGL(profile, newestVersion, target);
            }
            else
            {
                BuildTool.ProcessHotBuild_Version(profile, buildVersion, newestVersion, oldVersion, target);
            }
        }

        /// <summary>
        /// 获取云端版本号失败时
        /// </summary>
        private void OnRemoteVersionFail(HTTPResponse response)
        {
            if (response == null)
            {
                Debug.LogError($"从云端获取版本号请求超时");
            }
            else
            {
                var url = response.CacheFileInfo.Uri.ToString();
                Debug.LogError($"无法从云端{url}获取版本号，Error：{response.StatusCode}");
            }
        }
        
        /// <summary>
        /// 获取云端强更信息失败时
        /// </summary>
        private void OnRemoteForceVersionFail(HTTPResponse response)
        {
            if (response == null)
            {
                Debug.LogError($"从云端获取强更信息请求超时");
            }
            else
            {
                var url = response.CacheFileInfo.Uri.ToString();
                Debug.LogError($"无法从云端{url}获取强更信息，Error：{response.StatusCode}");
            }
        }

        /// <summary>
        /// 获取热更记录
        /// </summary>
        private void GetBundleVersions(string profile, string buildVersion, string platform, out List<string> bundleVersions)
        {
            var buildPath = $"{BuildTool.ProjectPath}/ServerData/{profile}/{platform}/{buildVersion}";
            var directoryInfos = new DirectoryInfo(buildPath).GetDirectories();
            bundleVersions = directoryInfos.Select(info => info.Name).Where(folderName => !folderName.Contains("local")).ToList();
        }
        
        /// <summary>
        /// 获取热更Log路径
        /// </summary>
        private string GetLastHotFixLogPath(string profile, string buildVersion, out string fileName)
        {
            // 自行查找最新输出的文件夹名字
            var hotFixLogFolder = $"{BuildTool.c_HotFixLog}/{profile}/{buildVersion}";
            if (!Directory.Exists(hotFixLogFolder))
            {
                fileName = string.Empty;
                return string.Empty;
            }
            
            var files = new DirectoryInfo(hotFixLogFolder).GetFiles();
            // 根据最后修改时间排序并获取最新的文件夹
            var latest = files.OrderByDescending(d => d.LastWriteTime).FirstOrDefault();
            if (latest == null)
            {
                fileName = string.Empty;
                return string.Empty;
            }
            else
            {
                fileName = latest.Name.Substring(0, latest.Name.LastIndexOf('.'));
                return $"{hotFixLogFolder}/{latest.Name}";
            }
        }
        
        /// <summary>
        /// 获取云端bundle成功时
        /// </summary>
        private void OnRemoteBundleSuccess(string url)
        {
            var bundleName = url.Substring(url.LastIndexOf('/') + 1, url.LastIndexOf('.') - url.LastIndexOf('/') - 1);
            var checkingData = m_CheckingBundleMap[bundleName];
            checkingData.stateMark = 1;
            m_CheckingBundleMap[bundleName] = checkingData;
        }
        
        /// <summary>
        /// 获取云端bundle失败时
        /// </summary>
        private void OnRemoteBundleFail(string url, HTTPResponse response)
        {
            if (response == null)
            {
                Debug.LogError("从云端获取bundle请求超时");
            }
            else
            {
                var bundleName = url.Substring(url.LastIndexOf('/') + 1, url.LastIndexOf('.') - url.LastIndexOf('/') - 1);
                var checkingData = m_CheckingBundleMap[bundleName];
                checkingData.stateMark = -1;
                m_CheckingBundleMap[bundleName] = checkingData;
                
                Debug.LogError($"无法获取Bundle：{bundleName}，Message：{response.Message}，StateCode：{response.StatusCode} - {url}");
            }
        }
    }
}