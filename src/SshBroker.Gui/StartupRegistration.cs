using System.IO;
using Microsoft.Win32;
using SshBroker.Core;

namespace SshBroker.Gui;

internal sealed class StartupRegistration(string executablePath, string pipe, string dataDirectory,
    string registryPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
{
    internal const string DefaultPipe = "SshBrokerReconnect";
    internal static readonly string DefaultDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SshBroker", "reconnect-preview", "workspace");
    private const string ValueName = "SshBroker";

    internal string CommandLine
    {
        get
        {
            PipeRpcServer.ValidateName(pipe);
            string command = $"{QuotePath(executablePath)} --start-in-tray";
            // Leave defaults implicit to keep the Windows Run command short.
            if (pipe != DefaultPipe) command += $" --pipe {pipe}";
            string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory));
            if (!directory.Equals(DefaultDirectory, StringComparison.OrdinalIgnoreCase))
                command += $" --data-directory {QuotePath(directory)}";
            return command;
        }
    }

    private static string QuotePath(string path)
    {
        path = Path.GetFullPath(path);
        if (path.Contains('"')) throw new ArgumentException("自启动路径不能包含引号");
        // Double the trailing backslash of a drive root before the closing quote.
        return "\"" + path + (path.EndsWith('\\') ? "\\" : "") + "\"";
    }

    internal bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(registryPath);
            return string.Equals(key?.GetValue(ValueName) as string, CommandLine, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            string command = CommandLine;
            if (command.Length > 260) throw new IOException("自启动命令超过 260 个字符，请缩短程序或工作区路径。");
            using var key = Registry.CurrentUser.CreateSubKey(registryPath, true);
            key.SetValue(ValueName, command, RegistryValueKind.String);
        }
        else
        {
            using var key = Registry.CurrentUser.OpenSubKey(registryPath, true);
            key?.DeleteValue(ValueName, false);
        }
    }
}
