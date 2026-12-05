namespace Nuvanta.Application.DTOs;

public record DepartmentDto(
    int DepartmentID,
    int CompanyID,
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

public record CreateDepartmentDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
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
    int? DepartmentID,
    string CostCenterName,
    string? Description);

