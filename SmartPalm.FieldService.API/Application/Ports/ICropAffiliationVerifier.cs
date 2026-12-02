namespace SmartPalm.FieldService.Application.Ports;

public interface ICropAffiliationVerifier
{
    Task<long?> FindActiveAffiliationIdAsync(long agronomistId, long plantationId, CancellationToken token);
}
