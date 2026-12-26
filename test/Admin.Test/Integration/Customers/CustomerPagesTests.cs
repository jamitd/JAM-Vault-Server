using System.Net;
using Admin.Test.Integration.Factories;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Mail;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Platform.AdminActivity;
using Bit.Core.Platform.Mail.Mailer;
using Bit.Core.Repositories;
using Bit.Test.Common.Helpers;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Admin.Test.Integration.Customers;

public class CustomerPagesTests(AdminApplicationFactory factory) : IClassFixture<AdminApplicationFactory>
{
    [Fact]
    public async Task Add_Individual_SendsInvitationWithoutCreatingAnAccount()
    {
        var client = await factory.SignInAdminAsync();
        var email = NewEmail();

        var response = await AdminApplicationFactory.PostFormAsync(client, "/customers/add", "/customers/add", new()
        {
            ["Plan"] = "Individual",
            ["Email"] = email.ToUpperInvariant(),
            ["LastDay"] = "2030-12-31",
            ["PercentOff"] = "25",
            ["Duration"] = "EveryPayment",
            ["Reason"] = "Left a business",
        });

        await Assert.SuccessResponseAsync(response);
        var html = await ReadAsync(response);
        Assert.Contains("31 December 2030", html);
        Assert.Contains("25% off every payment", html);

        var invitation = await Get<IAccountInvitationRepository>().GetByEmailAsync(email);
        Assert.NotNull(invitation);
        Assert.Equal(new DateTime(2031, 1, 1), invitation.ValidUntil);
        Assert.Null(await Get<IUserRepository>().GetByEmailAsync(email));
        await Get<IMailer>().Received(1).SendEmail(
            Arg.Is<BaseMail<AccountInvitationView>>(m => m.ToEmails.Single() == email));

        // The record of changes names the customer by ID only.
        var activity = Assert.Single(await Get<IAdminActivityRepository>().GetManyAsync(invitation.Id, 0, 10));
        Assert.Equal(AdminActivityType.CustomerInvited, activity.Type);
        Assert.Equal(AdminApplicationFactory.AdminEmail, activity.AdminEmail);
        Assert.DoesNotContain("@", activity.Detail);

        var cancelled = await PostAsync(client, $"/customers/invitation/{invitation.Id}", "cancel");
        await Assert.SuccessResponseAsync(cancelled);
        Assert.Null(await Get<IAccountInvitationRepository>().GetByEmailAsync(email));
    }

    [Fact]
    public async Task Add_Family_CreatesPendingOrganizationThatJamIsNotIn()
    {
        var client = await factory.SignInAdminAsync();
        var email = NewEmail();

        var response = await AdminApplicationFactory.PostFormAsync(client, "/customers/add", "/customers/add", new()
        {
            ["Plan"] = "Family",
            ["Email"] = email,
            ["FamilyName"] = "The O'Neil family",
            ["Members"] = "7",
        });

        await Assert.SuccessResponseAsync(response);
        Assert.Contains("£35.99 a year", await ReadAsync(response));
        var id = Guid.Parse(response.RequestMessage!.RequestUri!.Segments.Last());
        var family = await Get<IOrganizationRepository>().GetByIdAsync(id);
        Assert.NotNull(family);
        Assert.Equal(OrganizationStatusType.Pending, family.Status);
        Assert.False(family.Enabled);
        Assert.Null(family.PublicKey);
        var member = Assert.Single(await Get<IOrganizationUserRepository>().GetManyByOrganizationAsync(id, null));
        Assert.Equal(email, member.Email);
        Assert.Equal(OrganizationUserStatusType.Invited, member.Status);
        Assert.Equal(AccountPlanType.Family, (await Get<IAccountPlanRepository>().GetByOrganizationIdAsync(id))?.Type);
    }

    [Theory]
    [InlineData("Business", "Businesses are added in the customer portal.")]
    [InlineData("", "Choose a plan.")]
    public async Task Add_NotAPlanSoldHere_IsRefused(string plan, string message)
    {
        var client = await factory.SignInAdminAsync();

        var response = await AdminApplicationFactory.PostFormAsync(client, "/customers/add", "/customers/add",
            new() { ["Plan"] = plan, ["Email"] = NewEmail() });

        Assert.Contains(message, await ReadAsync(response));
    }

