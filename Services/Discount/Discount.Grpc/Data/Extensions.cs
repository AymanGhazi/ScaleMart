using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data
{
    public static class Extensions
    {
        public static async Task<IApplicationBuilder> UseMigration(this IApplicationBuilder app)
        {
           
            using var scope = app.ApplicationServices.CreateScope();
            using var DbContext = scope.ServiceProvider.GetRequiredService<DiscountContext>();
            {
                await DbContext.Database.MigrateAsync();
                await DiscountGrpcBootstrap.EnsureSeedProductCartPromotionsAsync(DbContext, CancellationToken.None);
                return app;
            }
        }
    }
}
