using ExShrinkSidebar.Script.Model;
using System;
using System.IO;

namespace ExShrinkSidebar.Script.Utils
{
    public static class ResHelper
    {
        /// <summary>
        /// 程序根目录
        /// </summary>
        public static readonly string BaseDir =
            AppDomain.CurrentDomain.BaseDirectory;

        private const string ButtonIconFolderPrefix = "Asset/Resource/ButtonIcons";

        /// <summary>
        /// 获取资源绝对路径
        /// </summary>
        /// <param name="relativePath">相对路径（输入统一使用 "/" 分隔）</param>
        /// <param name="prefix">路径前缀（可选），例如 "Asset/Resource/Icons"</param>
        public static string GetPath(string relativePath, string prefix = null)
        {
            if (!string.IsNullOrWhiteSpace(prefix))
            {
                prefix = prefix.Replace('\\', '/').Trim('/'); //// 如果有前缀，将其与相对路径拼接 统一斜杠并去除两端空白
                relativePath = $"{prefix}/{relativePath}";
            }

            if (string.IsNullOrWhiteSpace(relativePath))
                return BaseDir;

            relativePath = relativePath.Replace('\\', '/'); //统一斜杠
            var parts = relativePath.Split(
                '/',
                StringSplitOptions.RemoveEmptyEntries);
            var path = Path.Combine(parts);
            return Path.Combine(BaseDir, path);
        }


        /// <summary>
        /// 获取扩展配置类型图标路径
        /// </summary>
        public static string GetExConfigTypeIconPath(ButtonConfig cfg)
        {
            if (!string.IsNullOrEmpty(cfg.icon))
                return GetPath(cfg.icon);

            return GetExConfigTypeIconPath(cfg.configType);
        }

        /// <summary>按动作类型获取内置图标，忽略节点自定义图标，资源缺失时使用默认图标。</summary>
        public static string GetExConfigTypeIconPath(ExConfigType type)
        {
            if (ButtonConfigDefine.TypeIconMap.TryGetValue(type, out string iconFileName))
            {
                string path = GetPath(iconFileName, ButtonIconFolderPrefix);
                if (File.Exists(path))
                    return path;
            }

            return GetPath("default.ico", ButtonIconFolderPrefix);
        }

        /// <summary>
        /// 按钮配置路径
        /// </summary>
        public static string GetButtonConfigPath() {
#if DEBUG
            if (UiAcceptance.Active) return UiAcceptance.ConfigPath;
#endif
            // 优先使用进程的 APPDATA，允许以独立环境启动发布产物而不读写另一个实例的配置。
            string? roamingAppData = Environment.GetEnvironmentVariable("APPDATA");
            if (string.IsNullOrWhiteSpace(roamingAppData) || !Path.IsPathFullyQualified(roamingAppData))
                roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(roamingAppData, "ExShrinkBar", "Config", "config.json");
        }

        public static string GetButtonConfigPathOld() => GetPath("Asset/Resource/Config/config.json");

    }
}
