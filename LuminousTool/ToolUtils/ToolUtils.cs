using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BestHTTP;
using LuminousTool.Build;
using OfficeOpenXml;
using UnityEditor;
using UnityEditor.AddressableAssets;
using Debug = UnityEngine.Debug;

namespace LuminousTool
{
    public partial class ToolUtils
    {
        /// <summary>
        /// 在指定文件夹根据后缀复制文件（非深度遍历）
        /// </summary>
        public static void CopyFile(string sourceDir, string destDir, string suffix)
        {
            if (!Directory.Exists(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            var files = Directory.GetFiles(sourceDir);
            foreach (var file in files)
            {
                if (!string.IsNullOrEmpty(suffix) && !file.EndsWith(suffix))
                {
                    continue;
                }
                
                var fileName = Path.GetFileName(file);
                var destFile = Path.Combine(destDir, fileName);
                File.Copy(file, destFile, true);
            }
        }

        public static void CopyFile(string sourcePath, string destPath)
        {
            if (File.Exists(sourcePath))
            {
                File.Copy(sourcePath, destPath, true);
            }
            else
            {
                Debug.LogError($"复制文件时，路径不存在:{sourcePath}");
            }
        }
        
        /// <summary>
        /// 深度复制文件夹
        /// </summary>
        public static void CopyDirectoryRecursively(string sourceDir, string destinationDir)
        {
            // 创建目标文件夹
            if (Directory.Exists(destinationDir))
            {
                Directory.Delete(destinationDir);
            }
            
            Directory.CreateDirectory(destinationDir);

            // 复制文件
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var fileName = Path.GetFileName(file);
                var destFile = Path.Combine(destinationDir, fileName);
                File.Copy(file, destFile, true);
            }

            // 递归复制子文件夹
            foreach (var directory in Directory.GetDirectories(sourceDir))
            {
                var dirName = Path.GetFileName(directory);
                var destDir = Path.Combine(destinationDir, dirName);
                CopyDirectoryRecursively(directory, destDir);
            }
        }

        /// <summary>
        /// 移动文件
        /// </summary>
        public static void MoveFile(string sourceDir, string destDir, string fileName)
        {
            File.Move($"{sourceDir}/{fileName}", $"{destDir}/{fileName}");
        }
        
        /// <summary>
        /// 移动文件
        /// </summary>
        public static void MoveFile(string sourceDir, string destDir, string sourceFileName, string destFileName)
        {
            File.Move($"{sourceDir}/{sourceFileName}", $"{destDir}/{destFileName}");
        }

        /// <summary>
        /// 获取文件名字
        /// </summary>
        public static string GetFileName(string searchDir, string searchPattern, SearchOption searchOption = SearchOption.TopDirectoryOnly)
        {
            if (!Directory.Exists(searchDir))
            {
                return string.Empty;
            }

            var files = Directory.GetFiles(searchDir, searchPattern, searchOption);
            return files.Length > 0 ? Path.GetFileName(files[0]) : string.Empty;
        }

        /// <summary>
        /// 纯净地复制文件夹
        /// </summary>
        public static void CopyDirectory(string sourceDir, string destinationDir)
        {
            if (Directory.Exists(destinationDir))
            {
                // 确保它是空的
                Directory.Delete(destinationDir, true);
            }
            
            // 创建目标文件夹
            Directory.CreateDirectory(destinationDir);

            // 复制文件
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var fileName = Path.GetFileName(file);
                var destFile = Path.Combine(destinationDir, fileName);
                File.Copy(file, destFile, true);
            }
        }
        
        /// <summary>
        /// 管理员权限执行命令
        /// </summary>
        public static void ExecuteCommandByAdmins(string command, string successLog, string errorLog)
        {
            if (string.IsNullOrEmpty(command))
            {
                Debug.LogError("非法空命令");
                return;
            }
            
            var process = new Process();
            process.StartInfo.FileName = "cmd.exe";
            process.StartInfo.Arguments = $"/c {command}";
            process.StartInfo.RedirectStandardOutput = false;
            process.StartInfo.RedirectStandardError = false;
            process.StartInfo.UseShellExecute = true;
            process.StartInfo.Verb = "runas";
            process.StartInfo.CreateNoWindow = true;

            try
            {
                process.Start();
                
                process.WaitForExit();

                if (!string.IsNullOrEmpty(successLog))
                {
                    Debug.Log(successLog);
                }
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                if (!string.IsNullOrEmpty(errorLog))
                {
                    Debug.LogError($"{errorLog}：{e.Message}");
                }
            }
            finally
            {
                process.Close();
            }
        }
        
