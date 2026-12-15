using appointmentApp.Models.Entities;
using EcommerceApi.Domain.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

    public class AppDbContext : IdentityDbContext<User>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // Adicione os DbSets para suas tabelas
        public DbSet<Product> Products { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Product>().Property(product => product.Name).HasColumnType("longtext");
            modelBuilder.Entity<Product>().Property(product => product.Description).HasColumnType("longtext");

            modelBuilder.Entity<Order>()
                .HasIndex(order => new { order.UserId, order.IdempotencyKey })
                .IsUnique();

            modelBuilder.Entity<OrderItem>()
                .Property(item => item.ProductId)
                .IsRequired();
        }

}
