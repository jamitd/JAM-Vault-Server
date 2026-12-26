using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Bit.Api.Utilities;

/// <summary>
/// Removes the Secrets Manager controllers. Their commands, queries and authorization handlers have no open source
/// implementation, so without this the routes would exist but fail with a 500 instead of a 404.
/// </summary>
public class OpenSourceControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
{
    private const string _secretsManagerNamespace = "Bit.Api.SecretsManager.Controllers";

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        var unsupported = feature.Controllers.Where(c => c.Namespace == _secretsManagerNamespace).ToList();
        foreach (var controller in unsupported)
        {
            feature.Controllers.Remove(controller);
        }
    }
}
