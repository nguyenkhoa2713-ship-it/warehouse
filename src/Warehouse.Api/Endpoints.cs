using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

public record ProductRequest(string Sku, string Name, int MinStock = 0);
public record NameRequest(string Name);
public record LineRequest(int ProductId, int Quantity, decimal UnitCost);
public record ReceiptRequest(int SupplierId, int DepotId, List<LineRequest> Lines);

public record IssueLineRequest(int ProductId, int Quantity);
public record IssueRequest(int DepotId, List<IssueLineRequest> Lines);

public static class Endpoints
{
    public static void MapInventory(this WebApplication app)
    {
        var api = app.MapGroup("").RequireAuthorization();

        api.MapGet("/products", (AppDbContext db) => db.Products.OrderBy(x => x.Id).ToListAsync());
        api.MapGet("/suppliers", (AppDbContext db) => db.Suppliers.OrderBy(x => x.Id).ToListAsync());
        api.MapGet("/depots", (AppDbContext db) => db.Depots.OrderBy(x => x.Id).ToListAsync());
        api.MapGet("/stock", (AppDbContext db) => db.Balances
            .Select(x => new { x.ProductId, x.Product!.Name, x.DepotId, Depot = x.Depot!.Name, x.Quantity })
            .ToListAsync());

        // 100 latest stock changes, newest first
        api.MapGet("/movements", (AppDbContext db) => db.Movements
            .OrderByDescending(m => m.Id).Take(100)
            .Select(m => new
            {
                m.CreatedAt,
                Product = db.Products.Where(p => p.Id == m.ProductId).Select(p => p.Name).First(),
                Depot = db.Depots.Where(d => d.Id == m.DepotId).Select(d => d.Name).First(),
                m.Change,
                By = m.Receipt != null ? m.Receipt.CreatedBy : m.Issue!.CreatedBy,
                Supplier = m.Receipt != null ? m.Receipt.Supplier!.Name : null
            })
            .ToListAsync());

        api.MapPost("/products", (ProductRequest r, AppDbContext db) =>
            string.IsNullOrWhiteSpace(r.Sku) || string.IsNullOrWhiteSpace(r.Name) || r.MinStock < 0
                ? Task.FromResult(Results.BadRequest("Sku and name are required, min stock cannot be negative"))
                : Save(db, new Product { Sku = r.Sku.Trim(), Name = r.Name.Trim(), MinStock = r.MinStock }))
            .RequireAuthorization(p => p.RequireRole(Roles.Manager));

        api.MapPost("/suppliers", (NameRequest r, AppDbContext db) =>
            string.IsNullOrWhiteSpace(r.Name)
                ? Task.FromResult(Results.BadRequest("Name is required"))
                : Save(db, new Supplier { Name = r.Name.Trim() }))
            .RequireAuthorization(p => p.RequireRole(Roles.Manager));

        api.MapPost("/depots", (NameRequest r, AppDbContext db) =>
            string.IsNullOrWhiteSpace(r.Name)
                ? Task.FromResult(Results.BadRequest("Name is required"))
                : Save(db, new Depot { Name = r.Name.Trim() }))
            .RequireAuthorization(p => p.RequireRole(Roles.Manager));

        api.MapPut("/products/{id:int}", (int id, ProductRequest r, AppDbContext db) =>
            string.IsNullOrWhiteSpace(r.Sku) || string.IsNullOrWhiteSpace(r.Name) || r.MinStock < 0
                ? Task.FromResult(Results.BadRequest("Sku and name are required, min stock cannot be negative"))
                : Update<Product>(db, id, x => { x.Sku = r.Sku.Trim(); x.Name = r.Name.Trim(); x.MinStock = r.MinStock; }))
            .RequireAuthorization(p => p.RequireRole(Roles.Manager));

        api.MapPut("/suppliers/{id:int}", (int id, NameRequest r, AppDbContext db) =>
            string.IsNullOrWhiteSpace(r.Name)
                ? Task.FromResult(Results.BadRequest("Name is required"))
                : Update<Supplier>(db, id, x => x.Name = r.Name.Trim()))
            .RequireAuthorization(p => p.RequireRole(Roles.Manager));

        api.MapPut("/depots/{id:int}", (int id, NameRequest r, AppDbContext db) =>
            string.IsNullOrWhiteSpace(r.Name)
                ? Task.FromResult(Results.BadRequest("Name is required"))
                : Update<Depot>(db, id, x => x.Name = r.Name.Trim()))
            .RequireAuthorization(p => p.RequireRole(Roles.Manager));

        api.MapPost("/receipts", CreateReceipt);
        api.MapPost("/issues", CreateIssue);
    }

