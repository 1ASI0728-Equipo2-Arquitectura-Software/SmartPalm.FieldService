using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SmartPalm.FieldService.Infrastructure.ExternalServices;

namespace SmartPalm.FieldService.API.Tests.Domain;

public class CropAffiliationVerifierTests
{
    [Fact]
    public async Task QueriesPlantationAffiliationsEndpointAndMatchesActiveRow()
    {
        Uri? requestedUri = null;
        var handler = new StubHandler(req =>
        {
            requestedUri = req.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """[{"id":1,"agronomistId":3,"plantationId":1,"affiliatedAt":"2026-11-30T09:53:58.610517Z","detachedAt":null},{"id":2,"agronomistId":3,"plantationId":2,"affiliatedAt":"2026-11-30T06:29:25.264984Z","detachedAt":"2026-11-30T08:00:00Z"}]""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var verifier = CreateVerifier(handler);
        var activeId = await verifier.FindActiveAffiliationIdAsync(3, 1, CancellationToken.None);
        var detachedId = await verifier.FindActiveAffiliationIdAsync(3, 2, CancellationToken.None);

        Assert.Equal("http://crop-api:8080/api/v1/agronomists/3/plantation-affiliations", requestedUri?.AbsoluteUri);
        Assert.Equal(1, activeId);
        Assert.Null(detachedId);
    }

    private static CropAffiliationVerifier CreateVerifier(HttpMessageHandler handler)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "3")], "Bearer"))
        };
        httpContext.Request.Headers.Authorization = "Bearer header.payload.signature";
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["CropService:BaseUrl"] = "http://crop-api:8080" })
            .Build();
        return new CropAffiliationVerifier(new FactoryStub(handler), config, accessor, NullLogger<CropAffiliationVerifier>.Instance);
    }

    private sealed class FactoryStub(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
