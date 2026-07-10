using FinSight.Core.Abstractions;
using FinSight.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFinSightData(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(connectionString));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISecurityRepository, SecurityRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IPaymentLinkRepository, PaymentLinkRepository>();
        services.AddScoped<IAssetRepository, AssetRepository>();
        services.AddScoped<IEstimateCustomEntryRepository, EstimateCustomEntryRepository>();
        return services;
    }
}
