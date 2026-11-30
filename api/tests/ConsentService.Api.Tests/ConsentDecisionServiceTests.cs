using ConsentService.Api.Domain;
using ConsentService.Api.Services;
using ConsentService.Api.Tests.Fakes;

namespace ConsentService.Api.Tests;

public class ConsentDecisionServiceTests
{
    private const string Domain = InMemoryDomainConfigs.DomainId;

    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static ConsentRecord Record(string visitorId, string policyVersion = InMemoryDomainConfigs.PolicyVersion, bool marketing = true) => new()
    {
        DomainId = Domain,
        VisitorId = visitorId,
        PolicyVersion = policyVersion,
        RecordedAt = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero),
        Categories = new()
        {
            [ConsentCategory.Necessary] = true,
            [ConsentCategory.Preferences] = true,
            [ConsentCategory.Statistics] = true,
            [ConsentCategory.Marketing] = marketing,
        },
    };

    private static ConsentRecord RecordedAt(string visitorId, DateTimeOffset? recordedAt) => new()
    {
        DomainId = Domain,
        VisitorId = visitorId,
        PolicyVersion = InMemoryDomainConfigs.PolicyVersion,
        RecordedAt = recordedAt,
        Categories = new()
        {
            [ConsentCategory.Necessary] = true,
            [ConsentCategory.Marketing] = true,
        },
    };

    private static ConsentDecisionService CreateService(params ConsentRecord[] records) => CreateService(Now, records);

    private static ConsentDecisionService CreateService(DateTimeOffset now, params ConsentRecord[] records) =>
        new(new InMemoryConsentStore(records), new InMemoryDomainConfigs(), new FakeClock(now));

    [Fact]
    public async Task Unknown_domain_returns_null()
    {
        Assert.Null(await CreateService().DecideAsync("unknown-domain", "visitor"));
    }

    [Fact]
    public async Task Visitor_without_consent_sees_banner_and_only_necessary_is_allowed()
    {
        var decision = (await CreateService().DecideAsync(Domain, "new-visitor"))!;

        Assert.True(decision.ShowBanner);
        Assert.Equal(BannerReason.NoConsent, decision.Reason);
        Assert.True(decision.Categories[ConsentCategory.Necessary]);
        Assert.False(decision.Categories[ConsentCategory.Marketing]);
    }

    [Fact]
    public async Task Visitor_with_current_consent_does_not_see_banner()
    {
        var decision = (await CreateService(Record("visitor", marketing: false)).DecideAsync(Domain, "visitor"))!;

        Assert.False(decision.ShowBanner);
        Assert.True(decision.Categories[ConsentCategory.Statistics]);
        Assert.False(decision.Categories[ConsentCategory.Marketing]);
    }

    [Fact]
    public async Task Visitor_is_asked_again_when_the_policy_changes()
    {
        var decision = (await CreateService(Record("visitor", policyVersion: "2024-10")).DecideAsync(Domain, "visitor"))!;

        Assert.True(decision.ShowBanner);
        Assert.Equal(BannerReason.PolicyChanged, decision.Reason);
        Assert.False(decision.Categories[ConsentCategory.Marketing]);
    }

    [Fact]
    public async Task Saving_consent_stores_the_visitors_choice()
    {
        var service = CreateService();

        await service.SaveAsync(Domain, "visitor", new Dictionary<ConsentCategory, bool> { [ConsentCategory.Statistics] = true });

        var decision = (await service.DecideAsync(Domain, "visitor"))!;
        Assert.False(decision.ShowBanner);
        Assert.True(decision.Categories[ConsentCategory.Statistics]);
    }

    // Reproduces SP-1431.
    [Fact]
    public async Task Saving_without_a_category_withdraws_consent_for_it()
    {
        var service = CreateService(Record("visitor", marketing: true));

        await service.SaveAsync(Domain, "visitor", new Dictionary<ConsentCategory, bool> { [ConsentCategory.Statistics] = true });

        Assert.False((await service.DecideAsync(Domain, "visitor"))!.Categories[ConsentCategory.Marketing]);
    }

    [Fact]
    public async Task Visitor_is_not_asked_again_before_consent_is_12_months_old()
    {
        var recordedAt = Now.AddMonths(-12).AddSeconds(1);

        var decision = (await CreateService(RecordedAt("visitor", recordedAt)).DecideAsync(Domain, "visitor"))!;

        Assert.False(decision.ShowBanner);
        Assert.Equal(BannerReason.None, decision.Reason);
    }

    [Fact]
    public async Task Visitor_is_asked_again_once_consent_is_12_months_old()
    {
        var decision = (await CreateService(RecordedAt("visitor", Now.AddMonths(-12))).DecideAsync(Domain, "visitor"))!;

        Assert.True(decision.ShowBanner);
        Assert.Equal(BannerReason.ConsentExpired, decision.Reason);
        Assert.False(decision.Categories[ConsentCategory.Marketing]);
    }

    [Fact]
    public async Task Consent_age_is_counted_in_calendar_months()
    {
        // 2024 is a leap year, so 365 days before 1 March 2024 is 2 March 2023, less than 12 calendar months.
        var now = new DateTimeOffset(2024, 3, 1, 12, 0, 0, TimeSpan.Zero);

        var decision = (await CreateService(now, RecordedAt("visitor", now.AddDays(-365))).DecideAsync(Domain, "visitor"))!;

        Assert.False(decision.ShowBanner);
    }

    [Fact]
    public async Task Visitor_is_asked_again_when_consent_has_no_timestamp()
    {
        var decision = (await CreateService(RecordedAt("visitor", recordedAt: null)).DecideAsync(Domain, "visitor"))!;

        Assert.True(decision.ShowBanner);
        Assert.Equal(BannerReason.ConsentExpired, decision.Reason);
    }

    [Fact]
    public async Task Policy_change_takes_precedence_over_expiry()
    {
        var service = CreateService(Now.AddYears(2), Record("visitor", policyVersion: "2024-10"));

        Assert.Equal(BannerReason.PolicyChanged, (await service.DecideAsync(Domain, "visitor"))!.Reason);
    }

    [Fact]
    public async Task Saving_again_renews_expired_consent()
    {
        var store = new InMemoryConsentStore([RecordedAt("visitor", Now.AddMonths(-18))]);
        var service = new ConsentDecisionService(store, new InMemoryDomainConfigs(), new FakeClock(Now));

        await service.SaveAsync(Domain, "visitor", new Dictionary<ConsentCategory, bool> { [ConsentCategory.Statistics] = true });

        Assert.Equal(Now, (await store.FindAsync(Domain, "visitor"))!.RecordedAt);
        Assert.False((await service.DecideAsync(Domain, "visitor"))!.ShowBanner);
    }
}
