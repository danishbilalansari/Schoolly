namespace Schoolly.BuildingBlocks.Tenancy;

public sealed class TenantContext : ITenantContext
{
    private readonly List<Guid> _campusIds = [];

    public Guid? SchoolId { get; private set; }
    public Guid? UserId { get; private set; }
    public bool AllCampuses { get; private set; }
    public IReadOnlyList<Guid> CampusIds => _campusIds;

    public bool IsResolved => SchoolId.HasValue && UserId.HasValue;

    public string CampusScopeValue
    {
        get
        {
            if (!IsResolved)
            {
                return string.Empty;
            }

            if (AllCampuses)
            {
                return "all";
            }

            return _campusIds.Count == 0
                ? string.Empty
                : string.Join(',', _campusIds);
        }
    }

    public void Set(Guid schoolId, Guid userId, bool allCampuses, IEnumerable<Guid>? campusIds = null)
    {
        SchoolId = schoolId;
        UserId = userId;
        AllCampuses = allCampuses;
        _campusIds.Clear();

        if (!allCampuses && campusIds is not null)
        {
            _campusIds.AddRange(campusIds.Distinct());
        }
    }

    public void Clear()
    {
        SchoolId = null;
        UserId = null;
        AllCampuses = false;
        _campusIds.Clear();
    }
}
