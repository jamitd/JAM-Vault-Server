using Bit.Setup;
using NSubstitute;

namespace Setup.Test;

/// <summary>
/// Checks the files that decide which services a JAM Vault server contacts.
/// </summary>
public sealed class GeneratedFilesTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly Context _context;

    public GeneratedFilesTests()
    {
        var app = Substitute.For<Application>();
        app.RootDirectory.Returns(_dir.FullName);
        _context = new Context { App = app, Quiet = true, Parameters = new Dictionary<string, string>() };
        _context.Config.Url = "https://vault.example.com";
        _context.Install.InstallationId = Guid.NewGuid();
        _context.Install.InstallationKey = "key";
    }

    public void Dispose() => _dir.Delete(true);

    [Fact]
    public void Install_DoesNotPointAtBitwardenServices()
    {
        new EnvironmentFileBuilder(_context).BuildForInstaller();
        new NginxConfigBuilder(_context).BuildForInstaller();
        _context.SaveConfiguration();

        foreach (var file in _dir.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            var content = File.ReadAllText(file.FullName);
            Assert.DoesNotContain("bitwarden.com", content);
            Assert.DoesNotContain("bitwarden.eu", content);
        }
        Assert.Equal("REPLACE", ReadOverride("globalSettings__pushRelayBaseUri"));
    }

    [Fact]
    public void Update_PushOff_RemovesExistingRelay()
    {
        new EnvironmentFileBuilder(_context).BuildForInstaller();
        SetOverride("globalSettings__pushRelayBaseUri", "https://push.bitwarden.com");

        new EnvironmentFileBuilder(_context).BuildForUpdater();

        Assert.Equal("REPLACE", ReadOverride("globalSettings__pushRelayBaseUri"));
    }

    [Fact]
    public void Update_PushOn_KeepsConfiguredRelay()
    {
        new EnvironmentFileBuilder(_context).BuildForInstaller();
        SetOverride("globalSettings__pushRelayBaseUri", "https://push.example.com");
        _context.Config.PushNotifications = true;

        new EnvironmentFileBuilder(_context).BuildForUpdater();

        Assert.Equal("https://push.example.com", ReadOverride("globalSettings__pushRelayBaseUri"));
    }

    [Fact]
    public void Update_LicensingCertificateAdded_ConfiguresItAndKeepsOtherSettings()
    {
        new EnvironmentFileBuilder(_context).BuildForInstaller();
        Assert.Equal("REPLACE", ReadOverride("globalSettings__licenseCertificatePath"));
        var installationId = ReadOverride("globalSettings__installation__id");
        SetOverride("globalSettings__identityServer__licenseKey", "duende-key");
        _dir.CreateSubdirectory("core");
        File.WriteAllText(Path.Combine(_dir.FullName, "core", "licensing.cer"), "certificate");

        new EnvironmentFileBuilder(_context).BuildForUpdater();

        Assert.Equal("/etc/bitwarden/core/licensing.cer", ReadOverride("globalSettings__licenseCertificatePath"));
        Assert.Equal("duende-key", ReadOverride("globalSettings__identityServer__licenseKey"));
        Assert.Equal(installationId, ReadOverride("globalSettings__installation__id"));
    }

    private string OverridePath => Path.Combine(_dir.FullName, "env", "global.override.env");

    private string? ReadOverride(string key) => Helpers.GetValueFromEnvFile(_context.App, "global", key);

    private void SetOverride(string key, string value) =>
        File.WriteAllLines(OverridePath, File.ReadAllLines(OverridePath)
            .Select(line => line.StartsWith($"{key}=") ? $"{key}={value}" : line));
}
