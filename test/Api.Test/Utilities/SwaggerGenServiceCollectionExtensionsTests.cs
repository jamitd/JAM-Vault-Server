using Bit.Api.Utilities;
using Bit.Core.Enums;
using Bit.Core.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Swashbuckle.AspNetCore.SwaggerGen;
using Xunit;

namespace Bit.Api.Test.Utilities;

public class SwaggerGenServiceCollectionExtensionsTests
{
    [Fact]
    public void AddSwaggerGen_ExcludesGovCloudRegionFromServers()
    {
        var options = BuildSwaggerGenOptions();
        Assert.DoesNotContain(options.SwaggerGeneratorOptions.SecuritySchemes.Keys, k => k == $"{CloudRegion.Gov}_server");
    }

    [Fact]
    public void AddSwaggerGen_ListsOnlyTheHostedServer()
    {
        var options = BuildSwaggerGenOptions();

        var server = Assert.Single(options.SwaggerGeneratorOptions.Servers);
        Assert.Equal("https://vault.jamitd.co.uk/api", server.Url);
        Assert.Contains($"{CloudRegion.US}_server", options.SwaggerGeneratorOptions.SecuritySchemes.Keys);
    }

    private static SwaggerGenOptions BuildSwaggerGenOptions()
    {
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.EnvironmentName.Returns("Production");

        var services = new ServiceCollection();
        services.AddSwaggerGen(new GlobalSettings(), environment);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<SwaggerGenOptions>>().Value;
    }
}
