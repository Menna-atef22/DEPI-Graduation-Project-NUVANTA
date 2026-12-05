using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.UnitTests;

public class HierarchyServicesTests
{
    [Fact]
    public async Task AssignManager_Rejects_Self_And_Circular_Chains()
    {
        var (uow, store) = CreateSeededUow();
        var service = new UserManagementService(uow, new PasswordHasher<User>(), new FakeCurrentUser { CompanyId = 1 }, Nuvanta.UnitTests.TestSupport.Scopes.WholeCompany());

        // Self-manager
        var selfResult = await service.AssignManagerAsync(2, new AssignManagerDto(2));
        Assert.False(selfResult.IsSuccess);
        Assert.Equal("SELF_MANAGER", selfResult.ErrorCode);

        // User 1 (CEO) -> User 2 (Manager) -> User 3 (Employee). Assigning User 1's manager to User 3 creates a cycle.
        var cycleResult = await service.AssignManagerAsync(1, new AssignManagerDto(3));
        Assert.False(cycleResult.IsSuccess);
        Assert.Equal("HIERARCHY_CYCLE", cycleResult.ErrorCode);

        // Inactive user cannot be manager
        store.Users.First(u => u.UserID == 4).IsActive = false;
        var inactiveResult = await service.AssignManagerAsync(3, new AssignManagerDto(4));
        Assert.False(inactiveResult.IsSuccess);
        Assert.Equal("INVALID_MANAGER", inactiveResult.ErrorCode);
    }

    [Fact]
    public async Task GetSubordinates_And_OrgHierarchy_Build_Expected_Tree()
    {
        var (uow, _) = CreateSeededUow();
        var service = new UserManagementService(uow, new PasswordHasher<User>(), new FakeCurrentUser { CompanyId = 1 }, Nuvanta.UnitTests.TestSupport.Scopes.WholeCompany());

        var directOnly = await service.GetSubordinatesAsync(1, includeIndirect: false);
        Assert.True(directOnly.IsSuccess);
        Assert.Single(directOnly.Value!);
        Assert.Equal(2, directOnly.Value![0].UserID);

        var allSubordinates = await service.GetSubordinatesAsync(1, includeIndirect: true);
        Assert.True(allSubordinates.IsSuccess);
        Assert.Equal(3, allSubordinates.Value!.Count); // users 2, 3, 4

        var tree = await service.GetOrgHierarchyAsync(1);
        Assert.Single(tree);
        Assert.Equal(1, tree[0].UserID);
        Assert.Single(tree[0].DirectReports);
        Assert.Equal(2, tree[0].DirectReports[0].DirectReports.Count);
    }

    [Fact]
    public async Task ReplaceRoles_Blocks_Privilege_Escalation_For_NonAdmin_Caller()
    {
        var (uow, _) = CreateSeededUow();
        var caller = new FakeCurrentUser
        {
            IsAuthenticated = true,
            UserId = 2,
            CompanyId = 1,
            Roles = new[] { "Finance Manager" } // L3
        };
        var service = new UserManagementService(uow, new PasswordHasher<User>(), caller, Nuvanta.UnitTests.TestSupport.Scopes.WholeCompany());

        // Attempting to assign L1 CEO role (RoleID=2) from L3 Finance Manager caller must be Forbidden
        var result = await service.ReplaceRolesAsync(3, new ReplaceUserRolesDto(new[] { 2 }));
        Assert.False(result.IsSuccess);
        Assert.Equal("FORBIDDEN", result.ErrorCode);

        // Attempting to assign L0 technical role (RoleID=1) must also be Forbidden
        var adminResult = await service.ReplaceRolesAsync(3, new ReplaceUserRolesDto(new[] { 1 }));
        Assert.False(adminResult.IsSuccess);
        Assert.Equal("FORBIDDEN", adminResult.ErrorCode);

        // Assigning L5 Employee role (RoleID=4) succeeds
        var allowedResult = await service.ReplaceRolesAsync(3, new ReplaceUserRolesDto(new[] { 4 }));
        Assert.True(allowedResult.IsSuccess);
    }

