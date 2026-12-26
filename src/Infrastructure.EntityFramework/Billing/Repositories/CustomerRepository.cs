using AutoMapper;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Infrastructure.EntityFramework.Models;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Infrastructure.EntityFramework.Billing.Repositories;

public class CustomerRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : BaseEntityFrameworkRepository(serviceScopeFactory, mapper), ICustomerRepository
{
    public async Task<ICollection<Customer>> SearchAsync(CustomerSearch search)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        // Each list is cut to what the page could need, because a union of them does not translate everywhere.
        var needed = search.Skip + search.Take;
        var customers = new List<Customer>();
        foreach (var query in new[] { Organizations(dbContext, search.Search), People(dbContext, search.Search),
            Invitations(dbContext, search.Search) })
        {
            customers.AddRange(await Filter(query, search)
                .OrderByDescending(c => c.CreationDate)
                .ThenByDescending(c => c.Id)
                .Take(needed)
                .ToListAsync());
        }

        return customers
            .OrderByDescending(c => c.CreationDate)
            .ThenByDescending(c => c.Id)
            .Skip(search.Skip)
            .Take(search.Take)
            .ToList();
    }

    public async Task<CustomerCounts> GetCountsAsync(DateTime now)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var search = new CustomerSearch(null, null, CustomerFilter.ViewOnly, now, now, 0, 0);
        var organizations = Organizations(dbContext, null);
        var people = People(dbContext, null);
        var invitations = Invitations(dbContext, null);

        return new CustomerCounts
        {
            Businesses = await organizations.CountAsync(c => !c.Invited && c.Type == AccountPlanType.Business),
            Families = await organizations.CountAsync(c => !c.Invited && c.Type == AccountPlanType.Family),
            Individuals = await people.CountAsync(c => c.Type == AccountPlanType.Individual),
            NoPlan = await organizations.CountAsync(c => c.Type == null) + await people.CountAsync(c => c.Type == null),
            Invited = await organizations.CountAsync(c => c.Invited) + await invitations.CountAsync(),
            ViewOnly = await Filter(organizations, search).CountAsync()
                + await Filter(people, search).CountAsync()
                + await Filter(invitations, search).CountAsync(),
        };
    }

    // Postgres cannot look for a part of a text in the collation that this column has there.
    private static IQueryable<User> UsersByEmail(DatabaseContext dbContext, string? text) =>
        dbContext.Database.IsNpgsql()
            ? dbContext.Users.Where(u => EF.Functions.Collate(u.Email, "default").ToLower().Contains(text!))
            : dbContext.Users.Where(u => u.Email.ToLower().Contains(text!));

    // An organization is invited until its first owner has set it up.
    private static IQueryable<Customer> Organizations(DatabaseContext dbContext, string? search)
    {
        var text = search?.ToLower();
        var matchingUsers = UsersByEmail(dbContext, text);
        return
            from o in dbContext.Organizations.AsNoTracking()
            join p in dbContext.AccountPlans on o.Id equals p.OrganizationId into plans
            from p in plans.DefaultIfEmpty()
            where text == null
                || o.Name.ToLower().Contains(text)
                || o.BillingEmail.ToLower().Contains(text)
                || dbContext.OrganizationUsers.Any(ou => ou.OrganizationId == o.Id
                    && (matchingUsers.Any(u => u.Id == ou.UserId) || ou.Email!.ToLower().Contains(text)))
            select new Customer
            {
                Kind = CustomerKind.Organization,
                Id = o.Id,
                Name = o.Name,
                Email = o.BillingEmail,
                Type = p == null ? null : p.Type,
                ValidUntil = p == null ? null : p.ValidUntil,
                SuspendedDate = p == null ? null : p.SuspendedDate,
                Seats = o.Seats,
                Invited = o.Status == OrganizationStatusType.Pending,
                CreationDate = o.CreationDate,
            };
    }

    // People with a plan of their own, and people who belong to no organization.
    private static IQueryable<Customer> People(DatabaseContext dbContext, string? search)
    {
        var text = search?.ToLower();
        var matchingUsers = UsersByEmail(dbContext, text);
        return
            from u in dbContext.Users.AsNoTracking()
            join p in dbContext.AccountPlans on u.Id equals p.UserId into plans
            from p in plans.DefaultIfEmpty()
            where p != null || !dbContext.OrganizationUsers.Any(ou => ou.UserId == u.Id)
            where text == null || u.Name!.ToLower().Contains(text) || matchingUsers.Any(m => m.Id == u.Id)
            select new Customer
            {
                Kind = CustomerKind.Person,
                Id = u.Id,
                Name = u.Name,
                Email = u.Email,
                Type = p == null ? null : p.Type,
                ValidUntil = p == null ? null : p.ValidUntil,
                SuspendedDate = p == null ? null : p.SuspendedDate,
                Seats = null,
                Invited = false,
                CreationDate = u.CreationDate,
            };
    }

    private static IQueryable<Customer> Invitations(DatabaseContext dbContext, string? search)
    {
        var text = search?.ToLower();
        return
            from i in dbContext.AccountInvitations.AsNoTracking()
            where text == null || i.Email.ToLower().Contains(text)
            select new Customer
            {
                Kind = CustomerKind.Invitation,
                Id = i.Id,
                Name = null,
                Email = i.Email,
                Type = AccountPlanType.Individual,
                ValidUntil = i.ValidUntil,
                SuspendedDate = null,
                Seats = null,
                Invited = true,
                CreationDate = i.CreationDate,
            };
    }

    private static IQueryable<Customer> Filter(IQueryable<Customer> customers, CustomerSearch search)
    {
        var (type, now, graceStart, endingBefore) = (search.Type, search.Now, search.GraceStart, search.EndingBefore);
        if (type != null)
        {
            customers = customers.Where(c => c.Type == type);
        }

        return search.Filter switch
        {
            CustomerFilter.Invited => customers.Where(c => c.Invited),
            CustomerFilter.EndingSoon => customers.Where(c =>
                c.SuspendedDate == null && !c.Invited && c.ValidUntil < endingBefore &&
                ((c.Type == AccountPlanType.Business && c.ValidUntil > now) ||
                 (c.Type != AccountPlanType.Business && c.ValidUntil > graceStart))),
            CustomerFilter.ViewOnly => customers.Where(c =>
                c.SuspendedDate != null ||
                (c.Type == AccountPlanType.Business && c.ValidUntil <= now) ||
                (c.Type != AccountPlanType.Business && c.ValidUntil <= graceStart)),
            CustomerFilter.NoPlan => customers.Where(c => c.Type == null),
            _ => customers,
        };
    }
}
