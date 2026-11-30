using SmartPalm.FieldService.Application.DomainServices;
using SmartPalm.FieldService.Application.Ports;
using SmartPalm.FieldService.Domain.Model.Entities;
using SmartPalm.FieldService.Domain.Repositories;
using SmartPalm.FieldService.Domain.Services;

namespace SmartPalm.FieldService.API.Tests.Domain;

public class FieldAuthorizationServiceTests
{
    [Theory]
    [InlineData("Administrator", false)]
    [InlineData("Agronomist", true)]
    public async Task AuthorizedFieldRoles_DoNotNeedSubscription(string role, bool affiliated)
    {
        var repository = new ProjectionStub { User = new UserProjection { Role = role }, Affiliated = affiliated };
        var service = new FieldAuthorizationService(repository, new FieldAccessPolicy());
        await service.EnsureAgronomistAccessAsync(1, 10, CancellationToken.None);
        await service.EnsureFieldUserAccessAsync(1, 10, CancellationToken.None);
    }

    [Fact]
    public async Task UnaffiliatedAdministrator_CanRegisterIntervention()
    {
        var service = new FieldAuthorizationService(new ProjectionStub { User = new UserProjection { Role = "Administrator" } }, new FieldAccessPolicy());
        await service.EnsureFieldUserAccessAsync(1, 10, CancellationToken.None);
    }

    [Fact]
    public async Task UnaffiliatedAgronomist_IsRejected()
    {
        var service = new FieldAuthorizationService(new ProjectionStub { User = new UserProjection { Role = "Agronomist" } }, new FieldAccessPolicy());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsureAgronomistAccessAsync(1, 10, CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsureFieldUserAccessAsync(1, 10, CancellationToken.None));
    }

    [Fact]
    public async Task GrowerOwner_MustHaveSubscription()
    {
        var user = new UserProjection { Role = "PalmGrower" };
        var service = new FieldAuthorizationService(new ProjectionStub { User = user }, new FieldAccessPolicy());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.EnsureFieldUserAccessAsync(1, 10, CancellationToken.None));
        user.HasActiveSubscription = true;
        await service.EnsureFieldUserAccessAsync(1, 10, CancellationToken.None);
    }

    [Theory]
    [InlineData(99, true, false, false, false, true)]
    [InlineData(1, false, true, false, true, true)]
    [InlineData(1, false, true, false, false, false)]
    [InlineData(1, false, false, true, false, true)]
    [InlineData(2, false, false, true, false, false)]
    public async Task ReadAccess_EnforcesRoleAndPlantation(long id, bool admin, bool agronomist, bool grower, bool affiliated, bool allowed)
    {
        var service = new FieldAuthorizationService(new ProjectionStub { Affiliated = affiliated }, new FieldAccessPolicy());
        if (allowed) await service.EnsurePlantationReadAccessAsync(id, admin, agronomist, grower, 10, CancellationToken.None);
        else await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsurePlantationReadAccessAsync(id, admin, agronomist, grower, 10, CancellationToken.None));
    }

    [Fact]
    public async Task StaleAffiliationProjection_SelfHealsFromCropVerifier()
    {
        var repository = new ProjectionStub { User = new UserProjection { Role = "Agronomist" }, Affiliated = false };
        var verifier = new VerifierStub(42);
        var uow = new UnitOfWorkStub();
        var service = new FieldAuthorizationService(repository, new FieldAccessPolicy(), verifier, uow);

        await service.EnsurePlantationReadAccessAsync(3, false, true, false, 10, CancellationToken.None);

        Assert.NotNull(repository.UpsertedAffiliation);
        Assert.True(repository.UpsertedAffiliation!.Active);
        Assert.Equal(42, repository.UpsertedAffiliation.AffiliationId);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task MissingAffiliationInBothProjectionAndCrop_RemainsRejected()
    {
        var repository = new ProjectionStub { User = new UserProjection { Role = "Agronomist" }, Affiliated = false };
        var verifier = new VerifierStub(null);
        var service = new FieldAuthorizationService(repository, new FieldAccessPolicy(), verifier, new UnitOfWorkStub());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.EnsurePlantationReadAccessAsync(3, false, true, false, 10, CancellationToken.None));
        Assert.Null(repository.UpsertedAffiliation);
    }

    private sealed class VerifierStub(long? affiliationId) : ICropAffiliationVerifier
    {
        public Task<long?> FindActiveAffiliationIdAsync(long agronomistId, long plantationId, CancellationToken token) =>
            Task.FromResult(affiliationId);
    }

    private sealed class UnitOfWorkStub : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken token) { SaveCount++; return Task.FromResult(1); }
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken token) => operation(token);
    }

    private sealed class ProjectionStub : IFieldProjectionRepository
    {
        public UserProjection? User { get; init; }
        public bool Affiliated { get; set; }
        public AgronomistAffiliationProjection? UpsertedAffiliation { get; private set; }
        public Task<UserProjection?> FindUserAsync(long id, CancellationToken token) => Task.FromResult(User);
        public Task<PlantationProjection?> FindPlantationAsync(long id, CancellationToken token) => Task.FromResult<PlantationProjection?>(new PlantationProjection { PlantationId = 10, PalmGrowerId = 1, Active = true });
        public Task<bool> HasAffiliationAsync(long id, long plantationId, CancellationToken token) => Task.FromResult(Affiliated);
        public Task<SectorProjection?> FindSectorAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<AlertProjection?> FindAlertAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<RecommendationProjection?> FindRecommendationAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<UserProjection> GetOrCreateUserAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<PlantationProjection> GetOrCreatePlantationAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<SectorProjection> GetOrCreateSectorAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<AgronomistAffiliationProjection> GetOrCreateAffiliationAsync(long id, long agronomistId, long plantationId, CancellationToken token)
        {
            UpsertedAffiliation = new AgronomistAffiliationProjection { AffiliationId = id, AgronomistId = agronomistId, PlantationId = plantationId };
            Affiliated = true;
            return Task.FromResult(UpsertedAffiliation);
        }
        public Task<IReadOnlyList<AgronomistAffiliationProjection>> ListAffiliationsAsync(long agronomistId, long plantationId, CancellationToken token) => throw new NotSupportedException();
        public Task<AlertProjection> GetOrCreateAlertAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<RecommendationProjection> GetOrCreateRecommendationAsync(long id, CancellationToken token) => throw new NotSupportedException();
    }
}