    [Fact]
    public async Task RoleManagement_Validates_Level_Scope_And_Cycles()
    {
        var (uow, _) = CreateSeededUow();
        var service = new RoleManagementService(uow, AdminCaller());

        var badLevel = await service.CreateRoleAsync(new CreateRoleDto(1, "Invalid", null, 6, null));
        Assert.False(badLevel.IsSuccess);
        Assert.Equal("VALIDATION_ERROR", badLevel.ErrorCode);

        var badScope = await service.CreateRoleAsync(new CreateRoleDto(1, "BadScope", null, 4, null, false, "GlobalInvalid"));
        Assert.False(badScope.IsSuccess);
        Assert.Equal("VALIDATION_ERROR", badScope.ErrorCode);

        // Role 2 (CEO) -> Role 3 (Finance Manager). Updating Role 2 to report to Role 3 creates a cycle.
        var cycle = await service.UpdateRoleAsync(2, new UpdateRoleDto("CEO", null, 1, 3, false, "Company"));
        Assert.False(cycle.IsSuccess);
        Assert.Equal("HIERARCHY_CYCLE", cycle.ErrorCode);
    }

    private static FakeCurrentUser AdminCaller() => new()
    {
        IsAuthenticated = true, UserId = 99, CompanyId = 1, Roles = new[] { "Platform Administrator" }
    };

    private static FakeCurrentUser FinanceManagerCaller(params string[] permissions) => new()
    {
        IsAuthenticated = true, UserId = 2, CompanyId = 1, Roles = new[] { "Finance Manager" }, Permissions = permissions
    };

    [Fact]
    public async Task ReplaceRolePermissions_Cannot_Grant_Permissions_The_Caller_Does_Not_Hold()
    {
        var (uow, store) = CreateSeededUow();
        store.Permissions.Add(new Permission { PermissionID = 2, PermissionName = "Budget.Approve" });
        var service = new RoleManagementService(uow, FinanceManagerCaller("Roles.Manage", "Request.View"));

        var denied = await service.ReplaceRolePermissionsAsync(4, new ReplaceRolePermissionsDto(new[] { 1, 2 }));
        Assert.False(denied.IsSuccess);
        Assert.Equal("FORBIDDEN", denied.ErrorCode);

        var kept = await service.ReplaceRolePermissionsAsync(4, new ReplaceRolePermissionsDto(new[] { 1 }));
        Assert.True(kept.IsSuccess);
    }

    [Fact]
    public async Task UpdateRole_Cannot_Modify_A_Role_Above_The_Callers_Level()
    {
        var (uow, _) = CreateSeededUow();
        var service = new RoleManagementService(uow, FinanceManagerCaller("Roles.Manage"));

        var result = await service.UpdateRoleAsync(2, new UpdateRoleDto("CEO", null, 1, null, false, "Company"));
        Assert.False(result.IsSuccess);
        Assert.Equal("FORBIDDEN", result.ErrorCode);
    }

    [Fact]
    public async Task CreateRole_Cannot_Define_A_Role_Above_The_Callers_Level()
    {
        var (uow, _) = CreateSeededUow();
        var service = new RoleManagementService(uow, FinanceManagerCaller("Roles.Manage"));

        var result = await service.CreateRoleAsync(new CreateRoleDto(1, "Shadow CEO", null, 1, null));
        Assert.False(result.IsSuccess);
        Assert.Equal("FORBIDDEN", result.ErrorCode);
    }

    [Fact]
    public async Task Roles_And_Users_Of_Another_Company_Are_Not_Found()
    {
        var (uow, store) = CreateSeededUow();
        store.Roles.Add(new Role { RoleID = 50, CompanyID = 2, RoleName = "Foreign", HierarchyLevel = 5 });
        store.Users.Add(new User { UserID = 60, CompanyID = 2, FirstName = "Eve", LastName = "Other", Email = "eve@other.com", IsActive = true });

        var roles = new RoleManagementService(uow, AdminCaller());
        Assert.Null(await roles.GetRoleByIdAsync(50));
        var update = await roles.UpdateRoleAsync(50, new UpdateRoleDto("Foreign", null, 5, null, false, "Own"));
        Assert.Equal("NOT_FOUND", update.ErrorCode);

        var users = new UserManagementService(uow, new PasswordHasher<User>(), AdminCaller(), Nuvanta.UnitTests.TestSupport.Scopes.WholeCompany());
        Assert.Null(await users.GetByIdAsync(60));
        var deactivate = await users.SetActiveAsync(60, false);
        Assert.Equal("NOT_FOUND", deactivate.ErrorCode);
    }