        /// <summary>
        /// 执行命令
        /// </summary>
        public static void ExecuteCommandGetOutput(string command, out string output)
        {
            if (string.IsNullOrEmpty(command))
            {
                Debug.LogError("非法空命令");
                output = string.Empty;
                return;
            }
            
            // 创建一个进程
            var process = new Process();
            // process.StartInfo.FileName = windows ? "cmd.exe" : "/bin/bash";
            // process.StartInfo.Arguments = windows ? $"/c {command}" : "-c \"" + command + "\"";
            process.StartInfo.FileName = "cmd.exe";
            process.StartInfo.Arguments = $"/c {command} && exit";
            process.StartInfo.RedirectStandardOutput = true;
            process.StartInfo.RedirectStandardError = true;
            process.StartInfo.UseShellExecute = false;

            // 启动进程
            process.Start();

            // 获取输出
            output = process.StandardOutput.ReadToEnd();

            // 等待进程结束
            process.WaitForExit();
            
            // 释放资源
            process.Close();
        }
        
        /// <summary>
        /// 把脚本的正则表达式内容替换为新内容
        /// </summary>
        public static void RewriteScriptByPattern(string scriptName, string oldPattern, string newCode)
        {
            var scriptPath = AssetDatabase.FindAssets("t:Script").Select(AssetDatabase.GUIDToAssetPath).ToList().Find(x => x.Contains(scriptName));
            if (string.IsNullOrEmpty(scriptPath))
            {
                return;
            }
            
            // 读取文件内容
            var fileContent = File.ReadAllText(scriptPath);
            
            // 使用正则表达式匹配和替换旧代码
            if (Regex.IsMatch(fileContent, oldPattern))
            {
                // 进行替换
                fileContent = Regex.Replace(fileContent, oldPattern, newCode);

                // 写回文件
                File.WriteAllText(scriptPath, fileContent);

                // 刷新编辑器中的更改
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            
                Debug.Log("脚本已成功替换: " + scriptName);
            }
            else
            {
                Debug.LogError("没有找到匹配的代码: " + oldPattern);
            }
        }

        /// <summary>
        /// 把脚本的指定内容替换为新内容
        /// </summary>
        public static void RewriteScriptByContent(string scriptName, string oldCode, string newCode)
        {
            var scriptPath = AssetDatabase.FindAssets("t:Script").Select(AssetDatabase.GUIDToAssetPath).ToList().Find(x => x.Contains(scriptName));
            if (string.IsNullOrEmpty(scriptPath))
            {
                return;
            }
            
            // 读取文件内容
            var fileContent = File.ReadAllText(scriptPath);
            
            // 使用正则表达式匹配和替换旧代码
            if (fileContent.Contains(oldCode))
            {
                // 进行替换
                fileContent = fileContent.Replace(oldCode, newCode);

                // 写回文件
                File.WriteAllText(scriptPath, fileContent);

                // 刷新编辑器中的更改
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            
                Debug.Log("脚本已成功替换: " + scriptName);
            }
        }

        /// <summary>
        /// 发送请求
        /// </summary>
        public static void SendHttpRequest(string url, bool autoRetryOnFail, Action<HTTPResponse> onSuccess, Action<HTTPResponse> onFail)
        {
            var request = new HTTPRequest(new Uri(url), HTTPMethods.Get, (req, res) =>
            {
                if (res is { IsSuccess: true })
                {
                    onSuccess?.Invoke(res);
                }
                else
                {
                    onFail?.Invoke(res);
                    if (autoRetryOnFail)
                    {
                        SendHttpRequest(url, true, onSuccess, onFail);
                    }
                }
            });
            request.Send();
        }
        
        /// <summary>
        /// 请求头
        /// </summary>
        public static void SendHttpRequestByHead(string url, Action<string> onSuccess, Action<string, HTTPResponse> onFail)
        {
            var request = new HTTPRequest(new Uri(url), HTTPMethods.Head, (req, res) =>
            {
                if (res is { IsSuccess: true, StatusCode: 200 })
                {
                    onSuccess?.Invoke(url);
                }
                else
                {
                    onFail?.Invoke(url, res);
                }
            });
            request.DisableCache = true;
            request.Send();
        }

        /// <summary>
        /// 获取打包输出后缀
        /// </summary>
        public static string GetBuildOutputSuffix(BuildTool.BuildData data)
        {
            if (data.target == BuildTarget.Android)
            {
                return data.aab ? ".aab" : ".apk";
            }
            else
            {
                return "";
            }
        }

