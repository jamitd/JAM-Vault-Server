// FIXME: Update this file to be null safe and then delete the line below
#nullable disable

using System.Globalization;
using Bit.Migrator;

namespace Bit.Setup;

public class Application
{
    public virtual string RootDirectory => "/bitwarden";
    public virtual bool ReadQuestion(string prompt) => Helpers.ReadQuestion(prompt);
    public virtual string ReadInput(string prompt) => Helpers.ReadInput(prompt);
}

public class Program
{
    private static Context _context;

    public static void Main(string[] args)
    {
        MainCore(args, new Application());
    }

    // internal for testing
    internal static void MainCore(string[] args, Application application)
    {
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");

        _context = new Context
        {
            App = application,
            Args = args
        };

        ParseParameters();

        if (_context.Parameters.TryGetValue("q", out var q))
        {
            _context.Quiet = q == "true" || q == "1";
        }
        if (_context.Parameters.TryGetValue("os", out var os))
        {
            _context.HostOS = os;
        }
        if (_context.Parameters.TryGetValue("corev", out var coreVersion))
        {
            _context.CoreVersion = coreVersion;
        }
        if (_context.Parameters.TryGetValue("webv", out var webVersion))
        {
            _context.WebVersion = webVersion;
        }
        if (_context.Parameters.TryGetValue("keyconnectorv", out var keyConnectorVersion))
        {
            _context.KeyConnectorVersion = keyConnectorVersion;
        }
        if (_context.Parameters.TryGetValue("stub", out var stub))
        {
            _context.Stub = stub == "true" || stub == "1";
        }

        Helpers.WriteLine(_context);

        if (_context.Parameters.ContainsKey("install"))
        {
            Install();
        }
        else if (_context.Parameters.ContainsKey("update"))
        {
            Update(application);
        }
        else if (_context.Parameters.ContainsKey("printenv"))
        {
            PrintEnvironment();
        }
        else
        {
            Helpers.WriteLine(_context, "No top-level command detected. Exiting...");
        }
    }

    private static void Install()
    {
        if (_context.Parameters.TryGetValue("letsencrypt", out var sslManagedLetsEncrypt))
        {
            _context.Config.SslManagedLetsEncrypt =
                sslManagedLetsEncrypt.ToLowerInvariant() == "y";
        }
        if (_context.Parameters.TryGetValue("domain", out var domain))
        {
            _context.Install.Domain = domain.ToLowerInvariant();
            if (Uri.CheckHostName(_context.Install.Domain) != UriHostNameType.Dns)
            {
                Helpers.WriteError("Domain is invalid. A valid domain name is required (e.g. vault.example.com).");
                return;
            }
        }
        if (_context.Parameters.TryGetValue("dbname", out var database))
        {
            _context.Install.Database = database;
        }

        if (_context.Stub)
        {
            _context.Install.InstallationId = Guid.Empty;
            _context.Install.InstallationKey = "SECRET_INSTALLATION_KEY";
        }
        else if (!PrepareInstallation())
        {
            return;
        }

        var certBuilder = new CertBuilder(_context);
        certBuilder.BuildForInstall();

        // Set the URL
        _context.Config.Url = string.Format("http{0}://{1}",
            _context.Config.Ssl ? "s" : string.Empty, _context.Install.Domain);

        var nginxBuilder = new NginxConfigBuilder(_context);
        nginxBuilder.BuildForInstaller();

        var environmentFileBuilder = new EnvironmentFileBuilder(_context);
        environmentFileBuilder.BuildForInstaller();

        var appIdBuilder = new AppIdBuilder(_context);
        appIdBuilder.Build();

        var dockerComposeBuilder = new DockerComposeBuilder(_context);
        dockerComposeBuilder.BuildForInstaller();

        _context.SaveConfiguration();

        Console.WriteLine("\nInstallation complete");

        Console.WriteLine("\nIf you need to make additional configuration changes, you can modify\n" +
            "the settings in `{0}` and then run:\n{1}",
            _context.HostOS == "win" ? ".\\bwdata\\config.yml" : "./bwdata/config.yml",
            "`./jam-vault.sh rebuild`");

        Console.WriteLine("\nNext steps, run:");
        Console.WriteLine("`./jam-vault.sh start`");
        Console.WriteLine(string.Empty);
    }