    static async Task<IResult> Save<T>(AppDbContext db, T entity) where T : class
    {
        db.Add(entity);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Results.Conflict("Could not save (duplicate value?)"); }
        return Results.Ok(entity);
    }

    static async Task<IResult> Update<T>(AppDbContext db, int id, Action<T> apply) where T : class
    {
        var entity = await db.FindAsync<T>(id);
        if (entity is null) return Results.NotFound();

        apply(entity);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Results.Conflict("Could not save (duplicate value?)"); }
        return Results.Ok(entity);
    }

    static async Task<IResult> CreateIssue(IssueRequest r, AppDbContext db, ClaimsPrincipal user)
    {
        if (r.Lines is not { Count: > 0 } || r.Lines.Any(l => l.Quantity <= 0))
            return Results.BadRequest("Lines need a positive quantity");
        if (r.Lines.Select(l => l.ProductId).Distinct().Count() != r.Lines.Count)
            return Results.BadRequest("Duplicate product");

        var now = DateTime.UtcNow;
        var issue = new StockIssue { DepotId = r.DepotId, CreatedAt = now, CreatedBy = user.Identity!.Name! };
        db.Issues.Add(issue);

        foreach (var line in r.Lines)
        {
            var balance = await db.Balances.FindAsync(line.ProductId, r.DepotId);
            if (balance is null || balance.Quantity < line.Quantity)
                return Results.BadRequest($"Not enough stock for product {line.ProductId}");

            balance.Quantity -= line.Quantity;
            issue.Lines.Add(new IssueLine { ProductId = line.ProductId, Quantity = line.Quantity });
            db.Movements.Add(new StockMovement
            {
                ProductId = line.ProductId, DepotId = r.DepotId,
                Change = -line.Quantity, Issue = issue, CreatedAt = now
            });
        }

        // The row version rejects a second request that read the same old balance
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Results.Conflict("Stock changed meanwhile, please retry"); }

        return Results.Ok(new { issue.Id });
    }

    static async Task<IResult> CreateReceipt(ReceiptRequest r, AppDbContext db, ClaimsPrincipal user)
    {
        if (r.Lines is not { Count: > 0 } || r.Lines.Any(l => l.Quantity <= 0 || l.UnitCost < 0))
            return Results.BadRequest("Lines need a positive quantity and a non-negative cost");

        var ids = r.Lines.Select(l => l.ProductId).Distinct().ToList();
        if (ids.Count != r.Lines.Count) return Results.BadRequest("Duplicate product");
        if (await db.Products.CountAsync(p => ids.Contains(p.Id)) != ids.Count)
            return Results.BadRequest("Unknown product");
        if (!await db.Suppliers.AnyAsync(s => s.Id == r.SupplierId && s.IsActive))
            return Results.BadRequest("Supplier not found or inactive");
        if (!await db.Depots.AnyAsync(d => d.Id == r.DepotId))
            return Results.BadRequest("Unknown depot");

        var now = DateTime.UtcNow;
        var receipt = new StockReceipt
        {
            SupplierId = r.SupplierId, DepotId = r.DepotId,
            CreatedAt = now, CreatedBy = user.Identity!.Name!
        };
        db.Receipts.Add(receipt);

        foreach (var line in r.Lines)
        {
            receipt.Lines.Add(new ReceiptLine
            {
                ProductId = line.ProductId, Quantity = line.Quantity, UnitCost = line.UnitCost
            });

            var balance = await db.Balances.FindAsync(line.ProductId, r.DepotId);
            if (balance is null)
                db.Balances.Add(balance = new StockBalance { ProductId = line.ProductId, DepotId = r.DepotId });
            balance.Quantity += line.Quantity;

            db.Movements.Add(new StockMovement
            {
                ProductId = line.ProductId, DepotId = r.DepotId,
                Change = line.Quantity, Receipt = receipt, CreatedAt = now
            });
        }

        // One SaveChanges = one transaction: receipt, balances and ledger succeed together
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Results.Conflict("Stock changed meanwhile, please retry"); }

        return Results.Ok(new { receipt.Id });
    }
}