    private static (InMemoryUnitOfWork Uow, InMemoryStore Store) CreateSeededUow()
    {
        var store = new InMemoryStore();
        store.Companies.Add(new Company { CompanyID = 1, CompanyName = "Advanced Tech", CurrencyCode = "SAR", IsActive = true });
        store.Departments.Add(new Department { DepartmentID = 1, CompanyID = 1, DepartmentName = "Finance" });

        var rAdmin = new Role { RoleID = 1, CompanyID = 1, RoleName = "Platform Administrator", HierarchyLevel = 0, IsTechnicalOnly = true, DataScope = "All" };
        var rCeo = new Role { RoleID = 2, CompanyID = 1, RoleName = "CEO", HierarchyLevel = 1, DataScope = "Company" };
        var rFinMgr = new Role { RoleID = 3, CompanyID = 1, RoleName = "Finance Manager", HierarchyLevel = 3, ReportsToRoleID = 2, ReportsToRole = rCeo, DataScope = "Department" };
        var rEmp = new Role { RoleID = 4, CompanyID = 1, RoleName = "Employee", HierarchyLevel = 5, DataScope = "Own" };
        store.Roles.AddRange(new[] { rAdmin, rCeo, rFinMgr, rEmp });

        var pView = new Permission { PermissionID = 1, PermissionName = "Request.View" };
        store.Permissions.Add(pView);
        store.RolePermissions.Add(new RolePermission { RoleID = 4, PermissionID = 1, Role = rEmp, Permission = pView });

        var u1 = new User { UserID = 1, CompanyID = 1, DepartmentID = 1, FirstName = "Karim", LastName = "CEO", Email = "ceo@test.com", IsActive = true };
        var u2 = new User { UserID = 2, CompanyID = 1, DepartmentID = 1, ManagerUserID = 1, ManagerUser = u1, FirstName = "Khaled", LastName = "Manager", Email = "mgr@test.com", IsActive = true };
        var u3 = new User { UserID = 3, CompanyID = 1, DepartmentID = 1, ManagerUserID = 2, ManagerUser = u2, FirstName = "Dina", LastName = "Accountant", Email = "acc@test.com", IsActive = true };
        var u4 = new User { UserID = 4, CompanyID = 1, DepartmentID = 1, ManagerUserID = 2, ManagerUser = u2, FirstName = "Ziad", LastName = "Emp", Email = "emp@test.com", IsActive = true };
        store.Users.AddRange(new[] { u1, u2, u3, u4 });

        store.UserRoles.AddRange(new[]
        {
            new UserRole { UserID = 1, RoleID = 2, User = u1, Role = rCeo },
            new UserRole { UserID = 2, RoleID = 3, User = u2, Role = rFinMgr },
            new UserRole { UserID = 3, RoleID = 4, User = u3, Role = rEmp }
        });

        return (new InMemoryUnitOfWork(store), store);
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public int? UserId { get; set; }
        public int? CompanyId { get; set; }
        public int? BranchId { get; set; }
        public int? DepartmentId { get; set; }
        public string? Email { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> Permissions { get; set; } = Array.Empty<string>();
        public bool IsAuthenticated { get; set; }
        public string? IpAddress { get; set; }
        public string? CorrelationId { get; set; }
    }

    private sealed class InMemoryStore
    {
        public List<Company> Companies { get; } = new();
        public List<Branch> Branches { get; } = new();
        public List<Department> Departments { get; } = new();
        public List<User> Users { get; } = new();
        public List<Role> Roles { get; } = new();
        public List<UserRole> UserRoles { get; } = new();
        public List<Permission> Permissions { get; } = new();
        public List<RolePermission> RolePermissions { get; } = new();

        public IList<T> GetList<T>() where T : class
        {
            if (typeof(T) == typeof(Company)) return (IList<T>)Companies;
            if (typeof(T) == typeof(Branch)) return (IList<T>)Branches;
            if (typeof(T) == typeof(Department)) return (IList<T>)Departments;
            if (typeof(T) == typeof(User)) return (IList<T>)Users;
            if (typeof(T) == typeof(Role)) return (IList<T>)Roles;
            if (typeof(T) == typeof(UserRole)) return (IList<T>)UserRoles;
            if (typeof(T) == typeof(Permission)) return (IList<T>)Permissions;
            if (typeof(T) == typeof(RolePermission)) return (IList<T>)RolePermissions;
            throw new NotSupportedException($"Unsupported entity type: {typeof(T).Name}");
        }
    }

    private sealed class InMemoryUnitOfWork : IUnitOfWork
    {
        private readonly InMemoryStore _store;
        public InMemoryUnitOfWork(InMemoryStore store) => _store = store;

        public IGenericRepository<T> Repository<T>() where T : class => new InMemoryRepo<T>(_store);
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(1);
        public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default) => action();
    }

