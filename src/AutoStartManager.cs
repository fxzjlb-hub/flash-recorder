using System;
using System.Reflection;
using Microsoft.Win32;

namespace FlashRecorder
{
    /// <summary>当前用户的 Windows 启动项；不写入系统级配置，也不请求管理员权限。</summary>
    internal static class AutoStartManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "FlashRecorder";
        private const string StartArgument = " --minimized";

        /// <summary>与资源管理器中的启动命令保持一致：带引号的可执行文件路径 + --minimized。</summary>
        public static string BuildCommand()
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(exe)) exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            return "\"" + exe + "\"" + StartArgument;
        }

        /// <summary>仅当当前程序路径的启动项存在时返回 true；移动程序后旧路径不会显示为已启用。</summary>
        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    string actual = key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    return !string.IsNullOrEmpty(actual) && string.Equals(actual.Trim(), BuildCommand(), StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("读取开机自启动设置失败", ex);
                return false;
            }
        }

        /// <summary>返回是否成功写入或删除本程序名下的启动值；不触碰其他程序的启动项。</summary>
        public static bool TrySetEnabled(bool enabled, out string error)
        {
            error = "";
            try
            {
                if (enabled)
                {
                    string command = BuildCommand();
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true) ?? Registry.CurrentUser.CreateSubKey(RunKeyPath))
                    {
                        if (key == null) throw new InvalidOperationException("当前用户启动项不可写。");
                        key.SetValue(ValueName, command, RegistryValueKind.String);
                    }
                    AppLog.Write("Autostart enabled: " + command);
                }
                else
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                    {
                        if (key != null && key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) != null)
                        {
                            key.DeleteValue(ValueName, false);
                        }
                    }
                    AppLog.Write("Autostart disabled.");
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                AppLog.Error(enabled ? "启用开机自启动失败" : "关闭开机自启动失败", ex);
                return false;
            }
        }
    }
}
