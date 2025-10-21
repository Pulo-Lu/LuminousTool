using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        private static readonly List<string> ReimportPaths = new List<string>
        {
            "Assets/AddressableBundle",
            "Assets/AddressableData",
            "Assets/Font",
            "Assets/Profile",
            "Assets/Scene",
            "Assets/AddressableScripts",
            "Assets/Sprites",
            "Assets/AnimationClip",
            "Assets/AnimatorController",
            "Assets/Images",
            "Assets/Materials",
            "Assets/Models",
            "Packages/com.unity.render-pipelines.universal",
            "Assets/Shaders"
        };

        [MenuItem("Tools/重整资源组/云端")]
        public static void RebuildGroupsRemote()
        {
            if (!EditorUtility.DisplayDialog("重整资源组", "确定重整资源组吗？", "确认", "取消"))
            {
                return;
            }

            // 重整资源组
            ProcessRebuildAsGroup();
            // 提交到svn
            var commitCommand = $"cd /d {ProjectPath} && svn commit Assets/AddressableAssetsData -m \"重整资源组-{DateTime.Now}\"";
            ToolUtils.ExecuteCommandByAdmins(commitCommand, "重整资源组上传成功", "重整资源组上传失败");
        }
        
        [MenuItem("Tools/重整资源组/本地")]
        public static void RebuildGroupsLocal()
        {
            if (!EditorUtility.DisplayDialog("重整资源组", "确定重整资源组吗？", "确认", "取消"))
            {
                return;
            }

            // 重整资源组
            ProcessRebuildAsGroup();
        }

        private static void ProcessRebuildAsGroup()
        {
            // 重导入设置
            RebuildSettingsList();
            // 重导入分组
            ReimportGroups();
            // 分组重排序
            ResortGroups();
            // 检查bundle去重
            // IsolateDuplication();
            // 分组重设置
            ResetBundleSchema();
            // 排除MissingFile
            CheckBundleMissingFile();
            // 排除MissingReference
            CheckBundleMissingReference();
            Debug.Log("重整资源组结束");
        }

        private static void RebuildSettingsList()
        {
            var settingList = AssetDatabase.FindAssets($"t:{nameof(AddressableImportSettingsList)}");
            if (settingList.Length <= 0)
            {
                return;
            }
            
            var listGuid = settingList[0];
            var settingsList = AssetDatabase.LoadAssetAtPath<AddressableImportSettingsList>(AssetDatabase.GUIDToAssetPath(listGuid));
                
            var importSettingsGuidList = AssetDatabase.FindAssets($"t:{nameof(AddressableImportSettings)}");
            settingsList.SettingList = importSettingsGuidList.Select((guid) => AssetDatabase.LoadAssetAtPath<AddressableImportSettings>(AssetDatabase.GUIDToAssetPath(guid))).ToList();
                
            AssetDatabase.SaveAssets();
        }

        private static void ReimportGroups()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings)
            {
                Debug.LogError("Addressable Asset Settings not found.");
                return;
            }

            // 获取所有Addressable Groups
            var groups = new List<AddressableAssetGroup>(settings.groups);
            // 删除所有Groups
            groups.ForEach(group =>
            {
                // 清理组中的所有资源
                var entries = group.entries.ToList();
                foreach (var entry in entries)
                {
                    group.RemoveAssetEntry(entry);
                }
            });
            // 保存更改
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        
            Debug.Log("All Addressable Groups have been deleted.");
        
            // 循环遍历每个路径，并重新导入相应的资产
            foreach (var assetPath in ReimportPaths)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ImportRecursive);
            }
        }

        private static void ResortGroups()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings)
            {
                Debug.LogError("Addressable Asset Settings not found.");
                return;
            }
            
            // 根据Group Name排序
            var sortedGroups = settings.groups.OrderBy(group => group.Name).ToList();
            
            // 清除原有的groups并重新添加排序后的groups
            settings.groups.Clear();
            foreach (var group in sortedGroups)
            {
                settings.groups.Add(group);
            }
            
            // 保存更改
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            // 如果已打开了窗口，强制刷新
            var window = EditorWindow.GetWindow(typeof(EditorWindow), false, "Addressables Groups");
            if (window)
            {
                window.Repaint();
            }
        }

        // private static void IsolateDuplication()
        // {
        //     var settings = AddressableAssetSettingsDefaultObject.Settings;
        //     if (!settings)
        //     {
        //         Debug.LogError("Addressable Asset Settings not found.");
        //         return;
        //     }
        //     
        //     // 纠正重复引用资源
        //     // var rule = new CheckBundleDupeDependencies();
        //     // var results = rule.RefreshAnalysis(settings);
        //     // CheckDupeResult(results, settings);
        //     
        //     // 保存更改
        //     EditorUtility.SetDirty(settings);
        //     AssetDatabase.SaveAssets();
        //     
        //     // 保底再检查一次
        //     // results = rule.RefreshAnalysis(settings);
        //     // if (results.Count != 1 && results[0].severity != MessageType.None)
        //     // {
        //     //     CheckDupeResult(results, settings);
        //     //     
        //     //     // 保存更改
        //     //     EditorUtility.SetDirty(settings);
        //     //     AssetDatabase.SaveAssets();
        //     // }
        // }

        private static void ResetBundleSchema()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings)
            {
                Debug.LogError("Addressable Asset Settings not found.");
                return;
            }
            
            settings.groups.ForEach(group =>
            {
                var schema = group.GetSchema<BundledAssetGroupSchema>();
                if (!schema)
                {
                    return;
                }
                
                if (group.name.Contains("_byS"))
                {
                    schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
                }
                else if(group.name.Contains("_byL"))
                {
                    schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogetherByLabel;
                }
                else
                {
                    schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
                }
            });
            
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/检查工具/排查AB的MissingFile")]
        public static void CheckBundleMissingFile()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings)
            {
                Debug.LogError("Addressable Asset Settings not found.");
                return;
            }

            var removeList = new List<AddressableAssetEntry>();
            settings.groups.ForEach(group =>
            {
                var list = group.entries.ToList();
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    var entry = list[i];
                    if (string.IsNullOrEmpty(entry.AssetPath))
                    {
                        removeList.Add(entry);
                        Debug.LogError($"MissingFile：{group.name}/{entry.address}");
                    }
                }

                removeList.ForEach(x => group.RemoveAssetEntry(x));
                removeList.Clear();
            });

            AssetDatabase.Refresh();
        }
        
        [MenuItem("Tools/检查工具/排查AB的MissingReference")]
        public static void CheckBundleMissingReference()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings)
            {
                Debug.LogError("Addressable Asset Settings not found.");
                return;
            }

            for (var i = settings.groups.Count - 1; i >= 0; i--)
            {
                var group = settings.groups[i];
                if (!group)
                {
                    settings.groups.RemoveAt(i);
                    Debug.LogError($"MissingReference Modified");
                }
            }

            AssetDatabase.Refresh();
        }

        public static void BuildAsGroups()
        {
            ProcessRebuildAsGroup();
        }

        // private static void CheckDupeResult(List<AnalyzeRule.AnalyzeResult> results, AddressableAssetSettings settings)
        // {
        //     foreach (var result in results)
        //     {
        //         var original = result.resultName;
        //         var path = original.Substring(original.LastIndexOf(':') + 1);
        //         var group = TryGetGroup(path, settings);
        //         if (!group)
        //         {
        //             continue;
        //         }
        //
        //         var guid = AssetDatabase.AssetPathToGUID(path);
        //         settings.CreateOrMoveEntry(guid, group);
        //     }
        // }
        //
        // private static AddressableAssetGroup TryGetGroup(string path, AddressableAssetSettings settings)
        // {
        //     var extension = Path.GetExtension(path);
        //     if (!SuffixMap.TryGetValue(extension, out var groupName))
        //     {
        //         return null;
        //     }
        //     
        //     var group = settings.FindGroup(groupName);
        //     if (!group)
        //     {
        //         var template = settings.GetGroupTemplateObject(0) as AddressableAssetGroupTemplate;
        //         group = settings.CreateGroup(groupName, false, false, false, template ? template.SchemaObjects : null);
        //         
        //         if (!template)
        //         {
        //             Debug.LogError($"{groupName}组未能装配对应的模板");
        //         }
        //         
        //         if (group)
        //         {
        //             var schema = group.GetSchema<BundledAssetGroupSchema>();
        //             if (schema)
        //             {
        //                 schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
        //             }
        //         }
        //     }
        //
        //     return group;
        // }
    }
}