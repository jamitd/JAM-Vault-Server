using System.Globalization;
using System.Text;
using System.Text.Json;
using Bit.Core.Utilities;

namespace Bit.LicenseSigner;

public static class Program
{
    private const string _passwordVariable = "JAM_LICENSE_PASSWORD";

    private const string _usage = $"""
        Creates and signs JAM Vault licenses. Run this on a trusted computer, never on a server.

          create-certificate --out <folder>
              Makes {LicensingCertificate.PrivateFileName} (private, keep safe) and {LicensingCertificate.PublicFileName} (public, goes on the server).

          sign-organization --certificate <licensing.pfx> --installation-id <id> --name <organization>
                            --email <billing email> --seats <number> --days <number> --out <license.json>
              Makes a license file to upload in the web vault.

        The certificate password is asked for, or read from {_passwordVariable}.
        """;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            switch (args.FirstOrDefault())
            {
                case "create-certificate":
                    CreateCertificate(ParseOptions(args));
                    return 0;
                case "sign-organization":
                    await SignOrganizationAsync(ParseOptions(args));
                    return 0;
                default:
                    Console.WriteLine(_usage);
                    return 1;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or IOException
            or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    private static void CreateCertificate(Dictionary<string, string> options)
    {
        var folder = Required(options, "out");
        LicensingCertificate.Create(folder, ReadPassword(confirm: true));

        Console.WriteLine($"Created {Path.Combine(folder, LicensingCertificate.PrivateFileName)}");
        Console.WriteLine("  Private. Back it up with its password. Never put it on a server or in GitHub.");
        Console.WriteLine($"Created {Path.Combine(folder, LicensingCertificate.PublicFileName)}");
        Console.WriteLine("  Public. Copy it to bwdata/core/ on the server.");
    }

    private static async Task SignOrganizationAsync(Dictionary<string, string> options)
    {
        var request = new OrganizationLicenseRequest(
            Guid.Parse(Required(options, "installation-id")),
            Required(options, "name"),
            Required(options, "email"),
            int.Parse(Required(options, "seats"), CultureInfo.InvariantCulture),
            int.Parse(Required(options, "days"), CultureInfo.InvariantCulture));
        var certificatePath = Required(options, "certificate");
        var outputPath = Required(options, "out");

        using var certificate = LicensingCertificate.Load(certificatePath, ReadPassword(confirm: false));
        var license = await OrganizationLicenseSigner.SignAsync(request, certificate);

        await File.WriteAllTextAsync(outputPath, JsonSerializer.Serialize(license, JsonHelpers.Indented));
        Console.WriteLine($"Created {outputPath}, valid until {license.Expires:yyyy-MM-dd}.");
    }

    internal static Dictionary<string, string> ParseOptions(string[] args)
    {
        var options = new Dictionary<string, string>();
        for (var i = 1; i < args.Length; i += 2)
        {
            if (!args[i].StartsWith("--") || i + 1 >= args.Length)
            {
                throw new ArgumentException($"Expected an option and a value at '{args[i]}'.");
            }

            options[args[i][2..]] = args[i + 1];
        }

        return options;
    }

    private static string Required(Dictionary<string, string> options, string name) =>
        options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"--{name} is required.");

    private static string ReadPassword(bool confirm)
    {
        var password = Environment.GetEnvironmentVariable(_passwordVariable);
        if (!string.IsNullOrEmpty(password))
        {
            return password;
        }

        password = Prompt("Certificate password: ");
        if (confirm && Prompt("Repeat the password: ") != password)
        {
            throw new ArgumentException("The passwords do not match.");
        }

        return password;
    }

    private static string Prompt(string text)
    {
        Console.Write(text);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var password = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                password.Length = Math.Max(0, password.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }
    }
}
