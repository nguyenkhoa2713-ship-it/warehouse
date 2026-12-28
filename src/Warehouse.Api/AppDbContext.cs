using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Depot> Depots => Set<Depot>();
    public DbSet<StockReceipt> Receipts => Set<StockReceipt>();
    public DbSet<StockIssue> Issues => Set<StockIssue>();
    public DbSet<StockBalance> Balances => Set<StockBalance>();
    public DbSet<StockMovement> Movements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Product>().HasIndex(x => x.Sku).IsUnique();
        b.Entity<ReceiptLine>().Property(x => x.UnitCost).HasPrecision(18, 2);
        b.Entity<StockBalance>().HasKey(x => new { x.ProductId, x.DepotId });
        b.Entity<StockBalance>().ToTable(t =>
            t.HasCheckConstraint("CK_Balance_Quantity", "\"Quantity\" >= 0"));
        // Maps to PostgreSQL xmin: detects two requests updating the same balance
        b.Entity<StockBalance>().Property(x => x.Version).IsRowVersion();
    }
}

public static class Roles
{
    public const string Manager = "Manager";
    public const string Staff = "Staff";
}
