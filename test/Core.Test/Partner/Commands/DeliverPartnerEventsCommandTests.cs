using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Partner.Commands;

public class DeliverPartnerEventsCommandTests
{
    private static readonly byte[] _secret = RandomNumberGenerator.GetBytes(32);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2027, 1, 14, 10, 22, 31, TimeSpan.Zero));
    private readonly IPartnerEventRepository _repository = Substitute.For<IPartnerEventRepository>();
    private readonly PortalHandler _portal = new();
    private readonly PartnerSettings _settings = new()
    {
        EventsUrl = "https://portal.example/events",
        EventsSecret = $"whsec_{Convert.ToBase64String(_secret)}",
    };

    [Fact]
    public async Task Deliver_SignsTheEvent_AndDeletesItOnceAccepted()
    {
        var partnerEvent = SetupEvents("stf_002")[0];

        await CreateCommand().DeliverAsync();

        var (headers, body) = Assert.Single(_portal.Requests);
        var id = headers["webhook-id"];
        var timestamp = headers["webhook-timestamp"];
        Assert.Equal($"evt_{partnerEvent.Id:N}", id);
        Assert.Equal(_time.GetUtcNow().ToUnixTimeSeconds().ToString(), timestamp);
        var expected = HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}"));
        Assert.Equal($"v1,{Convert.ToBase64String(expected)}", headers["webhook-signature"]);

        var json = JsonNode.Parse(body)!.AsObject();
        Assert.Equal(["type", "occurredAt", "businessId", "staffId"], json.Select(p => p.Key));
        Assert.Equal("staff.changed", (string?)json["type"]);
        Assert.Equal("2027-01-14T10:22:31Z", (string?)json["occurredAt"]);
        await _repository.Received(1).DeleteAsync(partnerEvent);
    }

    [Fact]
    public async Task Deliver_AboutABusiness_HasNoStaffId()
    {
        SetupEvents([null]);

        await CreateCommand().DeliverAsync();

        var json = JsonNode.Parse(_portal.Requests[0].Body)!.AsObject();
        Assert.Equal("business.changed", (string?)json["type"]);
        Assert.False(json.ContainsKey("staffId"));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Redirect)]
    public async Task Deliver_Refused_TriesAgainLater_AndLeavesTheRestForTheNextRun(HttpStatusCode statusCode)
    {
        _portal.StatusCode = statusCode;
        var partnerEvent = SetupEvents("stf_1", "stf_2")[0];

        await CreateCommand().DeliverAsync();

        Assert.Single(_portal.Requests);
        Assert.Equal(1, partnerEvent.Attempts);
        Assert.Equal(_time.GetUtcNow().UtcDateTime.AddMinutes(1), partnerEvent.NextAttemptDate);
        await _repository.Received(1).ReplaceAsync(partnerEvent);
        await _repository.DidNotReceiveWithAnyArgs().DeleteAsync(default!);
    }

    [Fact]
    public async Task Deliver_StillRefusedAfterADay_GivesUp()
    {
        _portal.StatusCode = HttpStatusCode.InternalServerError;
        var partnerEvent = SetupEvents("stf_1")[0];
        _time.Advance(TimeSpan.FromHours(24));

        await CreateCommand().DeliverAsync();

        await _repository.Received(1).DeleteAsync(partnerEvent);
    }

    [Theory]
    [InlineData("http://portal.example/events", null)]
    [InlineData("https://portal.example/events", "whsec_c2hvcnQ=")]
    [InlineData("https://portal.example/events", "plain")]
    public async Task Deliver_UnsafeSettings_SendsNothing(string url, string? secret)
    {
        SetupEvents("stf_1");
        _settings.EventsUrl = url;
        _settings.EventsSecret = secret ?? _settings.EventsSecret;

        await Assert.ThrowsAsync<InvalidOperationException>(CreateCommand().DeliverAsync);

        Assert.Empty(_portal.Requests);
    }

    private List<PartnerEvent> SetupEvents(params string?[] members)
    {
        var events = members.Select(member => new PartnerEvent
        {
            Id = Guid.NewGuid(),
            BusinessExternalId = "biz_123",
            MemberExternalId = member,
            CreationDate = _time.GetUtcNow().UtcDateTime,
        }).ToList();
        _repository.GetManyDueAsync(default, default).ReturnsForAnyArgs(events);
        return events;
    }

    private DeliverPartnerEventsCommand CreateCommand()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(DeliverPartnerEventsCommand.HttpClientName).Returns(new HttpClient(_portal));
        return new DeliverPartnerEventsCommand(_repository, factory, Options.Create(_settings), _time,
            NullLogger<DeliverPartnerEventsCommand>.Instance);
    }

    private sealed class PortalHandler : HttpMessageHandler
    {
        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.NoContent;
        public List<(Dictionary<string, string> Headers, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((
                request.Headers.ToDictionary(h => h.Key, h => h.Value.Single()),
                await request.Content!.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(StatusCode);
        }
    }
}
