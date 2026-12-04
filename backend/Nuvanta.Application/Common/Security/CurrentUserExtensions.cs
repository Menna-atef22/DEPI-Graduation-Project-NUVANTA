using Nuvanta.Application.Interfaces;

namespace Nuvanta.Application.Common.Security;

public static class CurrentUserExtensions
{
    /// <summary>True when the record belongs to the authenticated user's company (company data-scope check).</summary>
    public static bool IsInCompany(this ICurrentUserService user, int companyId) =>
        user.CompanyId.HasValue && user.CompanyId.Value == companyId;
}
