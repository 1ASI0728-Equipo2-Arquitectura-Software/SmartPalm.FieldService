using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using SmartPalm.FieldService.Application.Ports;

namespace SmartPalm.FieldService.Infrastructure.ExternalServices;

public sealed class CropAffiliationVerifier(
    IHttpClientFactory clients,
    IConfiguration configuration,
    IHttpContextAccessor contexts,
    ILogger<CropAffiliationVerifier> logger) : ICropAffiliationVerifier
{
    public const string ClientName = "CropAffiliationVerifier";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<long?> FindActiveAffiliationIdAsync(long agronomistId, long plantationId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (agronomistId <= 0 || plantationId <= 0) return null;

        using var request = CreateRequest($"api/v1/agronomists/{agronomistId}/plantation-affiliations");
        if (request is null) return null;

        try
        {
            using var client = clients.CreateClient(ClientName);
            using var response = await client.SendAsync(request, token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("CropService returned {StatusCode} verifying agronomist {AgronomistId} affiliation to plantation {PlantationId}.",
                    (int)response.StatusCode, agronomistId, plantationId);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(token);
            var rows = await JsonSerializer.DeserializeAsync<AffiliationRow[]>(stream, JsonOptions, token);
            var match = rows?.FirstOrDefault(r =>
                r is not null &&
                r.Id > 0 &&
                r.AgronomistId == agronomistId &&
                r.PlantationId == plantationId &&
                r.DetachedAt is null);
            return match?.Id;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException)
        {
            logger.LogWarning(ex, "Unable to verify agronomist {AgronomistId} affiliation to plantation {PlantationId} against CropService.", agronomistId, plantationId);
            return null;
        }
    }

    private HttpRequestMessage? CreateRequest(string path)
    {
        var context = contexts.HttpContext;
        var headers = context?.Request.Headers.Authorization;
        var baseUrl = configuration["CropService:BaseUrl"] ?? configuration["Reconciliation:CropBaseUrl"];
        if (context?.User.Identity?.IsAuthenticated != true || headers is not { Count: 1 } ||
            !AuthenticationHeaderValue.TryParse(headers.Value[0], out var authorization) ||
            !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            authorization.Parameter is not { } jwt || !Regex.IsMatch(jwt, @"\A[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\z") ||
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var origin) ||
            (origin.Scheme != Uri.UriSchemeHttp && origin.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(origin.UserInfo) ||
            !string.IsNullOrEmpty(origin.Query) || !string.IsNullOrEmpty(origin.Fragment))
            return null;

        var normalizedBase = origin.AbsoluteUri.EndsWith('/') ? origin : new Uri(origin.AbsoluteUri + "/");
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(normalizedBase, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        return request;
    }

    private sealed record AffiliationRow(long Id, long AgronomistId, long PlantationId, DateTime? AffiliatedAt, DateTime? DetachedAt);
}
