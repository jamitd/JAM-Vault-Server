using System.Net;
using System.Text.RegularExpressions;
using Admin.Test.Integration.Factories;
using Bit.Core.Platform.AdminActivity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Admin.Test.Integration.Partner;

public class PartnerRequestsTests(AdminApplicationFactory factory) : IClassFixture<AdminApplicationFactory>
{
    private const string _path = "/portal-requests";

    [Fact]
    public async Task Approve_RecordsWhatWasApprovedByWhomAndWhy()
    {
        var business = await factory.CreateBusinessWaitingForApprovalAsync("Baker <b>& Sons");
        var client = await factory.SignInAdminAsync();

        var page = await client.GetStringAsync(_path);
        Assert.Contains("Close the business.", page);
        Assert.DoesNotContain("<b>", page);

        var withoutReason = await PostAsync(client, business.ExternalId, page, reason: "ok");
        Assert.Contains("Say how you checked with the business", withoutReason);
        Assert.Empty(await factory.GetManualApprovalsAsync(business));

        var approved = await PostAsync(client, business.ExternalId, page, reason: "Phoned Sam on the office number.");
        Assert.Contains($"Approved by {AdminApplicationFactory.AdminEmail}", approved);
        var activity = Assert.Single(await factory.Services.GetRequiredService<IAdminActivityRepository>()
            .GetManyAsync(business.OrganizationId, 0, 10));
        Assert.Equal(AdminActivityType.PortalRequestApproved, activity.Type);
        await PostAsync(client, business.ExternalId, page, reason: "Phoned Sam on the office number, again.");

        var approval = Assert.Single(await factory.GetManualApprovalsAsync(business));
        Assert.Equal(AdminApplicationFactory.AdminEmail, approval.ApprovedBy);
        Assert.Equal("Phoned Sam on the office number.", approval.Reason);
        Assert.StartsWith("Close the business.", approval.Description);
        Assert.Null(approval.ProcessedDate);
    }

    [Fact]
    public async Task Approve_NotSignedInOrForgedOrAnotherVersion_RecordsNothing()
    {
        var business = await factory.CreateBusinessWaitingForApprovalAsync("Butcher");
        var client = await factory.SignInAdminAsync();
        var page = await client.GetStringAsync(_path);
        var url = GetApprovePath(page, business.ExternalId);

        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync(_path)).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await anonymous.PostAsync(url, CreateForm(page, "version"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, new FormUrlEncodedContent([]))).StatusCode);

        var changed = await client.PostAsync(url, CreateForm(page, "another version"));
        Assert.Contains("This request has changed", await changed.Content.ReadAsStringAsync());
        Assert.Empty(await factory.GetManualApprovalsAsync(business));
    }

    private static async Task<string> PostAsync(HttpClient client, string businessId, string page, string reason)
    {
        var url = GetApprovePath(page, businessId);
        var version = Regex.Match(page[page.IndexOf(url, StringComparison.Ordinal)..],
            "name=\"version\" value=\"(?<version>[^\"]+)\"").Groups["version"].Value;
        var response = await client.PostAsync(url, CreateForm(page, version, reason));
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, content);
        return content;
    }

    private static string GetApprovePath(string page, string businessId) =>
        Regex.Match(page, $"action=\"(?<path>/portal-requests/{businessId}/[^\"]+/approve)\"").Groups["path"].Value;

    private static FormUrlEncodedContent CreateForm(
        string page, string version, string reason = "Phoned Sam on the office number.") =>
        new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AdminApplicationFactory.ExtractAntiforgeryToken(page),
            ["version"] = version,
            ["reason"] = reason,
        });
}
