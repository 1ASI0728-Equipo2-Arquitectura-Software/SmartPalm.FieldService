using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartPalm.FieldService.Application.DomainServices;
using SmartPalm.FieldService.Application.Ports;
using SmartPalm.FieldService.Application.QueryServices;
using SmartPalm.FieldService.Domain.Model.Aggregates;
using SmartPalm.FieldService.Domain.Model.Entities;
using SmartPalm.FieldService.Domain.Model.ValueObjects;
using SmartPalm.FieldService.Domain.Repositories;
using SmartPalm.FieldService.Domain.Services;
using SmartPalm.FieldService.Interfaces.REST.Controllers;

namespace SmartPalm.FieldService.API.Tests.Domain;

public class ReportDraftTests
{
    [Theory]
    [InlineData("PalmGrower")]
    public async Task ReportDraft_RejectsOtherRolesBeforeAccessingData(string role)
    {
        var controller = new ReportDraftController(null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim("sub", "77"), new Claim("role", role)], "test"))
                }
            }
        };
        Assert.IsType<ForbidResult>(await controller.GenerateReportDraft(123L, CancellationToken.None));
    }

    [Fact]
    public async Task ReportDraftService_SelfHealsStaleAffiliationViaFieldAuthorizationService()
    {
        var visit = new FieldVisit(1, 3, new DateOnly(2026, 11, 30), "Check moisture");
        visit.Start();
        visit.Complete(true);
        var projections = new ProjectionStub();
        var auth = new FieldAuthorizationService(projections, new FieldAccessPolicy(), new VerifierStub(1));
        var service = new ReportDraftService(
            new VisitRepoStub(visit),
            projections,
            new EvidenceRepoStub(),
            new ProviderStub(),
            new MoistureStub(),
            auth);

        var draft = await service.GenerateAsync(3, 1, CancellationToken.None);

        Assert.Equal("Draft Title", draft.Title);
        Assert.True(projections.Affiliated);
    }

    private sealed class VisitRepoStub(FieldVisit visit) : IFieldVisitRepository
    {
        public void Add(FieldVisit v) => throw new NotSupportedException();
        public Task<FieldVisit?> FindAsync(long id, CancellationToken t) => Task.FromResult<FieldVisit?>(visit);
        public Task<IReadOnlyList<FieldVisit>> ListAsync(long? a, long? p, VisitStatus? s, DateOnly? f, DateOnly? to, CancellationToken t) => throw new NotSupportedException();
        public void Remove(FieldVisit v) => throw new NotSupportedException();
    }

    private sealed class EvidenceRepoStub : IReportDraftEvidenceRepository
    {
        public Task<IReadOnlyList<ReportDraftSource>> ListAsync(long v, long p, int l, int d, CancellationToken t) =>
            Task.FromResult<IReadOnlyList<ReportDraftSource>>([new(10, 1, 1, DateTime.UtcNow, "Observed dry soil")]);
    }

    private sealed class ProviderStub : IReportDraftProvider
    {
        public Task<ReportDraftContent> GenerateAsync(IReadOnlyList<ReportDraftSource> e, IReadOnlyList<ReportSoilMoistureContext> m, CancellationToken t) =>
            Task.FromResult(new ReportDraftContent("Draft Title", [new(1, "Observed dry soil", [10])], ["Check irrigation"], ["Verify tomorrow"]));
    }

    private sealed class MoistureStub : ISoilMoistureReader
    {
        public Task<SoilMoistureReadResult> GetAsync(long p, long s, DateTimeOffset f, DateTimeOffset to, CancellationToken t) =>
            Task.FromResult(new SoilMoistureReadResult(false, []));
        public Task<SoilMoistureThresholdResult> GetThresholdAsync(SoilMoistureInstrument i, CancellationToken t) =>
            Task.FromResult(new SoilMoistureThresholdResult(SoilMoistureThresholdStatus.Unavailable));
    }

    private sealed class VerifierStub(long? id) : ICropAffiliationVerifier
    {
        public Task<long?> FindActiveAffiliationIdAsync(long a, long p, CancellationToken t) => Task.FromResult(id);
    }

    private sealed class ProjectionStub : IFieldProjectionRepository
    {
        public bool Affiliated { get; private set; }
        public Task<UserProjection?> FindUserAsync(long id, CancellationToken t) => Task.FromResult<UserProjection?>(new UserProjection { UserId = id, Role = "Agronomist" });
        public Task<PlantationProjection?> FindPlantationAsync(long id, CancellationToken t) => Task.FromResult<PlantationProjection?>(new PlantationProjection { PlantationId = id, PalmGrowerId = 4, Active = true });
        public Task<bool> HasAffiliationAsync(long a, long p, CancellationToken t) => Task.FromResult(Affiliated);
        public Task<AgronomistAffiliationProjection> GetOrCreateAffiliationAsync(long id, long a, long p, CancellationToken t)
        {
            Affiliated = true;
            return Task.FromResult(new AgronomistAffiliationProjection { AffiliationId = id, AgronomistId = a, PlantationId = p });
        }
        public Task<SectorProjection?> FindSectorAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<AlertProjection?> FindAlertAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<RecommendationProjection?> FindRecommendationAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<UserProjection> GetOrCreateUserAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<PlantationProjection> GetOrCreatePlantationAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<SectorProjection> GetOrCreateSectorAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<IReadOnlyList<AgronomistAffiliationProjection>> ListAffiliationsAsync(long a, long p, CancellationToken t) => throw new NotSupportedException();
        public Task<AlertProjection> GetOrCreateAlertAsync(long id, CancellationToken t) => throw new NotSupportedException();
        public Task<RecommendationProjection> GetOrCreateRecommendationAsync(long id, CancellationToken t) => throw new NotSupportedException();
    }
}