    [Fact]
    public async Task Person_PlanDiscountFreeTimeAndSuspension()
    {
        var client = await factory.SignInAdminAsync();
        var user = await CreateUserAsync();
        var page = $"/customers/person/{user.Id}";

        await Assert.SuccessResponseAsync(await PostAsync(client, page, "plan", ("LastDay", "2030-06-30")));
        await Assert.SuccessResponseAsync(await PostAsync(client, page, "discount",
            ("PercentOff", "50"), ("Duration", "NextPayment"), ("Reason", "Complaint")));
        await Assert.SuccessResponseAsync(await PostAsync(client, page, "free-time", ("days", "31")));
        var response = await PostAsync(client, page, "suspend");

        var html = await ReadAsync(response);
        Assert.Contains("31 July 2030", html);
        Assert.Contains("50% off the next payment", html);
        Assert.Contains("£5.99 a year", html);
        Assert.Contains("End the suspension", html);

        var plan = await Get<IAccountPlanRepository>().GetByUserIdAsync(user.Id);
        Assert.NotNull(plan?.SuspendedDate);

        // Changing the end date does not end a suspension.
        await PostAsync(client, page, "plan", ("LastDay", "2031-01-31"));
        Assert.NotNull((await Get<IAccountPlanRepository>().GetByUserIdAsync(user.Id))?.SuspendedDate);

        await PostAsync(client, page, "resume");
        await PostAsync(client, page, "remove-discount");
        Assert.Null((await Get<IAccountPlanRepository>().GetByUserIdAsync(user.Id))?.SuspendedDate);
        Assert.Null(await Get<IAccountPlanDiscountRepository>().GetByAccountPlanIdAsync(plan.Id));
        Assert.Equal(
            [
                AdminActivityType.DiscountRemoved, AdminActivityType.PlanResumed, AdminActivityType.PlanChanged,
                AdminActivityType.PlanSuspended, AdminActivityType.FreeTimeAdded, AdminActivityType.DiscountSet,
                AdminActivityType.PlanChanged,
            ],
            (await Get<IAdminActivityRepository>().GetManyAsync(user.Id, 0, 20)).Select(a => a.Type));
    }

    [Fact]
    public async Task MoveToFamilyAndBack_KeepsDiscount_AndEndsTheOldPlan()
    {
        var client = await factory.SignInAdminAsync();
        var user = await CreateUserAsync();
        var page = $"/customers/person/{user.Id}";
        await PostAsync(client, page, "plan", ("LastDay", ""));
        await PostAsync(client, page, "discount",
            ("PercentOff", "25"), ("Duration", "EveryPayment"), ("Reason", "Left a business"));

        var moved = await PostAsync(client, page, "move-to-family", ("FamilyName", "Reed"), ("Members", "6"));

        await Assert.SuccessResponseAsync(moved);
        Assert.Contains("£22.49 a year", await ReadAsync(moved));
        var soon = DateTime.UtcNow.AddDays(31);
        Assert.True((await Get<IAccountPlanRepository>().GetByUserIdAsync(user.Id))?.ValidUntil < soon);

        // The owner has joined, so the family can go back to one person.
        var familyId = Guid.Parse(moved.RequestMessage!.RequestUri!.Segments.Last());
        var familyPage = $"/customers/organization/{familyId}";
        var refused = await PostAsync(client, familyPage, "move-to-individual");
        Assert.Contains("exactly one owner", await ReadAsync(refused));

        var owner = Assert.Single(await Get<IOrganizationUserRepository>().GetManyByOrganizationAsync(familyId, null));
        owner.UserId = user.Id;
        owner.Status = OrganizationUserStatusType.Confirmed;
        await Get<IOrganizationUserRepository>().ReplaceAsync(owner);
        var plan = await Get<IAccountPlanRepository>().GetByUserIdAsync(user.Id);
        await Get<IAccountPlanRepository>().DeleteAsync(plan!);

        await Assert.SuccessResponseAsync(await PostAsync(client, familyPage, "move-to-individual"));
        Assert.True((await Get<IAccountPlanRepository>().GetByOrganizationIdAsync(familyId))?.ValidUntil < soon);
        var individual = await Get<IAccountPlanRepository>().GetByUserIdAsync(user.Id);
        Assert.Null(individual!.ValidUntil);
        Assert.Equal((byte?)25,
            (await Get<IAccountPlanDiscountRepository>().GetByAccountPlanIdAsync(individual.Id))?.PercentOff);
    }

    [Fact]
    public async Task Organization_CannotHaveFewerPlacesThanPeople()
    {
        var client = await factory.SignInAdminAsync();
        var organization = await Get<IOrganizationRepository>().CreateAsync(new Organization
        {
            Name = "Example",
            BillingEmail = NewEmail(),
            Plan = "Enterprise",
            Seats = 5,
            Enabled = true,
        });
        foreach (var _ in Enumerable.Range(0, 3))
        {
            await Get<IOrganizationUserRepository>().CreateAsync(new OrganizationUser
            {
                OrganizationId = organization.Id,
                Email = NewEmail(),
                Status = OrganizationUserStatusType.Invited,
            });
        }

        var page = $"/customers/organization/{organization.Id}";
        var tooFew = await PostAsync(client, page, "plan", ("Plan", "Business"), ("Seats", "2"));
        Assert.Contains("3 people already have a place", await ReadAsync(tooFew));
        var notFamily = await PostAsync(client, page, "plan", ("Plan", "Family"), ("Seats", "5"));
        Assert.Contains("A family can have from 6 to 10 people.", await ReadAsync(notFamily));
        Assert.Null(await Get<IAccountPlanRepository>().GetByOrganizationIdAsync(organization.Id));

        await PostAsync(client, page, "plan", ("Plan", "Business"), ("Seats", "4"));
        Assert.Equal(4, (await Get<IOrganizationRepository>().GetByIdAsync(organization.Id))?.Seats);
    }

