using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AOT.Log;
using BuiltIn;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildWindow
    {
        // forceVersions
        private List<string> m_ForceVersions = new();
        
        // previewVersions
        private List<string> m_PreviewVersions = new();
        
        private ForceUpdateInfo m_ForceUpdateInfo;
        
        // ForceUpdateKey
        private string m_ForceUpdateKey;
        
        private void DrawForceUpdate(GUIStyle centerLabel)
        {
            DrawClientSettings(centerLabel);

            var profile = m_CdnProfile.ToString();
            var buildTarget = GetBuildTarget().ToString();

            using (new GUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("强更记录", GUILayout.Width(590));
                if (GUILayout.Button("获取"))
                {
                    StopCheckForceUpdateResult();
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
                            GetRemoteVersion(profile, buildTarget, buildVersion, (response) =>
                            {
                                var remoteVersion = response.DataAsText;
                                var nextVersion = remoteVersion;
                                // 经过svn来校正
                                BuildTool.GetSvnVersionCode(ref nextVersion);
                                m_BuildMap[buildVersion] = (remoteVersion, nextVersion);
                            }, OnRemoteVersionFail);
                        }
                    }

                    GetRemoteForceVersion(profile, buildTarget, (response) =>
                    {
                        m_ForceVersions.Clear(); 
                        m_PreviewVersions.Clear();
                        
                        var versionInfoJson = response.DataAsText;
                        try
                        {
                            m_ForceUpdateInfo = JsonConvert.DeserializeObject<ForceUpdateInfo>(versionInfoJson);

                            if (m_ForceUpdateInfo == null)
                            {
                                m_ForceUpdateInfo = new ForceUpdateInfo();
                            }
                            
                            if (m_ForceUpdateInfo is { IsForce.Length: > 0 })
                            {
                                m_ForceVersions = m_ForceUpdateInfo.IsForce.ToList();
                            }

                            if (m_ForceUpdateInfo is { IsPreview.Length: > 0 })
                            {
                                m_PreviewVersions = m_ForceUpdateInfo.IsPreview.ToList();
                            }
                        }
                        catch (Exception e)
                        {
                            GameLog.LogError($"解析远程版本信息失败: {e.Message}\n内容: {versionInfoJson}");
                        }

                        BuildTool.WriteForceUpdateRecord(profile, buildTarget, m_ForceUpdateInfo);

                    }, (response)=>
                    {
                        m_ForceUpdateInfo ??= new ForceUpdateInfo();
                        BuildTool.WriteForceUpdateRecord(profile, buildTarget, m_ForceUpdateInfo);
                        OnRemoteForceVersionFail(response);
                    });
                }
            }

            if (m_BuildMap.Count > 0)
            {
                using (new GUILayout.VerticalScope())
                {
                    m_ForceUpdateKey = EditorGUILayout.PasswordField("强更密钥", m_ForceUpdateKey);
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
                    var content = string.IsNullOrEmpty(newestVersion) ? "获取中" : $"{newestVersion}";
                    EditorGUILayout.LabelField($"包体{buildVersion}-云端版本号{content}");
                    EditorGUI.indentLevel++;
                    EditorGUI.indentLevel--;

                    var isForce = m_ForceVersions.Contains(buildVersion);
                    EditorGUI.BeginDisabledGroup(isForce);
                    GUI.contentColor = isForce ? Color.green : Color.white;
                    if (GUILayout.Button("设为强更版本", GUILayout.Width(90)))
                    {
                        if (!EditorUtility.DisplayDialog("请求设为强更版本",
                                $"确定要把此包体{buildVersion}设为强更版本吗？", "确认", "取消"))
                        {
                            return;
                        }

                        if (!string.Equals(m_ForceUpdateKey, "dabaoji"))
                        {
                            EditorUtility.DisplayDialog("设为强更版本失败", "强更密钥错误，设为强更版本失败", "确认");
                            return;
                        }

                        ProcessForceUpdate(buildVersion, GetBuildTarget(), true, false);
                    }
                    EditorGUI.EndDisabledGroup();
                    
                    EditorGUI.BeginDisabledGroup(!isForce);
                    GUI.contentColor = !isForce ? Color.green : Color.white;
                    if (GUILayout.Button("取消强更版本", GUILayout.Width(90)))
                    {
                        if (!EditorUtility.DisplayDialog("请求取消强更",
                                $"确定要把此包体{buildVersion}取消强更版本吗？", "确认", "取消"))
                        {
                            return;
                        }

                        if (!string.Equals(m_ForceUpdateKey, "dabaoji"))
                        {
                            EditorUtility.DisplayDialog("取消强更版本失败", "强更密钥错误，取消强更版本失败", "确认");
                            return;
                        }

                        ProcessForceUpdate(buildVersion, GetBuildTarget(), true, true);
                    }
                    EditorGUI.EndDisabledGroup();
                    GUI.contentColor = Color.white;

                    var isPreview = m_PreviewVersions.Contains(buildVersion);
                    EditorGUI.BeginDisabledGroup(isPreview);
                    GUI.contentColor = isPreview ? Color.green : Color.white;
                    if (GUILayout.Button("设为审核版本", GUILayout.Width(90)))
                    {
                        if (!EditorUtility.DisplayDialog("请求设为审核版本",
                                $"确定要把此包体{buildVersion}设为审核版本吗？", "确认", "取消"))
                        {
                            return;
                        }

                        if (!string.Equals(m_ForceUpdateKey, "dabaoji"))
                        {
                            EditorUtility.DisplayDialog("设为审核版本失败", "强更密钥错误，设为审核版本失败", "确认");
                            return;
                        }

                        ProcessForceUpdate(buildVersion, GetBuildTarget(), false, false);
                    }
                    EditorGUI.EndDisabledGroup();
                    
                    EditorGUI.BeginDisabledGroup(!isPreview);
                    GUI.contentColor = !isPreview ? Color.green : Color.white;
                    if (GUILayout.Button("取消审核版本", GUILayout.Width(90)))
                    {
                        if (!EditorUtility.DisplayDialog("请求取消审核版本",
                                $"确定要把此包体{buildVersion}取消审核版本吗？", "确认", "取消"))
                        {
                            return;
                        }

                        if (!string.Equals(m_ForceUpdateKey, "dabaoji"))
                        {
                            EditorUtility.DisplayDialog("取消审核版本失败", "强更密钥错误，取消审核版本失败", "确认");
                            return;
                        }

                        ProcessForceUpdate(buildVersion, GetBuildTarget(), false, true);
                    }
                    EditorGUI.EndDisabledGroup();
                    GUI.contentColor = Color.white;
                }
            }

            {
                GUILayout.Space(20);
                if (GUILayout.Button("推送强更信息", GUILayout.Width(130)))
                {
                    if (!string.Equals(m_ForceUpdateKey, "dabaoji"))
                    {
                        EditorUtility.DisplayDialog("推送强更信息失败", "强更密钥错误，推送强更信息失败", "确认");
                        return;
                    }
                    
                    var profileFolder = $"{BuildTool.ProjectPath}/ServerData/{m_CdnProfile.ToString()}/{GetBuildTarget().ToString()}/";
                    if (!Directory.Exists(profileFolder))
                    {
                        Directory.CreateDirectory(profileFolder);
                    }
                    
                    var filePath = $"{profileFolder}/VersionInfo.json";
                    var localInfoStr = File.ReadAllText(filePath);
                    var localInfo = JsonConvert.DeserializeObject<ForceUpdateInfo>(localInfoStr);

                    m_ForceUpdateInfo.ForceUrl = localInfo != null ?localInfo.ForceUrl: string.Empty;
                    m_ForceUpdateInfo.PreviewAddress = localInfo != null ?localInfo.PreviewAddress: string.Empty;
                  
                    BuildTool.WriteForceUpdateRecord(profile, GetBuildTarget().ToString(), m_ForceUpdateInfo);
                    BuildTool.UploadForceVersion(profile, GetBuildTarget());
                }
                if (GUILayout.Button("打开强更文件目录", GUILayout.Width(130)))
                {
                    var tempOutputDir = $"{BuildTool.ProjectPath}/ServerData/{m_CdnProfile.ToString()}/{GetBuildTarget().ToString()}/";
                    if (!Directory.Exists(tempOutputDir))
                    {
                        Directory.CreateDirectory(tempOutputDir);
                    }

                    EditorUtility.RevealInFinder(tempOutputDir);
                }
            }
        }

        /// <summary>
        /// 设为强更版本
        /// </summary>
        /// <param name="buildVersion">包体版本</param>
        /// <param name="target">平台（安卓、IOS）</param>
        /// <param name="isForceUpdate">是否为强更，不是则为审核</param>
        /// <param name="cancel">是否为取消，不是则为设置</param>
        private void ProcessForceUpdate(string buildVersion, BuildTarget target,bool isForceUpdate, bool cancel)
        {
            var profile = m_CdnProfile.ToString();
            if (!BuildTool.ActivateProfile(profile))
            {
                return;
            }
            
            var profileFolder = $"{BuildTool.ProjectPath}/ServerData/{m_CdnProfile.ToString()}/{GetBuildTarget().ToString()}/";
            if (!Directory.Exists(profileFolder))
            {
                Directory.CreateDirectory(profileFolder);
            }
                    
            var filePath = $"{profileFolder}/VersionInfo.json";
            var localInfoStr = File.ReadAllText(filePath);
            var localInfo = JsonConvert.DeserializeObject<ForceUpdateInfo>(localInfoStr);

            m_ForceUpdateInfo.ForceUrl = localInfo != null ?localInfo.ForceUrl: string.Empty;
            m_ForceUpdateInfo.PreviewAddress = localInfo != null ?localInfo.PreviewAddress: string.Empty;

            if (isForceUpdate)
            {
                if (cancel)
                {
                    m_ForceVersions.Remove(buildVersion);
                }
                else
                {
                    if (!m_ForceVersions.Contains(buildVersion))
                    {
                        m_ForceVersions.Add(buildVersion);
                    }
                }
                m_ForceUpdateInfo.IsForce = m_ForceVersions.ToArray();
            }
            else
            {
                if (cancel)
                {
                    m_PreviewVersions.Remove(buildVersion);
                }
                else
                {
                    if (!m_PreviewVersions.Contains(buildVersion))
                    {
                        m_PreviewVersions.Add(buildVersion);
                    }
                }
                m_ForceUpdateInfo.IsPreview = m_PreviewVersions.ToArray();
            }
           
            BuildTool.WriteForceUpdateRecord(profile, target.ToString(), m_ForceUpdateInfo);
        }
    }
}