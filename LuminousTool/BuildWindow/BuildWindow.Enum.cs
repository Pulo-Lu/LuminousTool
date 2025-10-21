namespace LuminousTool.Build
{
    /// <summary>
    /// 构造目标平台枚举
    /// </summary>
    public enum BuildTargetType
    {
        Android,
        iOS,
        WebGL,
    }
    
    /// <summary>
    /// Cdn枚举（跟Profile同名）
    /// </summary>
    public enum BuildCdnType
    {
        OfficialWechat,
        OfficialFeiFan,
        OfficialTanYou,
        TestNapoo,
        TestHuaXian,
        TestYongCheng,
    }
    
    public partial class BuildWindow
    {
        /// <summary>
        /// 页签枚举
        /// </summary>
        private enum BuildPageType
        {
            // FullBuildTest,
            // FullBuildFeiFanAbroad,
            FullBuildFeiFanHkTw,
            FullBuildWechat,
            FullBuildTanYou,
            HotFix,
            ForceUpdate,
        }
    }
}