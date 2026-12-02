using iExam.Modules.Monitoring.Application;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class MonitoringScopeTests
{
    [Fact]
    public void Board_scope_applies_no_institution_filter()
    {
        var (filter, ids) = MonitoringQueries.BuildInstitutionFilter(null, "reg.InstitutionId");
        filter.ShouldBe(string.Empty);
        ids.ShouldBeNull();
    }

    [Fact]
    public void Scoped_caller_with_no_institutions_denies_all_rows()
    {
        var (filter, ids) = MonitoringQueries.BuildInstitutionFilter([], "reg.InstitutionId");
        filter.ShouldBe(" AND 1 = 0");
        ids.ShouldBeNull();
    }

    [Fact]
    public void Scoped_caller_filters_to_its_institutions()
    {
        var (filter, ids) = MonitoringQueries.BuildInstitutionFilter([10L, 20L], "r.InstitutionId");
        filter.ShouldBe(" AND r.InstitutionId IN @instIds");
        ids.ShouldBe([10L, 20L]);
    }
}