    private static void Update(Application application)
    {
        // Rebuilds identity.pfx when it holds more than one certificate or uses RC2-40 encryption,
        // which OpenSSL 3 can only read with the legacy provider. We read with -legacy and export
        // without it so the file is rewritten with AES-256. The existing key and certificate are preserved.
        _context.Install.IdentityCertPassword = Helpers.GetValueFromEnvFile(_context.App, "global", "globalSettings__identityServer__certificatePassword");
        var certOutput = Helpers.Exec(
            "openssl",
            [
                "pkcs12",
                "-nokeys",
                "-info",
                "-legacy",
                "-in",
                $"{application.RootDirectory}/identity/identity.pfx",
                "-passin",
                $"pass:{_context.Install.IdentityCertPassword}",
            ],
            returnStdout: true,
            returnStderr: true);

        var certCount = certOutput
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Count(line => line.Contains("-----BEGIN CERTIFICATE-----"));

        // openssl reports the encryption algorithm on stderr, so we check it for the legacy marker.
        var isLegacyEncrypted = certOutput.Contains("pbeWithSHA1");

        if (certCount > 1 || isLegacyEncrypted)
        {
            // Extract key from identity.pfx
            Helpers.Exec(
                "openssl",
                [
                    "pkcs12",
                    "-in",
                    $"{application.RootDirectory}/identity/identity.pfx",
                    "-legacy",
                    "-nocerts",
                    "-nodes",
                    "-out",
                    "identity.key",
                    "-passin",
                    $"pass:{_context.Install.IdentityCertPassword}",
                ],
                returnStdout: false,
                returnStderr: false);

            // Extract certificate from identity.pfx
            Helpers.Exec(
                "openssl",
                [
                    "pkcs12",
                    "-in",
                    $"{application.RootDirectory}/identity/identity.pfx",
                    "-legacy",
                    "-clcerts",
                    "-nokeys",
                    "-out",
                    "identity.crt",
                    "-passin",
                    $"pass:{_context.Install.IdentityCertPassword}",
                ],
                returnStdout: false,
                returnStderr: false);

            // Create new PKCS12 bag with certificate and key
            Helpers.Exec(
                "openssl",
                [
                    "pkcs12",
                    "-export",
                    "-out",
                    $"{application.RootDirectory}/identity/identity.pfx",
                    "-inkey",
                    "identity.key",
                    "-in",
                    $"identity.crt",
                    "-passout",
                    $"pass:{_context.Install.IdentityCertPassword}"
                ],
                returnStdout: false,
                returnStderr: false);
        }

        if (_context.Parameters.ContainsKey("db"))
        {
            PrepareAndMigrateDatabase();
        }
        else
        {
            RebuildConfigs();
        }
    }

    private static void PrintEnvironment()
    {
        _context.LoadConfiguration();
        if (!_context.PrintToScreen())
        {
            return;
        }
        Console.WriteLine("\nJAM Vault is up and running!");
        Console.WriteLine("===================================================");
        Console.WriteLine("\nvisit {0}", _context.Config.Url);
        Console.Write("to update, run `./jam-vault.sh build` and then `./jam-vault.sh update`");
        Console.WriteLine("\n");
    }

    private static void PrepareAndMigrateDatabase()
    {
        var vaultConnectionString = Helpers.GetValueFromEnvFile(_context.App, "global",
            "globalSettings__sqlServer__connectionString");

        // setup runs outside the app host, so read the setting from the env file
        var timeoutValue = Helpers.GetValueFromEnvFile(_context.App, "global",
            "globalSettings__sqlServer__migrationExecutionTimeoutSeconds");

        int? executionTimeoutSeconds = null;
        if (!string.IsNullOrWhiteSpace(timeoutValue))
        {
            if (int.TryParse(timeoutValue, out var parsedTimeout))
            {
                executionTimeoutSeconds = parsedTimeout;
                Helpers.WriteLine(_context, "Using a migration execution timeout of {0} seconds.", parsedTimeout);
            }
            else
            {
                Helpers.WriteLine(_context, "Ignoring migration execution timeout '{0}', which is not a whole " +
                    "number of seconds. Using the default.", timeoutValue);
            }
        }

        var migrator = new DbMigrator(vaultConnectionString, executionTimeoutSeconds: executionTimeoutSeconds);

        var enableLogging = false;

        // execute all general migration scripts (will detect those not yet applied)
        migrator.MigrateMsSqlDatabaseWithRetries(enableLogging);

        // execute explicit transition migration scripts, per EDD
        migrator.MigrateMsSqlDatabaseWithRetries(enableLogging, true, MigratorConstants.TransitionMigrationsFolderName);
    }

    /// <summary>
    /// Gives this installation its own ID and key. Both are created here, so nothing is sent to an outside service.
    /// An existing ID can be supplied to rebuild an installation whose organization licenses are tied to it.
    /// </summary>
    private static bool PrepareInstallation()
    {
        var installationId = Guid.NewGuid();
        if (_context.Parameters.TryGetValue("install-id", out var suppliedId) &&
            (!Guid.TryParse(suppliedId.Trim(), out installationId) || installationId == Guid.Empty))
        {
            Helpers.WriteError("Invalid installation id.");
            return false;
        }

        _context.Install.InstallationId = installationId;
        _context.Install.InstallationKey = _context.Parameters.TryGetValue("install-key", out var suppliedKey)
            ? suppliedKey
            : Helpers.SecureRandomString(32);

        return true;
    }

    private static void RebuildConfigs()
    {
        _context.LoadConfiguration();

        var environmentFileBuilder = new EnvironmentFileBuilder(_context);
        environmentFileBuilder.BuildForUpdater();

        var certBuilder = new CertBuilder(_context);
        certBuilder.BuildForUpdater();

        var nginxBuilder = new NginxConfigBuilder(_context);
        nginxBuilder.BuildForUpdater();

        var appIdBuilder = new AppIdBuilder(_context);
        appIdBuilder.Build();

        var dockerComposeBuilder = new DockerComposeBuilder(_context);
        dockerComposeBuilder.BuildForUpdater();

        _context.SaveConfiguration();
        Console.WriteLine(string.Empty);
    }

    private static void ParseParameters()
    {
        _context.Parameters = new Dictionary<string, string>();
        for (var i = 0; i < _context.Args.Length; i = i + 2)
        {
            if (!_context.Args[i].StartsWith("-"))
            {
                continue;
            }

            _context.Parameters.Add(_context.Args[i].Substring(1), _context.Args[i + 1]);
        }
    }
}
