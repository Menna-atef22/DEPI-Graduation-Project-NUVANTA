using Nuvanta.Application.Authentication;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Infrastructure;

namespace Nuvanta.API.Extensions;

/// <summary>Registers the application services, validators and settings.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers every application service and its settings.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddNuvantaServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is empty. Set it with: " +
                "dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<your connection string>\" --project backend/Nuvanta.API");

        services.AddInfrastructure(connectionString);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IRoleManagementService, RoleManagementService>();
        services.Configure<Nuvanta.Application.Common.EmailSettings>(configuration.GetSection(Nuvanta.Application.Common.EmailSettings.SectionName));
        services.AddScoped<IEmailSender, Nuvanta.Infrastructure.Services.SmtpEmailSender>();
        services.AddScoped<IMasterDataService, MasterDataService>();
        services.AddScoped<IAttachmentService, AttachmentService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<Nuvanta.Application.Common.Security.IDataScopeService, Nuvanta.Application.Common.Security.DataScopeService>();
        services.AddScoped<Nuvanta.Application.Common.Security.IRecordScope, Nuvanta.Application.Common.Security.RecordScope>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IBudgetServices, BudgetService>();
        services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IApprovalRuleService, ApprovalRuleService>();
        services.AddScoped<Nuvanta.Application.Reports.IReportService, Nuvanta.Application.Reports.ReportService>();
        services.AddScoped<Nuvanta.Application.Chat.IChatAssistantService, Nuvanta.Application.Chat.HelpAssistantService>();
        services.AddScoped<Nuvanta.Application.Insights.IInsightsService, Nuvanta.Application.Insights.InsightsService>();
        services.Configure<Nuvanta.Application.Insights.InsightSettings>(configuration.GetSection(Nuvanta.Application.Insights.InsightSettings.SectionName));
        services.Configure<Nuvanta.Application.Common.FinanceSettings>(configuration.GetSection(Nuvanta.Application.Common.FinanceSettings.SectionName));
        services.AddScoped<ILedgerPostingService, LedgerPostingService>();
        services.AddScoped<ISupplierInvoiceService, SupplierInvoiceService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddScoped<ICashService, CashService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        services.AddScoped<IGoodsReceiptService, GoodsReceiptService>();
        services.AddScoped<IInventoryService, InventoryService>();

        return services;
    }

    /// <summary>
    /// Origins allowed to call the API from a browser: <c>Cors:AllowedOrigins</c>. Without it only local development gets the usual
    /// localhost ports; any other environment allows no cross-origin caller (the Docker site shares one origin through nginx).
    /// </summary>
    public static IServiceCollection AddNuvantaCors(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? (environment.IsDevelopment() ? new[] { "http://localhost:5173", "http://localhost:4200", "http://localhost:3000" } : Array.Empty<string>());

        services.AddCors(o => o.AddPolicy("Frontend", p =>
            p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
        return services;
    }
}
