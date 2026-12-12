namespace Nuvanta.Application.DTOs;

/// <summary>The short description of a role.</summary>
public sealed record RoleSummaryDto(
    int RoleID,
    string RoleName,
    byte? HierarchyLevel,
    string? DataScope,
    bool IsTechnicalOnly);

/// <summary>A role with its level, parent and permissions.</summary>
public sealed record RoleDetailDto(
    int RoleID,
    int? CompanyID,
    string RoleName,
    string? Description,
    byte? HierarchyLevel,
    int? ReportsToRoleID,
    string? ReportsToRoleName,
    bool IsTechnicalOnly,
    string? DataScope,
    IReadOnlyList<string> Permissions);

/// <summary>A role in the hierarchy tree, with the roles below it.</summary>
public sealed record RoleHierarchyNodeDto(
    int RoleID,
    string RoleName,
    byte? HierarchyLevel,
    string? DataScope,
    bool IsTechnicalOnly,
    int? ReportsToRoleID,
    IReadOnlyList<RoleHierarchyNodeDto> Subordinates);

/// <summary>A permission that can be granted to roles.</summary>
public sealed record PermissionDto(
    int PermissionID,
    string PermissionName,
    string? Description);

/// <summary>The data needed to create a role.</summary>
public sealed record CreateRoleDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int? CompanyID,
    string RoleName,
    string? Description,
    byte? HierarchyLevel,
    int? ReportsToRoleID,
    bool IsTechnicalOnly = false,
    string? DataScope = null,
    IReadOnlyList<int>? PermissionIds = null);

/// <summary>The data that can be changed on a role.</summary>
public sealed record UpdateRoleDto(
    string RoleName,
    string? Description,
    byte? HierarchyLevel,
    int? ReportsToRoleID,
    bool IsTechnicalOnly = false,
    string? DataScope = null);

/// <summary>The full list of permissions a role should have after the change.</summary>
public sealed record ReplaceRolePermissionsDto(
    IReadOnlyList<int> PermissionIds);

/// <summary>A user as shown in lists.</summary>
public sealed record UserListItemDto(
    int UserID,
    int CompanyID,
    int? BranchID,
    int? DepartmentID,
    string? DepartmentName,
    int? ManagerUserID,
    string? ManagerName,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    DateTime? LastLoginAt,
    IReadOnlyList<RoleSummaryDto> Roles);

/// <summary>A user with roles, department and manager.</summary>
public sealed record UserDetailDto(
    int UserID,
    int CompanyID,
    int? BranchID,
    int? DepartmentID,
    string? DepartmentName,
    int? ManagerUserID,
    string? ManagerName,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    DateTime? CreatedAt,
    DateTime? UpdatedAt,
    DateTime? LastLoginAt,
    IReadOnlyList<RoleSummaryDto> Roles,
    IReadOnlyList<string> Permissions);

/// <summary>The data needed to create a user.</summary>
public sealed record CreateUserDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
    int? BranchID,
    int? DepartmentID,
    int? ManagerUserID,
    string FirstName,
    string LastName,
    string Email,
    string Password,
    IReadOnlyList<int> RoleIds);

/// <summary>The data that can be changed on a user.</summary>
public sealed record UpdateUserDto(
    int? BranchID,
    int? DepartmentID,
    int? ManagerUserID,
    string FirstName,
    string LastName,
    string Email);

/// <summary>The full list of roles a user should have after the change.</summary>
public sealed record ReplaceUserRolesDto(
    IReadOnlyList<int> RoleIds);

/// <summary>The manager a user should report to.</summary>
public sealed record AssignManagerDto(
    int? ManagerUserID);

/// <summary>A person in the reporting tree, with the people who report to them.</summary>
public sealed record OrgHierarchyNodeDto(
    int UserID,
    string FullName,
    string Email,
    int? DepartmentID,
    string? DepartmentName,
    int? ManagerUserID,
    bool IsActive,
    IReadOnlyList<RoleSummaryDto> Roles,
    IReadOnlyList<OrgHierarchyNodeDto> DirectReports);
