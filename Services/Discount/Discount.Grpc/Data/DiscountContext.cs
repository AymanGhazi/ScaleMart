using Discount.Grpc.Models;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data
{
    public class DiscountContext : DbContext
    {
        public DbSet<Coupon> Coupons { get; set; } = default!;
        public DbSet<CartPromotion> CartPromotions { get; set; } = default!;

        public DiscountContext(DbContextOptions<DiscountContext> options) :base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Coupon>().HasData(
                new Coupon
                {
                    Id = 1,
                    ProductName = "IPhone X",
                    Description = "IPhone Discount",
                    Amount = 60
                },
                new Coupon
                {
                    Id = 2,
                    ProductName = "Samsung S20",
                    Description = "Samsung Discount",
                    Amount = 50
                }
            );

            modelBuilder.Entity<CartPromotion>(entity =>
            {
                entity.HasIndex(x => x.Code).IsUnique();

                entity.HasIndex(x => x.CouponId).IsUnique();

                entity.HasOne(x => x.Coupon)
                    .WithMany()
                    .HasForeignKey(x => x.CouponId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasData(
                    new CartPromotion { Id = 1001, Code = "SAVE10", PercentOff = 10, CouponId = null },
                    new CartPromotion { Id = 1002, Code = "WELCOME15", PercentOff = 15, CouponId = null });
            });


        }
      
    }
}