    [Fact]
    public async Task PortalBusiness_CanOnlyBeLookedAt()
    {
        var client = await factory.SignInAdminAsync();
        var business = await factory.CreateBusinessWaitingForDomainAsync("Candle Maker", "candle.example");
        var id = business.OrganizationId;
        var page = $"/customers/organization/{id}";
        await Get<IAccountPlanRepository>().CreateAsync(new AccountPlan
        {
            OrganizationId = id,
            Type = AccountPlanType.Business,
            ValidUntil = DateTime.UtcNow.AddYears(1),
        });

        Assert.Contains("candle.example is theirs", await GetPageAsync(client, "/"));
        var html = await GetPageAsync(client, page);
        Assert.Contains("managed in the customer portal", html);
        Assert.DoesNotContain($"action=\"{page}", html);
        Assert.DoesNotContain("Delete this account", await GetPageAsync(client, $"/organizations/view/{id}"));

        string[] actions =
        [
            .. new[] { "plan", "discount", "remove-discount", "free-time", "suspend", "resume", "resend", "cancel",
                "move-to-individual" }.Select(a => $"{page}/{a}"),
            $"/organizations/delete/{id}", $"/organizations/deleteinitiation/{id}",
            $"/organizations/resendownerinvite/{id}",
        ];
        foreach (var action in actions)
        {
            var response = await AdminApplicationFactory.PostFormAsync(client, "/customers/add", action, []);
            Assert.Contains("Change this business in the customer portal.", await ReadAsync(response));
        }

        Assert.NotNull(await Get<IOrganizationRepository>().GetByIdAsync(id));
        Assert.Empty(await Get<IAdminActivityRepository>().GetManyAsync(id, 0, 10));
    }

    [Fact]
    public async Task ListOverviewActivityAndSystem_Open()
    {
        var client = await factory.SignInAdminAsync();
        var user = await CreateUserAsync();
        await Get<IAccountPlanRepository>().CreateAsync(new AccountPlan
        {
            UserId = user.Id,
            Type = AccountPlanType.Individual,
            ValidUntil = DateTime.UtcNow.AddDays(3),
        });

        Assert.Contains(user.Email, await GetPageAsync(client, "/"));
        Assert.Contains(user.Email, await GetPageAsync(client, $"/customers?search={user.Email[..12]}&show=EndingSoon"));
        Assert.Contains("No customers match.", await GetPageAsync(client, "/customers?search=nobody-has-this"));
        Assert.Contains("Signed in", await GetPageAsync(client, "/activity"));
        Assert.Contains("Server Installed", await GetPageAsync(client, "/home/system"));
        Assert.Contains("Back to customer", await GetPageAsync(client, $"/users/view/{user.Id}"));
    }

    [Fact]
    public async Task DeletingAnAccount_IsRecorded()
    {
        var client = await factory.SignInAdminAsync();
        var user = await CreateUserAsync();

        await Assert.SuccessResponseAsync(await AdminApplicationFactory.PostFormAsync(
            client, $"/users/view/{user.Id}", $"/users/delete/{user.Id}", []));

        Assert.Null(await Get<IUserRepository>().GetByIdAsync(user.Id));
        var activity = Assert.Single(await Get<IAdminActivityRepository>().GetManyAsync(user.Id, 0, 10));
        Assert.Equal(AdminActivityType.AccountDeleted, activity.Type);
    }

    private T Get<T>() where T : notnull => factory.Services.GetRequiredService<T>();

    private static string NewEmail() => $"person-{Guid.NewGuid():N}@example.com";

    private Task<User> CreateUserAsync() => Get<IUserRepository>().CreateAsync(new User
    {
        Email = NewEmail(),
        ApiKey = "key",
        SecurityStamp = "stamp",
    });

    private static async Task<string> GetPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        await Assert.SuccessResponseAsync(response);
        return await ReadAsync(response);
    }

    private static async Task<string> ReadAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client, string page, string action, params (string Name, string Value)[] fields) =>
        AdminApplicationFactory.PostFormAsync(
            client, page, $"{page}/{action}", fields.ToDictionary(f => f.Name, f => f.Value));
}
