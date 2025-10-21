using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LuminousTool.Build
{
    public partial class BuildTool
    {
        public static bool ProcessBuild(BuildData data, string outputFileName)
        {
            // 设置输出路径
            var outputDirectory = data.exportProject ? $"{c_TempOutputPath}/{data.profile}/{Platform}" : $"{c_RealOutputPath}/{data.profile}/{Platform}";
            if (!Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            var outputPath = Path.Combine(outputDirectory, outputFileName);
            // 获取当前项目的场景列表
            var scenes = EditorBuildSettings.scenes.Select(x => x.path).ToArray();
            // 防止被Wx劫持
            if (data.target is not BuildTarget.WebGL)
            {
                EditorUserBuildSettings.il2CppCodeGeneration = Il2CppCodeGeneration.OptimizeSpeed;
            }
            
            // 打包设置
            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = data.target,
                options = BuildOptions.None | BuildOptions.CleanBuildCache
            };
            // 执行打包
            var report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            // 打包结果
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Build completed successfully for {data.target.ToString()}!");
                return true;
            }
            else
            {
                Debug.LogError("Build Failed Or Cancel!");
                return false;
            }
        }
    }
}
