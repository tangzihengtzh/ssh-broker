using Microsoft.Win32;
using SshBroker.Core;
using SshBroker.Gui;
using Xunit;

namespace SshBroker.Tests;

public class StartupTests
{
    private const string Exe = @"C:\工具 目录\SshBroker.exe";
    private const string DirectoryPath = @"D:\项目 文件\工作区";

    [Fact]
    public void DefaultCommandOnlyNeedsTheTrayFlag()
    {
        var startup = new StartupRegistration(Exe, StartupRegistration.DefaultPipe, StartupRegistration.DefaultDirectory);
        Assert.Equal($"\"{Exe}\" --start-in-tray", startup.CommandLine);
    }

    [Fact]
    public void CustomWorkspaceQuotesPathsAndEscapesDriveRoots()
    {
        var startup = new StartupRegistration(Exe, "Test.1", DirectoryPath + "\\");
        Assert.Equal($"\"{Exe}\" --start-in-tray --pipe Test.1 --data-directory \"{DirectoryPath}\"", startup.CommandLine);
        Assert.EndsWith("\"D:\\\\\"", new StartupRegistration(Exe, "Test.1", @"D:\").CommandLine);
    }

    [Fact]
    public void TrayFlagIsGuiOnlyAndCannotBeRepeated()
    {
        var options = CommandParser.ParseOptions(["--pipe", "Test.1", "--start-in-tray", "--data-directory", DirectoryPath], "start-in-tray");
        Assert.Equal("true", options["start-in-tray"]);
        Assert.Equal(DirectoryPath, options["data-directory"]);
        Assert.Equal("Test.1", options["pipe"]);
        Assert.Throws<BrokerException>(() => CommandParser.ParseOptions(["--start-in-tray", "--start-in-tray"], "start-in-tray"));
        Assert.Throws<BrokerException>(() => CommandParser.ParseOptions(["--start-in-tray"]));
    }

    [Fact]
    public void RegistrationIsOptInAndOnlyChangesTheSshBrokerValue()
    {
        string path = @"Software\SshBroker.Tests\Startup-" + Guid.NewGuid().ToString("N");
        var startup = new StartupRegistration(Exe, "Test.1", DirectoryPath, path);
        try
        {
            Assert.False(startup.IsEnabled);
            using var key = Registry.CurrentUser.CreateSubKey(path);
            key.SetValue("SerialBroker", "unchanged");
            startup.SetEnabled(true);
            Assert.Equal(startup.CommandLine, key.GetValue("SshBroker"));
            Assert.True(new StartupRegistration(Exe, "Test.1", DirectoryPath, path).IsEnabled);
            Assert.False(new StartupRegistration(Exe, "Test.2", DirectoryPath, path).IsEnabled);
            var tooLong = new StartupRegistration(Exe, "Test.2", DirectoryPath + new string('a', 240), path);
            Assert.Throws<IOException>(() => tooLong.SetEnabled(true));
            Assert.True(startup.IsEnabled);
            startup.SetEnabled(false);
            startup.SetEnabled(false);
            Assert.False(startup.IsEnabled);
            Assert.Null(key.GetValue("SshBroker"));
            Assert.Equal("unchanged", key.GetValue("SerialBroker"));
        }
        finally { Registry.CurrentUser.DeleteSubKey(path, false); }
    }
}
