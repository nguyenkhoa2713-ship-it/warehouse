using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddIdentityApiEndpoints<IdentityUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer"
    });
    o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("bearer", doc)] = []
    });
});

var app = builder.Build();
await SeedAsync(app);

app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/auth/login", async (LoginRequest req, SignInManager<IdentityUser> signIn) =>
{
    signIn.AuthenticationScheme = IdentityConstants.BearerScheme;
    var result = await signIn.PasswordSignInAsync(req.UserName, req.Password,
        isPersistent: false, lockoutOnFailure: true);
    // On success the bearer handler has already written the token response
    return result.Succeeded ? Results.Empty : Results.Unauthorized();
});

// Only managers can create accounts: there is no public registration
app.MapPost("/users", async (CreateUserRequest req, UserManager<IdentityUser> users) =>
{
    if (req.Role is not (Roles.Manager or Roles.Staff))
        return Results.BadRequest("Invalid role");

    var user = new IdentityUser(req.UserName);
    var created = await users.CreateAsync(user, req.Password);
    if (!created.Succeeded) return Results.BadRequest(created.Errors);

    await users.AddToRoleAsync(user, req.Role);
    return Results.Created($"/users/{user.Id}", new { user.Id, user.UserName, req.Role });
}).RequireAuthorization(p => p.RequireRole(Roles.Manager));

app.MapInventory();

app.Run();

static async Task SeedAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var sp = scope.ServiceProvider;
    await sp.GetRequiredService<AppDbContext>().Database.MigrateAsync();

    var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in new[] { Roles.Manager, Roles.Staff })
        if (!await roles.RoleExistsAsync(role))
            await roles.CreateAsync(new IdentityRole(role));

    var users = sp.GetRequiredService<UserManager<IdentityUser>>();
    var admin = await users.FindByNameAsync("admin");
    if (admin is null)
    {
        admin = new IdentityUser("admin");
        var result = await users.CreateAsync(admin, app.Configuration["Admin:Password"]!);
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
    if (!await users.IsInRoleAsync(admin, Roles.Manager))
        await users.AddToRoleAsync(admin, Roles.Manager);
}

record LoginRequest(string UserName, string Password);
record CreateUserRequest(string UserName, string Password, string Role);
