using Bit.Core.Enums;
using Bit.Core.SecretsManager.Entities;
using Bit.Core.SecretsManager.Models.Data;
using Bit.Core.SecretsManager.Models.Data.AccessPolicyUpdates;

namespace Bit.Core.SecretsManager.Repositories.Noop;

public class NoopAccessPolicyRepository : IAccessPolicyRepository
{
    public Task<List<BaseAccessPolicy>> CreateManyAsync(List<BaseAccessPolicy> baseAccessPolicies)
    {
        return Task.FromResult(new List<BaseAccessPolicy>());
    }

    public Task<IEnumerable<BaseAccessPolicy>> GetPeoplePoliciesByGrantedProjectIdAsync(Guid id, Guid userId)
    {
        return Task.FromResult(Enumerable.Empty<BaseAccessPolicy>());
    }

    public Task<IEnumerable<BaseAccessPolicy>> ReplaceProjectPeopleAsync(ProjectPeopleAccessPolicies peopleAccessPolicies,
        Guid userId)
    {
        return Task.FromResult(Enumerable.Empty<BaseAccessPolicy>());
    }

    public Task<PeopleGrantees> GetPeopleGranteesAsync(Guid organizationId, Guid currentUserId)
    {
        return Task.FromResult(new PeopleGrantees { UserGrantees = [], GroupGrantees = [] });
    }

    public Task<IEnumerable<BaseAccessPolicy>> GetPeoplePoliciesByGrantedServiceAccountIdAsync(Guid id, Guid userId)
    {
        return Task.FromResult(Enumerable.Empty<BaseAccessPolicy>());
    }

    public Task<IEnumerable<BaseAccessPolicy>> ReplaceServiceAccountPeopleAsync(
        ServiceAccountPeopleAccessPolicies peopleAccessPolicies, Guid userId)
    {
        return Task.FromResult(Enumerable.Empty<BaseAccessPolicy>());
    }

    public Task<ServiceAccountGrantedPolicies?> GetServiceAccountGrantedPoliciesAsync(Guid serviceAccountId)
    {
        return Task.FromResult(null as ServiceAccountGrantedPolicies);
    }

    public Task<ServiceAccountGrantedPoliciesPermissionDetails?> GetServiceAccountGrantedPoliciesPermissionDetailsAsync(
        Guid serviceAccountId, Guid userId, AccessClientType accessClientType)
    {
        return Task.FromResult(null as ServiceAccountGrantedPoliciesPermissionDetails);
    }

    public Task UpdateServiceAccountGrantedPoliciesAsync(ServiceAccountGrantedPoliciesUpdates policyUpdates)
    {
        return Task.CompletedTask;
    }

    public Task<ProjectServiceAccountsAccessPolicies?> GetProjectServiceAccountsAccessPoliciesAsync(Guid projectId)
    {
        return Task.FromResult(null as ProjectServiceAccountsAccessPolicies);
    }

    public Task UpdateProjectServiceAccountsAccessPoliciesAsync(ProjectServiceAccountsAccessPoliciesUpdates updates)
    {
        return Task.CompletedTask;
    }

    public Task<SecretAccessPolicies?> GetSecretAccessPoliciesAsync(Guid secretId, Guid userId)
    {
        return Task.FromResult(null as SecretAccessPolicies);
    }
}
