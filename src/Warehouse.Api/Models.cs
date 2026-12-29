public class Product
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public int MinStock { get; set; }
}

public class Supplier
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Depot
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class StockReceipt
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int DepotId { get; set; }
    public Depot? Depot { get; set; }
    public DateTime CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public List<ReceiptLine> Lines { get; set; } = [];
}

public class ReceiptLine
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
}

public class StockBalance
{
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int DepotId { get; set; }
    public Depot? Depot { get; set; }
    public int Quantity { get; set; }
    public uint Version { get; set; }
}

// Append-only ledger: every stock change leaves a row
public class StockMovement
{
    public long Id { get; set; }
    public int ProductId { get; set; }
    public int DepotId { get; set; }
    public int Change { get; set; }
    public StockReceipt? Receipt { get; set; }
    public StockIssue? Issue { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class StockIssue
{
    public int Id { get; set; }
    public int DepotId { get; set; }
    public Depot? Depot { get; set; }
    public DateTime CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public List<IssueLine> Lines { get; set; } = [];
}

public class IssueLine
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int Quantity { get; set; }
}
