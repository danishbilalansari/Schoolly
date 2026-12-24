using Schoolly.BuildingBlocks.Common;

namespace Schoolly.UnitTests;

public class CoreHelpersTests
{
    [Fact]
    public void Cache_keys_are_tenant_and_branch_prefixed()
    {
        var schoolId = Guid.NewGuid();
        var campusId = Guid.NewGuid();

        Assert.Equal($"school:{schoolId}:perm:v1", TenantCacheKeyBuilder.ForSchool(schoolId, "perm", "v1"));
        Assert.Equal($"school:{schoolId}:campus:{campusId}:roster:today", TenantCacheKeyBuilder.ForBranch(schoolId, campusId, "roster", "today"));
    }

    [Fact]
    public void Masks_sensitive_identifiers_keeping_last_four_chars()
    {
        Assert.Equal("*********1234", FieldMasking.MaskIdentifier("4210112341234"));
        Assert.Equal("****", FieldMasking.MaskIdentifier("1234"));
        Assert.Equal(string.Empty, FieldMasking.MaskIdentifier(null));
    }

    [Fact]
    public void System_clock_returns_utc()
    {
        var now = new SystemClock().UtcNow;
        Assert.Equal(TimeSpan.Zero, now.Offset);
    }
}
