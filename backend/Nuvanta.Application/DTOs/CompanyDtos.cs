namespace Nuvanta.Application.DTOs;

/// <summary>A company as returned by the API.</summary>
public record CompanyDto(
    int CompanyID,
    string CompanyName,
    string? TaxNumber,
    string? Email,
    string? Phone,
    string? Street,
    string? City,
    string? Country,
    string CurrencyCode,
    bool IsActive,
    DateTime? CreatedAt);

/// <summary>The data needed to create a company.</summary>
public record CreateCompanyDto(
    string CompanyName,
    string CurrencyCode,
    string? TaxNumber,
    string? Email,
    string? Phone,
    string? Street,
    string? City,
    string? Country);
