
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ordering.Infrastructure.Data.Extensions
{
    public static class DatabaseExtensions
    {
        public static async Task<WebApplication> InitialiseDatabaseAsync(this WebApplication app)
        {
            var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetService<ApplicationDbContext>()!;
            context.Database.MigrateAsync().GetAwaiter().GetResult();

            await seedAsync(context);

            return app;
        }

        private static async Task seedAsync(ApplicationDbContext context)
        {
            await SeedCustomerAsync(context);
            await SeedProductAsync(context);
            await SeedOrderAndOrderItemAsync(context);

        }
        private static async Task SeedCustomerAsync(ApplicationDbContext context)
        {
            if (!await context.Customer.AnyAsync())
            {
                await context.Customer.AddRangeAsync(InitialData.Customers);
                await context.SaveChangesAsync();
            }
        }
        private static async Task SeedProductAsync(ApplicationDbContext context)
        {
            if (!await context.Product.AnyAsync())
            {
                await context.Product.AddRangeAsync(InitialData.Products);

                await context.SaveChangesAsync();
            }
        }
        private static async Task SeedOrderAndOrderItemAsync(ApplicationDbContext context)
        {
            if (!await context.Order.AnyAsync())
            {
                await context.Order.AddRangeAsync(InitialData.OrdersWithItems);
                await context.SaveChangesAsync();
            }
        }
    }
}
