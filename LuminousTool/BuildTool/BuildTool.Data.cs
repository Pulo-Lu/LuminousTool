using AOT.Settings;
using UnityEditor;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        public struct BuildData
        {
            public readonly BuildTarget target;
            public readonly EnvironmentType environment;
            public readonly PlatformType platform;
            public readonly BuildCdnType cdnType;
            public readonly string profile;
            public readonly string productIcon;
            public readonly string splashLogo;
            public readonly string packageName;
            public readonly string productName;
            public readonly string versionName;
            public readonly int versionCode;
            public readonly bool exportProject;
            public readonly bool aab;
            public readonly bool log;
            public readonly bool openGm;
            public readonly bool openGuide;
            public readonly bool disableHotFix;
            public readonly bool enableObfuz;
            public readonly int junkCodeCount;

            public BuildData(BuildCdnType cdnType, BuildTarget target, EnvironmentType environment, PlatformType platform,
                string profile, string productIcon, string splashLogo,
                string packageName, string productName, string versionName,
                int versionCode,
                bool exportProject, bool aab, bool log, bool openGm, bool openGuide, bool disableHotFix, bool enableObfuz, int junkCodeCount)
            {
                this.target = target;
                this.environment = environment;
                this.platform = platform;
                this.profile = profile;
                this.productIcon = productIcon;
                this.splashLogo = splashLogo;
                this.packageName = packageName;
                this.productName = productName;
                this.versionName = versionName;
                this.versionCode = versionCode;
                this.exportProject = exportProject;
                this.aab = aab;
                this.log = log;
                this.openGm = openGm;
                this.openGuide = openGuide;
                this.cdnType = cdnType;
                this.disableHotFix = disableHotFix;
                this.enableObfuz = enableObfuz;
                this.junkCodeCount = junkCodeCount;
            }
        }
    }
}