        /// <summary>
        /// 获取子版本号
        /// </summary>
        public static string GetSubVersion(string fullVersion)
        {
            return fullVersion.Substring(fullVersion.LastIndexOf('.') + 1);
        }
        
        /// <summary>
        /// 获取完整版本号
        /// </summary>
        public static string GetFullVersion(string bundleVersion, string subVersion)
        {
            return $"{bundleVersion.Substring(0, bundleVersion.LastIndexOf('.') + 1)}{subVersion}";
        }

        /// <summary>
        /// 净化string
        /// </summary>
        public static string ClearString(string text)
        {
            return text.Replace("\n", "").Replace("\r", "");
        }

        /// <summary>
        /// 通过标签获取Bundles
        /// </summary>
        public static HashSet<string> GetBundlesByLabel(string label)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var bundleNames = new HashSet<string>();

            foreach (var group in settings.groups)
            {
                foreach (var entry in group.entries)
                {
                    if (entry.labels.Contains(label) && !string.IsNullOrEmpty(entry.BundleFileId))
                    {
                        var bundleName = Path.GetFileNameWithoutExtension(entry.BundleFileId);
                        bundleNames.Add(bundleName);
                    }
                }
            }

            return bundleNames;
        }

        /// <summary>
        /// 查找工程里面的资源文件
        /// </summary>
        public static List<string> GetObjectPaths(string filter)
        {
            return AssetDatabase.FindAssets(filter).Select(AssetDatabase.GUIDToAssetPath).ToList();
        }
        
        /// <summary>
        /// 读取ExcelSheet
        /// </summary>
        public static ExcelWorksheet ReadExcelWorksheet(string excelPath, int sheetIndex)
        {
            if (!File.Exists(excelPath))
            {
                Debug.LogError($"没找到规则文件：{excelPath}");
                return null;
            }

            var package = new ExcelPackage(new FileInfo(excelPath));
            return package.Workbook.Worksheets.ElementAt(sheetIndex);
        }
        
        public static void OutputFirstBattleExcel(string content)
        {
            // var content = File.ReadAllText(txtPath);
            var keys = content.Split('\n');

            // key - guid
            var entryMap = new Dictionary<string, string>();
            // 遍历所有的Addressable资源组
            foreach (var entry in AddressableAssetSettingsDefaultObject.Settings.groups.SelectMany(group => group.entries))
            {
                if (entryMap.ContainsKey(entry.address))
                {
                    Debug.LogError($"重复的EntryKey：{entry.address}");
                }
                else
                {
                    entryMap[entry.address] = entry.guid;
                }
            }
            
            var excelPath = "Assets/Editor/ABIM/FirstBattle.xlsx";
            if (!File.Exists(excelPath))
            {
                using var package = new ExcelPackage();
                var worksheet = package.Workbook.Worksheets.Add("Sheet1");
                // 固定抬头- 行，列
                worksheet.Cells[1, 1].Value = "编号";
                worksheet.Cells[1, 2].Value = "资源Key";
                worksheet.Cells[1, 3].Value = "资源路径\nUnity目录路径";

                worksheet.Cells[2, 1].Value = "ID";
                worksheet.Cells[2, 2].Value = "RulesAssetsName";
                worksheet.Cells[2, 3].Value = "Path";
                
                var fi = new FileInfo(excelPath);
                package.SaveAs(fi);
            }

            var row = 3;
            var index = 1;
            
            using (var package = new ExcelPackage(new FileInfo(excelPath)))
            {
                // 获取第一个工作表
                var worksheet = package.Workbook.Worksheets.ToList()[0];
                
                // 清空内容
                var lastRow = worksheet.Dimension.End.Row;
                for (var i = 3; i <= lastRow; i++)
                {
                    worksheet.Cells[i, 1, i, worksheet.Dimension.End.Column].Clear();
                }
                
                foreach (var key in keys)
                {
                    worksheet.Cells[row, 1].Value = index;
                    worksheet.Cells[row, 2].Value = key;
                    worksheet.Cells[row, 3].Value = entryMap.TryGetValue(key, out var guid) ? AssetDatabase.GUIDToAssetPath(guid) : "guid查找失败";
                
                    row++;
                    index++;
                }

                // 保存并覆盖原文件
                package.Save();
            }
            
            AssetDatabase.Refresh();
        }
    }
}
