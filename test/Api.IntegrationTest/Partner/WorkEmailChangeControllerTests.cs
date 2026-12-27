using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Core.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public partial class WorkEmailChangeControllerTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    [Fact]
    public async Task Agree_SendsTheCodeToTheNewAddress_OnlyThen()
    {
        await SetUpWithAlexAsync();
        await PutStaffAsync("stf_2", Staff("alexandra"), HttpStatusCode.OK);
        var token = GetToken();
        Assert.Empty(MailTo("alexandra"));

        var details = await PostAsync("details", token, HttpStatusCode.OK);
        Assert.Equal(Email("alex"), (string?)details["currentEmail"]);
        Assert.Equal(Email("alexandra"), (string?)details["newEmail"]);
        Assert.Empty(MailTo("alexandra"));

        await PostAsync("agree", token, HttpStatusCode.OK);

        Assert.Single(MailTo("alexandra"));
        var staff = await GetStaffAsync("stf_2");
        Assert.Equal(Email("alex"), (string?)staff["workEmail"]);
        Assert.Equal("waiting_for_person", (string?)staff["emailChange"]);
    }

    [Fact]
    public async Task Refuse_DropsTheChange_AndTheLinkStopsWorking()
    {
        await SetUpWithAlexAsync();
        await PutStaffAsync("stf_2", Staff("alexandra"), HttpStatusCode.OK);
        var token = GetToken();

        await PostAsync("refuse", token, HttpStatusCode.OK);

        Assert.Null((await GetStaffAsync("stf_2"))["emailChange"]);
        await PostAsync("agree", token, HttpStatusCode.BadRequest);
        await PostAsync("details", "nonsense", HttpStatusCode.BadRequest);
        Assert.Empty(MailTo("alexandra"));
    }

    [Fact]
    public async Task ChangingItYourself_AlsoNeedsTheCurrentAddress()
    {
        await SetUpWithAlexAsync();
        var user = (await _factory.GetService<IUserRepository>().GetByEmailAsync(Email("alex")))!;
        var client = _factory.CreateUserClient(user.Id);
        var body = new JsonObject { ["newEmail"] = Email("alexandra"), ["masterPasswordHash"] = "wrong" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/accounts/email-token", body)).StatusCode);

        body["masterPasswordHash"] = "master_password_hash";
        var asked = await client.PostAsJsonAsync("/accounts/email-token", body);
        Assert.True(asked.IsSuccessStatusCode, await asked.Content.ReadAsStringAsync());
        Assert.Empty(MailTo("alexandra"));

        body["token"] = "123456";
        var early = await client.PostAsJsonAsync("/accounts/email", body);
        Assert.Equal(HttpStatusCode.BadRequest, early.StatusCode);
        Assert.Contains("current address first", await early.Content.ReadAsStringAsync());

        await PostAsync("agree", GetToken(), HttpStatusCode.OK);
        Assert.Single(MailTo("alexandra"));
        var afterwards = await client.PostAsJsonAsync("/accounts/email", body);
        Assert.DoesNotContain("current address first", await afterwards.Content.ReadAsStringAsync());
    }

    private async Task SetUpWithAlexAsync()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
    }

    private string GetToken()
    {
        var mail = _factory.Mail.Last(m => m.ToEmails.Contains(Email("alex")));
        return Uri.UnescapeDataString(TokenPattern().Match(mail.TextContent).Groups[1].Value);
    }

    private async Task<JsonNode> PostAsync(string action, string token, HttpStatusCode expected)
    {
        var response = await _factory.CreateClient()
            .PostAsJsonAsync($"/work-email-change/{action}", new JsonObject { ["token"] = token });
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {content}");
        return JsonNode.Parse(content)!;
    }

    [GeneratedRegex(@"work-email-change\?token=([^\s""]+)")]
    private static partial Regex TokenPattern();
}
