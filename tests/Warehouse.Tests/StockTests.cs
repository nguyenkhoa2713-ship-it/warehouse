using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Xunit;

// Runs the real API against a throwaway PostgreSQL container
public class StockTests : IAsyncLifetime
{
    private const string Password = "Test_only_123";
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
            b.UseSetting("Admin:Password", Password);
        });
        _client = _app.CreateClient();

        var login = await Post("/auth/login", new { userName = "admin", password = Password });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Issue_reduces_stock()
    {
        var (depot, product) = await SeedStock(10);
        var response = await Issue(depot, product, 3);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(7, await Stock());
    }

    [Fact]
    public async Task Cannot_issue_more_than_stock()
    {
        var (depot, product) = await SeedStock(10);
        var response = await Issue(depot, product, 11);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(10, await Stock());
    }

    [Fact]
    public async Task Concurrent_issues_never_oversell()
    {
        var (depot, product) = await SeedStock(10);
        var results = await Task.WhenAll(Issue(depot, product, 8), Issue(depot, product, 8));
        Assert.Single(results, r => r.IsSuccessStatusCode);
        Assert.Equal(2, await Stock());
    }

    [Fact]
    public async Task Product_can_be_edited_but_sku_stays_unique()
    {
        var (_, product) = await SeedStock(1);
        await Create("/products", new { sku = "MS-1", name = "Mouse" });

        Task<HttpResponseMessage> Edit(int id, string sku) =>
            _client.PutAsJsonAsync($"/products/{id}", new { sku, name = "Edited" });

        Assert.Equal(HttpStatusCode.OK, (await Edit(product, "KB-2")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Edit(product, "MS-1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Edit(999999, "NEW-1")).StatusCode);
    }

    [Fact]
    public async Task Multi_line_issue_is_all_or_nothing()
    {
        var (depot, product) = await SeedStock(10);
        var empty = await Create("/products", new { sku = "MS-1", name = "Mouse" });

        var response = await Post("/issues", new
        {
            depotId = depot,
            lines = new[] { new { productId = product, quantity = 3 }, new { productId = empty, quantity = 1 } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(10, await Stock());
    }

    [Fact]
    public async Task History_lists_newest_change_first()
    {
        var (depot, product) = await SeedStock(10);
        await Issue(depot, product, 3);

        var history = await _client.GetFromJsonAsync<JsonElement>("/movements");

        Assert.Equal(2, history.GetArrayLength());
        Assert.Equal(-3, history[0].GetProperty("change").GetInt32());
        Assert.Equal("admin", history[0].GetProperty("by").GetString());
        Assert.Equal("Acme", history[1].GetProperty("supplier").GetString());
    }

    private Task<HttpResponseMessage> Post(string url, object body) => _client.PostAsJsonAsync(url, body);

    private Task<HttpResponseMessage> Issue(int depot, int product, int quantity) =>
        Post("/issues", new { depotId = depot, lines = new[] { new { productId = product, quantity } } });

    private async Task<int> Create(string url, object body)
    {
        var response = await Post(url, body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<(int Depot, int Product)> SeedStock(int quantity)
    {
        var depot = await Create("/depots", new { name = "Main" });
        var supplier = await Create("/suppliers", new { name = "Acme" });
        var product = await Create("/products", new { sku = "KB-1", name = "Keyboard" });
        await Create("/receipts", new
        {
            supplierId = supplier, depotId = depot,
            lines = new[] { new { productId = product, quantity, unitCost = 100 } }
        });
        return (depot, product);
    }

    private async Task<int> Stock() =>
        (await _client.GetFromJsonAsync<JsonElement>("/stock"))[0].GetProperty("quantity").GetInt32();
}