    private sealed class InMemoryRepo<T> : IGenericRepository<T> where T : class
    {
        private readonly InMemoryStore _store;
        private readonly IList<T> _list;

        public InMemoryRepo(InMemoryStore store)
        {
            _store = store;
            _list = store.GetList<T>();
        }

        public Task<T?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            if (typeof(T) == typeof(User))
                return Task.FromResult(_store.Users.FirstOrDefault(u => u.UserID == id) as T);
            if (typeof(T) == typeof(Role))
                return Task.FromResult(_store.Roles.FirstOrDefault(r => r.RoleID == id) as T);
            return Task.FromResult<T?>(null);
        }

        public Task<T?> GetByKeysAsync(object[] keyValues, CancellationToken ct = default)
        {
            if (typeof(T) == typeof(UserRole) && keyValues.Length == 2)
                return Task.FromResult(_store.UserRoles.FirstOrDefault(ur => ur.UserID == (int)keyValues[0] && ur.RoleID == (int)keyValues[1]) as T);
            if (typeof(T) == typeof(RolePermission) && keyValues.Length == 2)
                return Task.FromResult(_store.RolePermissions.FirstOrDefault(rp => rp.RoleID == (int)keyValues[0] && rp.PermissionID == (int)keyValues[1]) as T);
            return Task.FromResult<T?>(null);
        }

        public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<T>>(_list.ToList());

        public Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default, params Expression<Func<T, object?>>[] includes)
            => Task.FromResult<IReadOnlyList<T>>(_list.Where(predicate.Compile()).ToList());

        public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default, params Expression<Func<T, object?>>[] includes)
            => Task.FromResult(_list.FirstOrDefault(predicate.Compile()));

        public Task<PageOf<T>> GetPageAsync(Expression<Func<T, bool>> predicate, Func<IQueryable<T>, IOrderedQueryable<T>> order, int page, int pageSize, CancellationToken ct = default)
        {
            var filtered = _list.Where(predicate.Compile()).AsQueryable();
            return Task.FromResult(new PageOf<T>(order(filtered).Skip((page - 1) * pageSize).Take(pageSize).ToList(), filtered.Count()));
        }

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
            => Task.FromResult(_list.Any(predicate.Compile()));

        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
            => Task.FromResult(predicate is null ? _list.Count : _list.Count(predicate.Compile()));

        public Task AddAsync(T entity, CancellationToken ct = default)
        {
            if (entity is User u && u.UserID == 0)
                u.UserID = _store.Users.Count == 0 ? 1 : _store.Users.Max(x => x.UserID) + 1;
            if (entity is Role r && r.RoleID == 0)
                r.RoleID = _store.Roles.Count == 0 ? 1 : _store.Roles.Max(x => x.RoleID) + 1;
            if (entity is UserRole ur && ur.Role is null)
                ur.Role = _store.Roles.First(x => x.RoleID == ur.RoleID);
            if (entity is RolePermission rp && rp.Permission is null)
                rp.Permission = _store.Permissions.First(x => x.PermissionID == rp.PermissionID);

            _list.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default)
        {
            foreach (var e in entities) _list.Add(e);
            return Task.CompletedTask;
        }

        public void Update(T entity) { }
        public void Remove(T entity) => _list.Remove(entity);
    }
}
