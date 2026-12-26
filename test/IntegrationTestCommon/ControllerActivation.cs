using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Bit.IntegrationTestCommon;

/// <summary>
/// Checks that a host registers every service its controllers need. The commercial modules are not part of this
/// repository, so a missing stand-in only shows up when a request reaches the controller.
/// </summary>
public static class ControllerActivation
{
    /// <param name="services">The root services of the host.</param>
    /// <param name="except">Controllers that need optional configuration the test host does not have.</param>
    public static void AssertAllControllersCanBeConstructed(IServiceProvider services, params Type[] except)
    {
        using var scope = services.CreateScope();
        var feature = new ControllerFeature();
        scope.ServiceProvider.GetRequiredService<ApplicationPartManager>().PopulateFeature(feature);

        var failures = new List<string>();
        foreach (var controller in feature.Controllers.Where(c => !except.Contains(c.AsType())))
        {
            try
            {
                ActivatorUtilities.CreateInstance(scope.ServiceProvider, controller);
            }
            catch (InvalidOperationException e)
            {
                failures.Add($"{controller.FullName}: {e.Message}");
            }
        }

        Assert.NotEmpty(feature.Controllers);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }
}
