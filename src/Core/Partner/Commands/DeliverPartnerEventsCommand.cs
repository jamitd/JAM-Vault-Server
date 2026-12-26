using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bit.Core.Partner.Commands;

public interface IDeliverPartnerEventsCommand
{
    /// <summary>
    /// Sends the events that are due to the customer portal, signed as described by https://www.standardwebhooks.com.
    /// </summary>
    Task DeliverAsync();
}

public class DeliverPartnerEventsCommand(
    IPartnerEventRepository partnerEventRepository,
    IHttpClientFactory httpClientFactory,
    IOptions<PartnerSettings> settings,
    TimeProvider timeProvider,
    ILogger<DeliverPartnerEventsCommand> logger) : IDeliverPartnerEventsCommand
{
    public const string HttpClientName = "PartnerEvents";
    private const int _batchSize = 200;
    private static readonly TimeSpan _giveUpAfter = TimeSpan.FromHours(24);
    private static readonly int[] _retryMinutes = [1, 5, 30, 120, 360];

    public async Task DeliverAsync()
    {
        if (!settings.Value.SendsEvents)
        {
            return;
        }

        var url = settings.Value.GetEventsUrl();
        var secret = settings.Value.GetEventsSecret();
        var client = httpClientFactory.CreateClient(HttpClientName);
        foreach (var partnerEvent in await partnerEventRepository.GetManyDueAsync(
            timeProvider.GetUtcNow().UtcDateTime, _batchSize))
        {
            if (await SendAsync(client, url, secret, partnerEvent))
            {
                await partnerEventRepository.DeleteAsync(partnerEvent);
                continue;
            }

            await PostponeAsync(partnerEvent);

            // The portal is probably down. The other events are tried on the next run instead of each timing out now.
            return;
        }
    }

    private async Task<bool> SendAsync(HttpClient client, Uri url, byte[] secret, PartnerEvent partnerEvent)
    {
        var id = $"evt_{partnerEvent.Id:N}";
        var timestamp = timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var body = CreateBody(partnerEvent);
        byte[] signed = [.. Encoding.UTF8.GetBytes($"{id}.{timestamp}."), .. body];
        var signature = HMACSHA256.HashData(secret, signed);

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add("webhook-id", id);
        request.Headers.Add("webhook-timestamp", timestamp);
        request.Headers.Add("webhook-signature", $"v1,{Convert.ToBase64String(signature)}");

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            logger.LogWarning("The customer portal answered {StatusCode} to event {EventId}.",
                (int)response.StatusCode, partnerEvent.Id);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(exception, "Sending event {EventId} to the customer portal failed.", partnerEvent.Id);
        }

        return false;
    }

    private async Task PostponeAsync(PartnerEvent partnerEvent)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (partnerEvent.CreationDate + _giveUpAfter <= now)
        {
            logger.LogError("Gave up on sending event {EventId} to the customer portal.", partnerEvent.Id);
            await partnerEventRepository.DeleteAsync(partnerEvent);
            return;
        }

        partnerEvent.NextAttemptDate = now.AddMinutes(
            _retryMinutes[Math.Min(partnerEvent.Attempts, _retryMinutes.Length - 1)]);
        partnerEvent.Attempts++;
        await partnerEventRepository.ReplaceAsync(partnerEvent);
    }

    private static byte[] CreateBody(PartnerEvent partnerEvent)
    {
        var body = new Dictionary<string, string>
        {
            ["type"] = partnerEvent.MemberExternalId is null ? "business.changed" : "staff.changed",
            ["occurredAt"] = partnerEvent.CreationDate.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["businessId"] = partnerEvent.BusinessExternalId,
        };
        if (partnerEvent.MemberExternalId is not null)
        {
            body["staffId"] = partnerEvent.MemberExternalId;
        }

        return JsonSerializer.SerializeToUtf8Bytes(body);
    }
}
