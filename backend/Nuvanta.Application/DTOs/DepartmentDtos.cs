namespace Nuvanta.Application.DTOs;

/// <summary>A department as returned by the API.</summary>
public record DepartmentDto(
    int DepartmentID,
    int CompanyID,
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

/// <summary>The data needed to create a department.</summary>
public record CreateDepartmentDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

/// <summary>The data that can be changed on a department.</summary>
public record UpdateDepartmentDto(
    int? BranchID,
    int? ParentDepartmentID,
    string DepartmentName,
    string? Description);

/// <summary>A member of a department.</summary>
public record DepatrtmentMemberDto(
    int UserID,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive);

/// <summary>A cost center as returned by the API.</summary>
public record CostCenterDto(
    int CostCenterID,
    int CompanyID,
    int? DepartmentID,
    string CostCenterName,
    string? Description);

