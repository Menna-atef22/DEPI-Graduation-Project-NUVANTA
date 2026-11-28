namespace Nuvanta.Application.DTOs;

public record DepartmentDto(
    int DepartmentID,
    int CompanyID,
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

public record CreateDepartmentDto(
    int CompanyID,
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

public record UpdateDepartmentDto(
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

public record DepatrtmentMemberDto(
    int UserID,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive);

public record CostCenterDto(
    int CostCenterID,
    int CompanyID,
    string CostCenterName,
    string? Description);

public record PagedResult<T>(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<T> Items);