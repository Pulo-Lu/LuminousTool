using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildWindow : EditorWindow, IHasCustomMenu
    {
        [MenuItem("Tools/打包工具")]
        public static void ShowWindow()
        {
            var window = GetWindow<BuildWindow>("BuildTool");
            window.position = new Rect(Screen.currentResolution.width * 0.5f, Screen.currentResolution.height * 0.5f, 800, 900);
            window.minSize = new Vector2(800, 900);
            window.maxSize = new Vector2(800, 900);
        }

        // 本地存储的key
        private const string c_BuildPageKey = "Ls_BuildPage";
        private const string c_BuildCdnKey = "Ls_BuildCdn";
        private const string c_BuildTargetKey = "Ls_BuildTarget";
        private const string c_BuildEnvironmentKey = "Ls_BuildEnvironment";
        private const string c_BuildPlatformKey = "Ls_BuildPlatform";
        
        private const string c_WechatAppId = "Ls_WechatAppId";
        
        // 版本相关
        // 包名
        private const string c_PackageNameKey = "PackageName";
        // 产品名
        private const string c_ProductNameKey = "ProductName";
        // 产品图标
        private const string c_ProductIconKey = "ProductIcon";
        // 开屏logo
        private const string c_SplashLogoKey = "SplashLogo";
        // 版本名
        private const string c_BuildVersionNameKey = "BuildVersionName";
        
        private readonly Dictionary<BuildPageType, string> m_PageNameMap = new()
        {
            // { BuildPageType.FullBuildFeiFanAbroad, "菲凡包(海外)" },
            { BuildPageType.FullBuildFeiFanHkTw, "菲凡包" },
            { BuildPageType.FullBuildWechat, "微信包" },
            { BuildPageType.FullBuildTanYou, "贪游包(国内)" },
            { BuildPageType.HotFix, "热更" },
            { BuildPageType.ForceUpdate, "强更" },
        };
        
        private BuildPageType m_PageType;           // 页签index
        private BuildCdnType m_CdnProfile;          // cdnProfile枚举
        
        private void Awake()
        {
            AwakeForCommon();
            AwakeForFullBuild();
            AwakeForHotFix();
        }

        private void AwakeForCommon()
        {
            m_PageType = (BuildPageType)PlayerPrefs.GetInt(c_BuildPageKey);
            m_CdnProfile = (BuildCdnType)PlayerPrefs.GetInt($"{c_BuildCdnKey}_{m_PageType}");
            m_PageCount = System.Enum.GetNames(typeof(BuildPageType)).Length;
        }

        private void SetCdnProfile(BuildCdnType type)
        {
            if (m_CdnProfile == type)
            {
                return;
            }
            
            m_CdnProfile = type;
            PlayerPrefs.SetInt($"{c_BuildCdnKey}_{m_PageType}", (int)m_CdnProfile);
            // 清空远程版本号
            m_BuildMap.Clear();
            m_ForceVersions.Clear(); 
            m_PreviewVersions.Clear();
        }

        private void SetBuildTarget(BuildTargetType type)
        {
            if (m_BuildTarget == type)
            {
                return;
            }

            m_BuildTarget = type;
            PlayerPrefs.SetInt(c_BuildTargetKey, (int)m_BuildTarget);
            // 清空远程版本号
            m_BuildMap.Clear();
            m_ForceVersions.Clear(); 
            m_PreviewVersions.Clear();
        }

        public void AddItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(new GUIContent("WebLink"), false, BuildTool.WebLink);
            menu.AddItem(new GUIContent("RevertWebLink"), false, BuildTool.RevertWebLink);
        }
    }
}