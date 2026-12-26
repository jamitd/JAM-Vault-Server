// FIXME: Update this file to be null safe and then delete the line below
#nullable disable

using System.Diagnostics;
using System.Text.Json;
using Bit.Admin.Customers;
using Bit.Admin.Enums;
using Bit.Admin.Models;
using Bit.Admin.Services;
using Bit.Admin.Updates;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Partner.Queries;
using Bit.Core.Settings;
using Bitwarden.Server.Sdk.Environment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace Bit.Admin.Controllers;

public class HomeController : Controller
{
    public const string ExternalHttpClientName = "HomeControllerExternal";

    private const int OverviewListLength = 6;

    private readonly GlobalSettings _globalSettings;
    private readonly AdminSettings _adminSettings;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<HomeController> _logger;
    private readonly IBitwardenEnvironment _bitwardenEnvironment;
    private readonly ICustomerRepository _customerRepository;
    private readonly IActivityReader _activityReader;
    private readonly IPartnerWaitingDomainsQuery _waitingDomainsQuery;
    private readonly IAccessControlService _accessControlService;
    private readonly IServerUpdates _serverUpdates;
    private readonly TimeProvider _timeProvider;

    public HomeController(
        GlobalSettings globalSettings,
        IOptions<AdminSettings> adminSettings,
        IHttpClientFactory httpClientFactory,
        ILogger<HomeController> logger,
        IBitwardenEnvironment bitwardenEnvironment,
        ICustomerRepository customerRepository,
        IActivityReader activityReader,
        IPartnerWaitingDomainsQuery waitingDomainsQuery,
        IAccessControlService accessControlService,
        IServerUpdates serverUpdates,
        TimeProvider timeProvider)
    {
        _globalSettings = globalSettings;
        _adminSettings = adminSettings.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _bitwardenEnvironment = bitwardenEnvironment;
        _customerRepository = customerRepository;
        _activityReader = activityReader;
        _waitingDomainsQuery = waitingDomainsQuery;
        _accessControlService = accessControlService;
        _serverUpdates = serverUpdates;
        _timeProvider = timeProvider;
    }

    [Authorize]
    public async Task<IActionResult> Index()
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var canSeeActivity = _accessControlService.UserHasPermission(Permission.AdminActivity_View);
        return View(new OverviewModel(
            await _customerRepository.GetCountsAsync(now),
            await SearchAsync(CustomerFilter.EndingSoon, now),
            await SearchAsync(CustomerFilter.Invited, now),
            _accessControlService.UserHasPermission(Permission.Tools_ConfirmPartnerDomains)
                ? await _waitingDomainsQuery.GetAsync(null)
                : [],
            canSeeActivity ? await _activityReader.ReadAsync(0, OverviewListLength) : [],
            canSeeActivity,
            _accessControlService.UserHasPermission(Permission.Tools_ManageServerUpdates)
                && (await _serverUpdates.GetStatusAsync())?.Available is not null,
            now));
    }

    private async Task<IReadOnlyList<Customer>> SearchAsync(CustomerFilter filter, DateTime now) =>
        (await _customerRepository.SearchAsync(new CustomerSearch(null, null, filter, now,
            now.AddDays(CustomersController.EndingSoonDays), 0, OverviewListLength))).ToList();

    [Authorize]
    public IActionResult System()
    {
        return View(new HomeModel
        {
            GlobalSettings = _globalSettings,
            CurrentVersion = _bitwardenEnvironment.Version
        });
    }

    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }


    public async Task<IActionResult> GetLatestVersion(ProjectType project, CancellationToken cancellationToken)
    {
        var requestUri = _adminSettings.LatestVersionUri;
        if (string.IsNullOrWhiteSpace(requestUri))
        {
            return new JsonResult("-");
        }

        try
        {
            var response = await _httpClientFactory.CreateClient(ExternalHttpClientName).GetAsync(requestUri, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var latestVersions = JsonConvert.DeserializeObject<LatestVersions>(await response.Content.ReadAsStringAsync());
                return project switch
                {
                    ProjectType.Core => new JsonResult(latestVersions.Versions.CoreVersion),
                    ProjectType.Web => new JsonResult(latestVersions.Versions.WebVersion),
                    _ => throw new NotImplementedException(),
                };
            }
        }
        catch (HttpRequestException e)
        {
            _logger.LogError(e, "Error encountered while sending GET request to {RequestUri}", requestUri);
            return new JsonResult("Unable to fetch latest version") { StatusCode = StatusCodes.Status500InternalServerError };
        }

        return new JsonResult("-");
    }

    public async Task<IActionResult> GetInstalledWebVersion(CancellationToken cancellationToken)
    {
        var requestUri = $"{_globalSettings.BaseServiceUri.InternalVault}/version.json";
        try
        {
            var response = await _httpClientFactory.CreateClient().GetAsync(requestUri, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                using var jsonDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                var root = jsonDocument.RootElement;
                return new JsonResult(root.GetProperty("version").GetString());
            }
        }
        catch (HttpRequestException e)
        {
            _logger.LogError(e, "Error encountered while sending GET request to {RequestUri}", requestUri);
            return new JsonResult("Unable to fetch installed version") { StatusCode = StatusCodes.Status500InternalServerError };
        }

        return new JsonResult("-");
    }

    private class LatestVersions
    {
        [JsonProperty("versions")]
        public Versions Versions { get; set; }
    }

    private class Versions
    {
        [JsonProperty("coreVersion")]
        public string CoreVersion { get; set; }

        [JsonProperty("webVersion")]
        public string WebVersion { get; set; }

        [JsonProperty("keyConnectorVersion")]
        public string KeyConnectorVersion { get; set; }
    }
}

public enum ProjectType
{
    Core,
    Web,
}
