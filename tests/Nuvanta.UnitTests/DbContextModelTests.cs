using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Nuvanta.Infrastructure.Persistence;

namespace Nuvanta.UnitTests;

/// <summary>Validates the EF model without needing a running SQL Server.</summary>
public class DbContextModelTests
{
    private static IModel BuildModel()
    {
        var options = new DbContextOptionsBuilder<NuvantaDbContext>()
            .UseSqlServer("Server=.;Database=nuvanta;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var db = new NuvantaDbContext(options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void Model_Contains_All_43_Tables()
        => Assert.Equal(43, BuildModel().GetEntityTypes().Count());

    [Fact]
    public void Hierarchy_Columns_And_Self_References_Are_Mapped()
    {
        var model = BuildModel();

        var userType = model.FindEntityType("Nuvanta.Domain.Entities.User");
        Assert.NotNull(userType);
        Assert.NotNull(userType.FindProperty("ManagerUserID"));
        Assert.NotNull(userType.FindNavigation("ManagerUser"));

        var roleType = model.FindEntityType("Nuvanta.Domain.Entities.Role");
        Assert.NotNull(roleType);
        Assert.NotNull(roleType.FindProperty("HierarchyLevel"));
        Assert.NotNull(roleType.FindProperty("ReportsToRoleID"));
        Assert.NotNull(roleType.FindProperty("IsTechnicalOnly"));
        Assert.NotNull(roleType.FindProperty("DataScope"));
        Assert.NotNull(roleType.FindNavigation("ReportsToRole"));
    }

    [Fact]
    public void Tables_With_Triggers_Are_Declared()
    {
        var withTriggers = BuildModel().GetEntityTypes()
            .Where(e => e.GetDeclaredTriggers().Any())
            .Select(e => e.GetTableName()!)
            .ToHashSet();

        var expected = new HashSet<string>
    {
        "BudgetTransfers", "Budgets", "InventoryBalances",
        "LedgerEntries", "PurchaseRequests", "Users"
    };

        Assert.True(expected.SetEquals(withTriggers));
    }
}
