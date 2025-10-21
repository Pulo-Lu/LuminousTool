using System;
using System.IO;
using HybridCLR.Editor.Commands;
using Obfuz.Settings;
using Obfuz4HybridCLR;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        /// <summary>
        /// 全量代码
        /// </summary>
        public static void BuildFullScriptAsset(bool enableObfuz)
        {
            if (enableObfuz)
            {
                // 生成混淆dll
                PrebuildCommandExt.GenerateAll();
            }
            else
            {
                // 生成正常dll
                PrebuildCommand.GenerateAll();
            }
            Debug.Log("全量代码生成完毕");
            // 复制AotDll到指定路径
            CopyAotDll(AotDllPath);
            // 复制HotDll到指定路径
            CopyHotDll(HotDllPath, enableObfuz);
            Debug.Log("复制全量dll到对应目录完毕");
            
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// 增量代码
        /// </summary>
        public static void BuildHotScriptAsset(bool enableObfuz)
        {
            if (enableObfuz)
            {
                // 生成混淆dll
                PrebuildCommandExt.CompileAndObfuscateDll();
            }
            else
            {
                // 生成正常dll
                CompileDllCommand.CompileDllActiveBuildTarget();
            }
            Debug.Log("生成增量热更代码完毕");
            // 复制HotDll到指定路径
            CopyHotDll(HotDllPath, enableObfuz);
            Debug.Log("复制增量dll到对应目录完毕");
        }
        
        /// <summary>
        /// 复制HotDll
        /// </summary>
        private static void CopyHotDll(string destinationFolder, bool enableObfuz)
        {
            var originPath = enableObfuz ? HotObfuzOriginPath : HotOriginPath;
            // 目标文件路径
            var filePath = Path.Combine(originPath, c_HotFixDllName);
            if (!File.Exists(filePath))
            {
                Debug.LogError($"未找到文件: {filePath}");
                return;
            }
            
            // 目标文件夹路径
            if (!Directory.Exists(destinationFolder))
            {
                Directory.CreateDirectory(destinationFolder);
            }
            
            // 目标文件路径
            var destinationFilePath = Path.Combine(destinationFolder, $"{c_HotFixDllName}.bytes");
            
            // 移动并重命名文件
            try
            {
                File.Copy(filePath, destinationFilePath, true);
                Debug.Log($"{c_HotFixDllName}文件移动成功");
            }
            catch (Exception ex)
            {
                Debug.LogError($"文件移动失败: {ex.Message}");
            }
            
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// 复制AotDll
        /// </summary>
        private static void CopyAotDll(string destinationFolder)
        {
            // 遍历所有的aotDll并且复制到指定文件夹
            foreach (var aotDll in AotList)
            {
                var dllName = aotDll.Replace(".dll", string.Empty);
                var originPath = ObfuzSettings.Instance.assemblySettings.GetObfuscationRelativeAssemblyNames().Contains(dllName) ? HotObfuzOriginPath : AotOriginPath;
                
                // 目标文件路径
                var filePath = Path.Combine(originPath, aotDll);
                if (!File.Exists(filePath))
                {
                    Debug.LogError($"未找到文件: {filePath}");
                    return;
                }

                // 目标文件夹路径
                if (!Directory.Exists(destinationFolder))
                {
                    Directory.CreateDirectory(destinationFolder);
                }

                // 目标文件路径
                var destinationFilePath = Path.Combine(destinationFolder, $"{aotDll}.bytes");
                // 移动并重命名文件
                try
                {
                    File.Copy(filePath, destinationFilePath, true);
                    Debug.Log($"{aotDll}文件移动成功");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"文件移动失败: {ex.Message}");
                }
            }
            
            AssetDatabase.Refresh();
        }
    }
}
