namespace Nuvanta.Application.DTOs;

public sealed record RoleSummaryDto(
    int RoleID,
    string RoleName,
    byte? HierarchyLevel,
    string? DataScope,
    bool IsTechnicalOnly);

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

public sealed record RoleHierarchyNodeDto(
    int RoleID,
    string RoleName,
    byte? HierarchyLevel,
    string? DataScope,
    bool IsTechnicalOnly,
    int? ReportsToRoleID,
    IReadOnlyList<RoleHierarchyNodeDto> Subordinates);

public sealed record PermissionDto(
    int PermissionID,
    string PermissionName,
    string? Description);

public sealed record CreateRoleDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int? CompanyID,
    string RoleName,
    string? Description,
    byte? HierarchyLevel,
    int? ReportsToRoleID,
    bool IsTechnicalOnly = false,
    string? DataScope = null,
    IReadOnlyList<int>? PermissionIds = null);

public sealed record UpdateRoleDto(
    string RoleName,
    string? Description,
    byte? HierarchyLevel,
    int? ReportsToRoleID,
    bool IsTechnicalOnly = false,
    string? DataScope = null);

public sealed record ReplaceRolePermissionsDto(
    IReadOnlyList<int> PermissionIds);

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

public sealed record UpdateUserDto(
    int? BranchID,
    int? DepartmentID,
    int? ManagerUserID,
    string FirstName,
    string LastName,
    string Email);

public sealed record ReplaceUserRolesDto(
    IReadOnlyList<int> RoleIds);

public sealed record AssignManagerDto(
    int? ManagerUserID);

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
