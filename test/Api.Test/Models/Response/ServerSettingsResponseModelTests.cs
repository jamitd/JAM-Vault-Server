using System.Text.Json.Nodes;
using Bit.Api.Models.Response;
using Bit.Core.Settings;
using Bitwarden.Server.Sdk.Environment;
using Bitwarden.Server.Sdk.Features;
using NSubstitute;
using Xunit;

namespace Bit.Api.Test.Models.Response;

public class ServerSettingsResponseModelTests
{
    [Fact]
    public void ConfigResponseModel_SuppressOnboardingInterstitialsTrue_MapsToSettings()
    {
        var globalSettings = Substitute.For<IGlobalSettings>();
        globalSettings.BaseServiceUri.Returns(Substitute.For<IBaseServiceUriSettings>());
        globalSettings.DisableUserRegistration.Returns(false);
        globalSettings.SuppressOnboardingInterstitials.Returns(true);
        globalSettings.WebPush.Returns(Substitute.For<IWebPushSettings>());

        var featureService = Substitute.For<IFeatureService>();
        featureService.GetAll().Returns(new Dictionary<string, JsonValue>());

        var bitwardenEnvironment = Substitute.For<IBitwardenEnvironment>();

        var model = new ConfigResponseModel(featureService, globalSettings, bitwardenEnvironment);

        Assert.True(model.Settings.SuppressOnboardingInterstitials);
    }

    [Fact]
    public void ConfigResponseModel_SuppressOnboardingInterstitialsFalse_MapsToSettings()
    {
        var globalSettings = Substitute.For<IGlobalSettings>();
        globalSettings.BaseServiceUri.Returns(Substitute.For<IBaseServiceUriSettings>());
        globalSettings.DisableUserRegistration.Returns(false);
        globalSettings.SuppressOnboardingInterstitials.Returns(false);
        globalSettings.WebPush.Returns(Substitute.For<IWebPushSettings>());

        var featureService = Substitute.For<IFeatureService>();
        featureService.GetAll().Returns(new Dictionary<string, JsonValue>());

        var bitwardenEnvironment = Substitute.For<IBitwardenEnvironment>();

        var model = new ConfigResponseModel(featureService, globalSettings, bitwardenEnvironment);

        Assert.False(model.Settings.SuppressOnboardingInterstitials);
    }

    [Fact]
    public void ConfigResponseModel_EnableEmailVerificationTrue_MapsToSettings()
    {
        var globalSettings = Substitute.For<IGlobalSettings>();
        globalSettings.BaseServiceUri.Returns(Substitute.For<IBaseServiceUriSettings>());
        globalSettings.DisableUserRegistration.Returns(false);
        globalSettings.EnableEmailVerification.Returns(true);
        globalSettings.WebPush.Returns(Substitute.For<IWebPushSettings>());

        var featureService = Substitute.For<IFeatureService>();
        featureService.GetAll().Returns(new Dictionary<string, JsonValue>());

        var bitwardenEnvironment = Substitute.For<IBitwardenEnvironment>();

        var model = new ConfigResponseModel(featureService, globalSettings, bitwardenEnvironment);

        Assert.True(model.Settings.EnableEmailVerification);
    }

    [Fact]
    public void ConfigResponseModel_EnableEmailVerificationFalse_MapsToSettings()
    {
        var globalSettings = Substitute.For<IGlobalSettings>();
        globalSettings.BaseServiceUri.Returns(Substitute.For<IBaseServiceUriSettings>());
        globalSettings.DisableUserRegistration.Returns(false);
        globalSettings.EnableEmailVerification.Returns(false);
        globalSettings.WebPush.Returns(Substitute.For<IWebPushSettings>());

        var featureService = Substitute.For<IFeatureService>();
        featureService.GetAll().Returns(new Dictionary<string, JsonValue>());

        var bitwardenEnvironment = Substitute.For<IBitwardenEnvironment>();

        var model = new ConfigResponseModel(featureService, globalSettings, bitwardenEnvironment);

        Assert.False(model.Settings.EnableEmailVerification);
    }

    [Theory]
    [InlineData("client-id", "client-secret", true)]
    [InlineData("client-id", "", false)]
    [InlineData(null, null, false)]
    public void ConfigResponseModel_EnableMicrosoftSso_IsTrueOnlyWithAnAppRegistration(
        string? clientId, string? clientSecret, bool expected)
    {
        var globalSettings = Substitute.For<IGlobalSettings>();
        globalSettings.BaseServiceUri.Returns(Substitute.For<IBaseServiceUriSettings>());
        globalSettings.WebPush.Returns(Substitute.For<IWebPushSettings>());
        globalSettings.MicrosoftSso.Returns(new GlobalSettings.MicrosoftSsoSettings
        {
            ClientId = clientId,
            ClientSecret = clientSecret
        });

        var featureService = Substitute.For<IFeatureService>();
        featureService.GetAll().Returns(new Dictionary<string, JsonValue>());

        var model = new ConfigResponseModel(featureService, globalSettings, Substitute.For<IBitwardenEnvironment>());

        Assert.Equal(expected, model.Settings.EnableMicrosoftSso);
    }
}
