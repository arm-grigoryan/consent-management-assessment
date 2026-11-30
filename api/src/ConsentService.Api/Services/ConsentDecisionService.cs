using ConsentService.Api.Common;
using ConsentService.Api.Data;
using ConsentService.Api.Domain;

namespace ConsentService.Api.Services;

public sealed class ConsentDecisionService(IConsentStore consents, IDomainConfigs domains, IClock clock)
{
    public const int ConsentValidityMonths = 12;

    /// <summary>Works out whether to show the banner and which categories are allowed. Null if the domain is unknown.</summary>
    public async Task<ConsentDecision?> DecideAsync(string domainId, string visitorId, CancellationToken ct = default)
    {
        var domain = await domains.FindAsync(domainId, ct);
        if (domain is null)
        {
            return null;
        }

        var record = await consents.FindAsync(domainId, visitorId, ct);
        if (record is null)
        {
            return ConsentDecision.NecessaryOnly(BannerReason.NoConsent);
        }

        if (record.PolicyVersion != domain.PolicyVersion)
        {
            return ConsentDecision.NecessaryOnly(BannerReason.PolicyChanged);
        }

        // v1 imports have no timestamp. We can't tell how old that consent is, so it counts as expired.
        if (record.RecordedAt is not { } recordedAt
            || ConsentDates.HasElapsed(recordedAt, ConsentValidityMonths, clock.UtcNow))
        {
            return ConsentDecision.NecessaryOnly(BannerReason.ConsentExpired);
        }

        var categories = new Dictionary<ConsentCategory, bool>(record.Categories)
        {
            [ConsentCategory.Necessary] = true,
        };
        return new ConsentDecision(false, BannerReason.None, categories);
    }

    /// <summary>Stores the visitor's choice, replacing any earlier one. Returns false if the domain is unknown.</summary>
    public async Task<bool> SaveAsync(
        string domainId,
        string visitorId,
        IReadOnlyDictionary<ConsentCategory, bool> choices,
        CancellationToken ct = default)
    {
        var domain = await domains.FindAsync(domainId, ct);
        if (domain is null)
        {
            return false;
        }

        // Categories the visitor didn't send are refused, so leaving one out withdraws consent for it.
        var categories = Enum.GetValues<ConsentCategory>().ToDictionary(c => c, _ => false);

        foreach (var (category, granted) in choices)
        {
            categories[category] = granted;
        }

        categories[ConsentCategory.Necessary] = true;

        await consents.UpsertAsync(new ConsentRecord
        {
            DomainId = domainId,
            VisitorId = visitorId,
            Categories = categories,
            PolicyVersion = domain.PolicyVersion,
            RecordedAt = clock.UtcNow,
        }, ct);
        return true;
    }
}
