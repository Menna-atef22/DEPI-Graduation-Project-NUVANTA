#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Common.Security;

/// <summary>How far a user's role lets them see inside their own company (company isolation is a separate, stricter check).</summary>
public enum DataScopeLevel
{
    /// <summary>Only the records the user created or is assigned to.</summary>
    Own = 0,
    /// <summary>The records of the user's own department(s).</summary>
    Department = 1,
    /// <summary>Every record of the user's company.</summary>
    Company = 2,
    /// <summary>Every record, including technical data (platform administrator).</summary>
    All = 3
}

/// <summary>The caller's scope, resolved once per request.</summary>
public sealed class DataScope
{
    /// <summary>
    /// Creates the scope of one user.
    /// </summary>
    /// <param name="level">The widest level the user holds.</param>
    /// <param name="userId">The user id.</param>
    /// <param name="departmentIds">The departments the user belongs to.</param>
    /// <param name="permissions">The permission names the user holds.</param>
    public DataScope(DataScopeLevel level, int userId, IReadOnlySet<int> departmentIds, IReadOnlyCollection<string> permissions)
    {
        Level = level; UserId = userId; DepartmentIds = departmentIds; Permissions = permissions;
    }

    public DataScopeLevel Level { get; }
    public int UserId { get; }
    /// <summary>The caller's own department and every department below it.</summary>
    public IReadOnlySet<int> DepartmentIds { get; }
    public IReadOnlyCollection<string> Permissions { get; }

    /// <summary>Company / All scope: every record of the company.</summary>
    public bool SeesWholeCompany => Level >= DataScopeLevel.Company;

    /// <summary>
    /// Checks whether the user holds at least one of the given permissions.
    /// </summary>
    /// <param name="names">Permission names.</param>
    /// <returns><c>true</c> if any of them is held.</returns>
    public bool HasAnyPermission(params string[] names)
        => names.Any(n => Permissions.Contains(n, StringComparer.OrdinalIgnoreCase));

    /// <summary>Is a record with this owner and department inside the caller's scope?</summary>
    public bool Allows(int? ownerUserId, int? departmentId)
    {
        if (SeesWholeCompany) return true;
        if (ownerUserId == UserId) return true;
        return Level == DataScopeLevel.Department && departmentId is { } d && DepartmentIds.Contains(d);
    }
}

/// <summary>Works out the data scope of the signed-in user. It is the single place that decides which records a user may see inside the company; company isolation is a separate, stricter check.</summary>
public interface IDataScopeService
{
    /// <summary>
    /// Gets the data scope of the current user from their roles.
    /// </summary>
    /// <returns>The scope.</returns>
    Task<DataScope> GetAsync(CancellationToken ct = default);
}

/// <summary>
/// Turns the caller's roles into a <see cref="DataScope"/> using <c>Roles.DataScope</c> (All / Company / Department /
/// Warehouse / Own; several roles: the widest wins; a missing or unknown value means Own, the least privilege).
/// There is no warehouse-assignment table, so Warehouse is treated like Department for the records that have a
/// department. Read from the database on each request, so a role change takes effect immediately.
/// </summary>
public sealed class DataScopeService : IDataScopeService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _user;
    private DataScope? _cached;

    /// <summary>Creates the service.</summary>
    public DataScopeService(IUnitOfWork uow, ICurrentUserService user) { _uow = uow; _user = user; }

    /// <inheritdoc />
    public async Task<DataScope> GetAsync(CancellationToken ct = default)
    {
        if (_cached is not null) return _cached;

        var userId = _user.UserId ?? throw new InvalidOperationException("No user in token.");
        var companyId = _user.CompanyId ?? throw new InvalidOperationException("No company in token.");

        var names = _user.Roles;
        var roles = names.Count == 0
            ? new List<Role>()
            : (await _uow.Repository<Role>().FindAsync(r => names.Contains(r.RoleName) && (r.CompanyID == null || r.CompanyID == companyId), ct)).ToList();
        var level = roles.Count == 0 ? DataScopeLevel.Own : roles.Max(r => Map(r.DataScope));

        var departments = new HashSet<int>();
        if (_user.DepartmentId is { } mine)
        {
            var all = await _uow.Repository<Department>().FindAsync(d => d.CompanyID == companyId, ct);
            var queue = new Queue<int>(new[] { mine });
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (!departments.Add(current)) continue;
                foreach (var child in all.Where(d => d.ParentDepartmentID == current)) queue.Enqueue(child.DepartmentID);
            }
        }

        return _cached = new DataScope(level, userId, departments, _user.Permissions);
    }

    internal static DataScopeLevel Map(string? dataScope) => dataScope?.Trim().ToLowerInvariant() switch
    {
        "all" => DataScopeLevel.All,
        "company" => DataScopeLevel.Company,
        "department" or "warehouse" => DataScopeLevel.Department,
        _ => DataScopeLevel.Own,
    };
}
