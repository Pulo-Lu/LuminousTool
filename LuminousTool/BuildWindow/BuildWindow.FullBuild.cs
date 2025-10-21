using System.IO;
using System.Linq;
using AOT.Settings;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildWindow
    {
        private BuildTargetType m_BuildTarget;      // 构造目标平台
        private EnvironmentType m_EnvironmentType;  // 服务器环境
        private PlatformType m_PlatformType;        // 服务器平台
        private Vector3Int m_BuildVersionName;      // 版本名（大版本.迭代版本.版本号）
        private int m_SvnVersion;                   // svn版本
        private string m_PackageName;               // 包名
        private string m_ProductName;               // 产品名
        private string m_SplashLogoHash;            // Logo图的资源hash
        private string m_ProductIconHash;           // 产品图的资源hash
        
        private void AwakeForFullBuild()
        {
            m_BuildTarget = (BuildTargetType)PlayerPrefs.GetInt(c_BuildTargetKey);
            m_EnvironmentType = (EnvironmentType)PlayerPrefs.GetInt(c_BuildEnvironmentKey);
            m_PlatformType = (PlatformType)PlayerPrefs.GetInt(c_BuildPlatformKey);
            
            ReadSettingRecord();
        }

        private void ReadSettingRecord()
        {
            var versionNameStr = ReadRecord(c_BuildVersionNameKey);
            if (!string.IsNullOrEmpty(versionNameStr))
            {
                var versionNum = versionNameStr.Split('.').Select(int.Parse).ToArray();
                m_BuildVersionName = new Vector3Int(versionNum[0], versionNum[1], versionNum[2]);
            }

            m_SvnVersion = 0;
            m_PackageName = ReadRecord(c_PackageNameKey);
            m_ProductName = ReadRecord(c_ProductNameKey);
            m_SplashLogoHash = ReadRecord(c_SplashLogoKey);
            m_ProductIconHash = ReadRecord(c_ProductIconKey);
        }

        private void SaveDataBeforeBuild(out string buildVersionName, out string profile, out BuildTarget buildTarget)
        {
            // 防止漏更新
            if (BuildTool.GetSvnVersion(out var svnVersionStr))
            {
                m_SvnVersion = int.Parse(svnVersionStr);
            }
            
            buildVersionName = $"{m_BuildVersionName.x}.{m_BuildVersionName.y}.{m_BuildVersionName.z}.{m_SvnVersion}";
            
            profile = m_CdnProfile.ToString();
            SaveRecord(c_BuildVersionNameKey, buildVersionName);
            SaveRecord(c_PackageNameKey, m_PackageName);
            SaveRecord(c_ProductNameKey, m_ProductName);
            SaveRecord(c_SplashLogoKey, m_SplashLogoHash);
            SaveRecord(c_ProductIconKey, m_ProductIconHash);
            
            buildTarget = GetBuildTarget();
        }

        private string ReadRecord(string key)
        {
            return PlayerPrefs.GetString($"{key}_{m_PageType}_{m_BuildTarget}");
        }
        
        private void SaveRecord(string key, string content)
        {
            PlayerPrefs.SetString($"{key}_{m_PageType}_{m_BuildTarget}", content);
        }
        
        private string GetOutputFileName(string profile, string buildTarget)
        {
            // 自行查找最新输出的文件夹名字
            var tempOutputDir = $"{BuildTool.c_TempOutputPath}/{profile}/{buildTarget}";
            var folders = new DirectoryInfo(tempOutputDir).GetDirectories();
            // 根据最后修改时间排序并获取最新的文件夹
            var latest = folders.Where(x => !x.Name.Contains("DebugInformation")).OrderByDescending(d => d.LastWriteTime).FirstOrDefault();
            return latest?.Name;
        }
    }
}