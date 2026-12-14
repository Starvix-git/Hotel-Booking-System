using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var webRoot = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, ".."));
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webRoot) });
app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webRoot) });

var dataDirectory = Path.Combine(app.Environment.ContentRootPath, "data");
Directory.CreateDirectory(dataDirectory);
var storePath = Path.Combine(dataDirectory, "store.json");
var storeLock = new SemaphoreSlim(1, 1);
var store = await LoadStoreAsync(storePath);

app.MapPost("/api/auth/signup", async (HttpContext context) =>
{
    JsonElement body;
    try
    {
        body = await ReadJsonAsync(context);
    }
    catch
    {
        return Results.BadRequest(new { message = "The request body was not valid JSON." });
    }

    var name = GetJsonString(body, "name").Trim();
    var email = NormalizeEmail(GetJsonString(body, "email"));
    var password = GetJsonString(body, "password");

    if (name.Length == 0 || email.Length == 0 || password.Length < 8)
        return Results.BadRequest(new { message = "Name and a valid email are required, and the password must be at least 8 characters." });

    await storeLock.WaitAsync();
    try
    {
        if (store.Users.Any(user => user.Email == email))
            return Results.Conflict(new { message = "An account with this email already exists." });

        CreatePassword(password, out var salt, out var hash);
        store.Users.Add(new UserRecord
        {
            Id = Guid.NewGuid(),
            Name = name,
            Email = email,
            PasswordSalt = salt,
            PasswordHash = hash,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await SaveStoreAsync(storePath, store);
    }
    finally
    {
        storeLock.Release();
    }

    return Results.Ok(new { message = "Account created successfully." });
});

app.MapPost("/api/auth/login", async (HttpContext context) =>
{
    JsonElement body;
    try
    {
        body = await ReadJsonAsync(context);
    }
    catch
    {
        return Results.BadRequest(new { message = "The request body was not valid JSON." });
    }

    var email = NormalizeEmail(GetJsonString(body, "email"));
    var password = GetJsonString(body, "password");

    var user = store.Users.FirstOrDefault(candidate => candidate.Email == email);
    if (user is null || !VerifyPassword(password, user.PasswordSalt, user.PasswordHash))
        return Results.Json(new { message = "Email or password is incorrect." }, statusCode: StatusCodes.Status401Unauthorized);

    context.Response.Cookies.Append("lsf_user", Convert.ToHexString(user.Id.ToByteArray()), new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = context.Request.IsHttps,
        Expires = DateTimeOffset.UtcNow.AddDays(7)
    });

    return Results.Ok(new { message = $"Welcome back, {user.Name}." });
});

app.MapPost("/api/providers", async (HttpContext context) =>
{
    JsonElement body;
    try
    {
        body = await ReadJsonAsync(context);
    }
    catch
    {
        return Results.BadRequest(new { message = "The request body was not valid JSON." });
    }

    var name = GetJsonString(body, "name").Trim();
    var contact = GetJsonString(body, "contact").Trim();
    var email = NormalizeEmail(GetJsonString(body, "email"));
    var location = GetJsonString(body, "location").Trim();
    var service = GetJsonString(body, "service").Trim().ToLowerInvariant();
    var about = GetJsonString(body, "about").Trim();
    var password = GetJsonString(body, "password");
    var yearsOfExperience = GetJsonInt(body, "yearsOfExperience");

    if (name.Length == 0 || contact.Length == 0 || email.Length == 0 || location.Length == 0 ||
        service.Length == 0 || about.Length == 0 || password.Length < 8)
        return Results.BadRequest(new { message = "Please complete every provider field and use a password of at least 8 characters." });

    await storeLock.WaitAsync();
    try
    {
        if (store.Providers.Any(provider => provider.Email == email))
            return Results.Conflict(new { message = "A provider listing with this email already exists." });

        CreatePassword(password, out var salt, out var hash);
        store.Providers.Add(new ProviderRecord
        {
            Id = Guid.NewGuid(),
            Name = name,
            Contact = contact,
            Email = email,
            Location = location,
            Service = service,
            About = about,
            PasswordSalt = salt,
            PasswordHash = hash,
            YearsOfExperience = yearsOfExperience,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await SaveStoreAsync(storePath, store);
    }
    finally
    {
        storeLock.Release();
    }

    return Results.Ok(new { message = "Provider listing registered successfully." });
});

app.MapGet("/api/providers", (string? service, string? location) =>
{
    var selectedService = service?.Trim().ToLowerInvariant();
    var selectedLocation = location?.Trim();

    var matches = store.Providers.Where(provider =>
        (string.IsNullOrEmpty(selectedService) || provider.Service.Equals(selectedService, StringComparison.OrdinalIgnoreCase)) &&
        (string.IsNullOrEmpty(selectedLocation) || provider.Location.Contains(selectedLocation, StringComparison.OrdinalIgnoreCase)))
        .Select(provider => new
        {
            provider.Name,
            provider.Service,
            provider.Location,
            provider.Contact,
            provider.Email,
            provider.About,
            provider.YearsOfExperience
        });

    return Results.Ok(matches);
});

app.Run();

static async Task<JsonElement> ReadJsonAsync(HttpContext context)
{
    using var reader = new StreamReader(context.Request.Body);
    var json = await reader.ReadToEndAsync();
    using var document = JsonDocument.Parse(json);
    return document.RootElement.Clone();
}

static string GetJsonString(JsonElement body, string name)
{
    if (body.ValueKind != JsonValueKind.Object)
        return "";

    foreach (var property in body.EnumerateObject())
    {
        if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            return property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() ?? "" : "";
    }

    return "";
}

static int GetJsonInt(JsonElement body, string name)
{
    if (body.ValueKind != JsonValueKind.Object)
        return 0;

    foreach (var property in body.EnumerateObject())
    {
        if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
            property.Value.TryGetInt32(out var value))
            return value;
    }

    return 0;
}

static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";

static void CreatePassword(string password, out string salt, out string hash)
{
    var saltBytes = RandomNumberGenerator.GetBytes(16);
    var hashBytes = Rfc2898DeriveBytes.Pbkdf2(password, saltBytes, 100_000, HashAlgorithmName.SHA256, 32);
    salt = Convert.ToHexString(saltBytes);
    hash = Convert.ToHexString(hashBytes);
}

static bool VerifyPassword(string password, string salt, string hash)
{
    try
    {
        var saltBytes = Convert.FromHexString(salt);
        var expected = Convert.FromHexString(hash);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, saltBytes, 100_000, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
    catch
    {
        return false;
    }
}

static async Task<Store> LoadStoreAsync(string path)
{
    if (!File.Exists(path))
        return new Store();

    await using var stream = File.OpenRead(path);
    return await JsonSerializer.DeserializeAsync<Store>(stream, JsonOptions()) ?? new Store();
}

static async Task SaveStoreAsync(string path, Store store)
{
    await using var stream = File.Create(path);
    await JsonSerializer.SerializeAsync(stream, store, JsonOptions());
}

static JsonSerializerOptions JsonOptions() => new()
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true
};

sealed class Store
{
    public List<UserRecord> Users { get; set; } = [];
    public List<ProviderRecord> Providers { get; set; } = [];
}

sealed class UserRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

sealed class ProviderRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Email { get; set; } = "";
    public string Location { get; set; } = "";
    public string Service { get; set; } = "";
    public string About { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public int YearsOfExperience { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

sealed record SignupRequest(string? Name, string? Email, string? Password);
sealed record LoginRequest(string? Email, string? Password);
sealed record ProviderRequest(
    string? Name,
    string? Contact,
    string? Email,
    string? Location,
    string? Service,
    string? About,
    string? Password,
    int YearsOfExperience);
