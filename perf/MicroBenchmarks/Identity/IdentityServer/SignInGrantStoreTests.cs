using BenchmarkDotNet.Attributes;
using Bit.Identity.IdentityServer.SignIn;
using Bit.Infrastructure.Dapper.Auth.Repositories;
using Microsoft.AspNetCore.DataProtection;

namespace Bit.MicroBenchmarks.Identity.IdentityServer;

[MemoryDiagnoser]
public class SignInGrantStoreTests
{
    private const string Sql = nameof(Sql);
    private const string Cosmos = nameof(Cosmos);
    private const string ConnectionString = "YOUR CONNECTION STRING HERE";

    private static readonly SignInGrant _grant = new(
        SignInGrantTypes.RefreshToken,
        SignInGrantStore.CreateHandle(),
        "web",
        "97f31e32-6e44-407f-b8ba-b04c00f51b41",
        null,
        DateTime.UtcNow,
        DateTime.UtcNow.AddHours(1),
        new string('a', 2_000));

    private SignInGrantStore _grantStore = null!;

    [Params(Sql, Cosmos)]
    public string StoreType { get; set; } = null!;

    [GlobalSetup]
    public void Setup() => _grantStore = new SignInGrantStore(
        StoreType == Sql
            ? new GrantRepository(ConnectionString, ConnectionString)
            : new Bit.Core.Auth.Repositories.Cosmos.GrantRepository(ConnectionString),
        new EphemeralDataProtectionProvider(),
        TimeProvider.System);

    [Benchmark]
    public Task SaveAsync() => _grantStore.SaveAsync(_grant);
}
