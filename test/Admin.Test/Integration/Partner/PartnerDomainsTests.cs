using System.Net;
using System.Text.RegularExpressions;
using Admin.Test.Integration.Factories;
using Bit.Core.Platform.AdminActivity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Admin.Test.Integration.Partner;

public class PartnerDomainsTests(AdminApplicationFactory factory) : IClassFixture<AdminApplicationFactory>
{
    [Fact]
    public async Task Confirm_TrustsTheDomainAndRecordsWhoDidIt()
    {
        var business = await factory.CreateBusinessWaitingForDomainAsync("Baker <b>& Sons", "baker.example");
        var client = await factory.SignInAdminAsync();

        var page = await GetPageAsync(client, $"/portal-domains/{business.ExternalId}");
        Assert.Contains("baker.example", page);
        Assert.Contains("owner@baker.example", page);
        Assert.Contains(business.ExternalId, await GetPageAsync(client, "/portal-domains"));
        // The portal chooses the name, so it must not be able to change the page.
        Assert.DoesNotContain("<b>", page);

        var response = await client.PostAsync(GetConfirmPath(page), CreateForm(page));

        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, content);
        Assert.Contains("No domain is waiting", content);
        var (trusted, singleOrganization, confirmedBy) = await factory.GetDomainStateAsync(business);
        Assert.True(trusted);
        Assert.True(singleOrganization);
        Assert.Equal([AdminApplicationFactory.AdminEmail], confirmedBy);
        var activity = Assert.Single(await factory.Services.GetRequiredService<IAdminActivityRepository>()
            .GetManyAsync(business.OrganizationId, 0, 10));
        Assert.Equal(AdminActivityType.DomainConfirmed, activity.Type);
    }

    [Fact]
    public async Task Confirm_NotSignedInOrForged_ChangesNothing()
    {
        var business = await factory.CreateBusinessWaitingForDomainAsync("Butcher", "butcher.example");
        var client = await factory.SignInAdminAsync();
        var page = await GetPageAsync(client, $"/portal-domains/{business.ExternalId}");

        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var anonymousPage = await anonymous.GetAsync($"/portal-domains/{business.ExternalId}");
        var anonymousConfirm = await anonymous.PostAsync(GetConfirmPath(page), CreateForm(page));
        var forged = await client.PostAsync(GetConfirmPath(page), new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.Redirect, anonymousPage.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, anonymousConfirm.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        var (trusted, singleOrganization, confirmedBy) = await factory.GetDomainStateAsync(business);
        Assert.False(trusted);
        Assert.False(singleOrganization);
        Assert.Empty(confirmedBy);
    }

    private static async Task<string> GetPageAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, content);
        return content;
    }

    private static string GetConfirmPath(string page) =>
        Regex.Match(page, "action=\"(?<path>/portal-domains/[^\"]+/confirm)\"").Groups["path"].Value;

    private static FormUrlEncodedContent CreateForm(string page) => new(new Dictionary<string, string>
    {
        ["__RequestVerificationToken"] = AdminApplicationFactory.ExtractAntiforgeryToken(page),
    });
}
