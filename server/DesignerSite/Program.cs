using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using DesignerSite;
using DesignerSite.Images;
using DesignerSite.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var storageRoot = builder.Configuration["Storage:Root"];
if (string.IsNullOrWhiteSpace(storageRoot)) storageRoot = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
var stores = new ContentStores(storageRoot);
builder.Services.AddSingleton(stores);

builder.Services.Configure<ImageQueueOptions>(builder.Configuration.GetSection("ImageQueue"));
builder.Services.AddSingleton<ImageJobQueue>();
// Leonardo.Ai is used when an API key is configured (Leonardo:ApiKey). Otherwise the free Pollinations service is used.
builder.Services.Configure<LeonardoOptions>(builder.Configuration.GetSection("Leonardo"));
if (!string.IsNullOrWhiteSpace(builder.Configuration["Leonardo:ApiKey"]))
{
    builder.Services.AddHttpClient<IImageGenerator, LeonardoImageGenerator>(c => c.Timeout = TimeSpan.FromSeconds(60));
    // The 45-second gap only applies to the free Pollinations tier.
    builder.Services.PostConfigure<ImageQueueOptions>(o =>
    {
        if (builder.Configuration["ImageQueue:MinSecondsBetweenRequests"] is null) o.MinSecondsBetweenRequests = 2;
    });
}
else
{
    builder.Services.AddHttpClient<IImageGenerator, PollinationsImageGenerator>(c => c.Timeout = TimeSpan.FromSeconds(120));
}
builder.Services.AddHostedService<ImageWorker>();

// Auth: a single admin password from configuration (Admin:Password). No default outside Development.
var adminPassword = builder.Configuration["Admin:Password"];
var jwtKey = builder.Configuration["Admin:JwtKey"];
if (string.IsNullOrWhiteSpace(jwtKey)) jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false, ValidateAudience = false,
        ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1)
    });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    RateLimitPartition<string> PerIp(HttpContext c, int limit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = window });
    o.AddPolicy("login", c => PerIp(c, 8, TimeSpan.FromMinutes(5)));
    o.AddPolicy("visualize", c => PerIp(c, 5, TimeSpan.FromMinutes(10)));
    o.AddPolicy("leads", c => PerIp(c, 5, TimeSpan.FromMinutes(10)));
});

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Encoder =
    System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

await Seed.EnsureAsync(stores);

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(stores.UploadsRoot),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx => ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
});
app.UseDefaultFiles();
app.UseStaticFiles();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

var api = app.MapGroup("/api");
var admin = api.MapGroup("/admin").RequireAuthorization();

api.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// ---------- Public content ----------
api.MapGet("/profile", async (ContentStores s) => await s.Profile.ReadAsync());
api.MapGet("/categories", async (ContentStores s) => await s.Categories.ReadAsync());
api.MapGet("/works", async (ContentStores s, string? category) =>
{
    var works = await s.Works.ReadAsync();
    return works
        .Where(w => string.IsNullOrEmpty(category) || w.CategoryId == category)
        .OrderByDescending(w => w.CreatedAt);
});

// ---------- Admin: login ----------
api.MapPost("/admin/login", (LoginRequest req) =>
{
    if (string.IsNullOrEmpty(adminPassword)) return Results.Problem("סיסמת מנהל לא הוגדרה בשרת", statusCode: 503);
    var a = SHA256.HashData(Encoding.UTF8.GetBytes(req.Password ?? ""));
    var b = SHA256.HashData(Encoding.UTF8.GetBytes(adminPassword));
    if (!CryptographicOperations.FixedTimeEquals(a, b)) return Results.Unauthorized();
    var token = new JwtSecurityToken(
        claims: new[] { new Claim(ClaimTypes.Role, "admin") },
        expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
}).RequireRateLimiting("login");

// ---------- Admin: profile ----------
admin.MapPut("/profile", async (ContentStores s, Profile p) =>
{
    if (string.IsNullOrWhiteSpace(p.Name)) return Results.BadRequest(new { error = "שם חובה" });
    await s.Profile.WriteAsync(p);
    return Results.Ok(p);
});

// ---------- Admin: categories ----------
admin.MapPost("/categories", async (ContentStores s, Category c) =>
{
    if (string.IsNullOrWhiteSpace(c.Name)) return Results.BadRequest(new { error = "שם חובה" });
    c.Id = string.IsNullOrWhiteSpace(c.Id) ? Guid.NewGuid().ToString("N")[..8] : c.Id;
    var ok = await s.Categories.UpdateAsync(list =>
    {
        if (list.Any(x => x.Id == c.Id)) return false;
        list.Add(c); return true;
    });
    return ok ? Results.Ok(c) : Results.Conflict(new { error = "קטגוריה קיימת" });
});
admin.MapDelete("/categories/{id}", async (ContentStores s, string id) =>
{
    var inUse = (await s.Works.ReadAsync()).Any(w => w.CategoryId == id);
    if (inUse) return Results.Conflict(new { error = "יש עבודות בקטגוריה זו" });
    var removed = await s.Categories.UpdateAsync(list => list.RemoveAll(c => c.Id == id) > 0);
    return removed ? Results.NoContent() : Results.NotFound();
});

// ---------- Admin: works ----------
const long MaxUpload = 8 * 1024 * 1024;
var allowedExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

static bool LooksLikeImage(byte[] b, string ext) => ext.ToLowerInvariant() switch
{
    ".png" => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
    ".jpg" or ".jpeg" => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8,
    ".webp" => b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W',
    _ => false
};
static List<string> ParseTags(string? s) =>
    (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().Take(12).ToList();

admin.MapPost("/works", async (HttpRequest req, ContentStores s) =>
{
    if (!req.HasFormContentType) return Results.BadRequest(new { error = "בקשה לא תקינה" });
    var form = await req.ReadFormAsync();
    var title = form["title"].ToString().Trim();
    var categoryId = form["categoryId"].ToString();
    var file = form.Files.GetFile("image");
    if (title.Length is 0 or > 120) return Results.BadRequest(new { error = "כותרת חובה (עד 120 תווים)" });
    if (!(await s.Categories.ReadAsync()).Any(c => c.Id == categoryId)) return Results.BadRequest(new { error = "קטגוריה לא קיימת" });
    if (file is null || file.Length == 0) return Results.BadRequest(new { error = "חסרה תמונה" });
    if (file.Length > MaxUpload) return Results.BadRequest(new { error = "התמונה גדולה מדי (עד 8MB)" });
    var ext = Path.GetExtension(file.FileName);
    if (!allowedExt.Contains(ext)) return Results.BadRequest(new { error = "סוג קובץ לא נתמך" });

    using var ms = new MemoryStream();
    await file.CopyToAsync(ms);
    var bytes = ms.ToArray();
    if (!LooksLikeImage(bytes, ext)) return Results.BadRequest(new { error = "הקובץ אינו תמונה תקינה" });

    var id = Guid.NewGuid().ToString("N")[..10];
    var name = id + ext.ToLowerInvariant();
    await File.WriteAllBytesAsync(Path.Combine(s.WorksDir, name), bytes);
    var work = new Work
    {
        Id = id, Title = title, Description = form["description"].ToString().Trim(),
        CategoryId = categoryId, Tags = ParseTags(form["tags"]), ImageUrl = "/uploads/works/" + name
    };
    await s.Works.UpdateAsync(list => list.Add(work));
    return Results.Ok(work);
}).DisableAntiforgery();

admin.MapPut("/works/{id}", async (ContentStores s, string id, WorkUpdate u) =>
{
    var cats = await s.Categories.ReadAsync();
    if (u.CategoryId != null && !cats.Any(c => c.Id == u.CategoryId)) return Results.BadRequest(new { error = "קטגוריה לא קיימת" });
    var updated = await s.Works.UpdateAsync(list =>
    {
        var w = list.FirstOrDefault(x => x.Id == id);
        if (w is null) return null;
        if (!string.IsNullOrWhiteSpace(u.Title)) w.Title = u.Title.Trim();
        if (u.Description != null) w.Description = u.Description.Trim();
        if (u.CategoryId != null) w.CategoryId = u.CategoryId;
        if (u.Tags != null) w.Tags = ParseTags(u.Tags);
        return w;
    });
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

admin.MapDelete("/works/{id}", async (ContentStores s, string id) =>
{
    var removed = await s.Works.UpdateAsync(list =>
    {
        var w = list.FirstOrDefault(x => x.Id == id);
        if (w != null) list.Remove(w);
        return w;
    });
    if (removed is null) return Results.NotFound();
    if (removed.ImageUrl.StartsWith("/uploads/works/"))
    {
        var path = Path.Combine(s.WorksDir, Path.GetFileName(removed.ImageUrl));
        if (File.Exists(path)) File.Delete(path);
    }
    return Results.NoContent();
});

// ---------- Chat: visualize ----------
api.MapPost("/chat/visualize", (ImageJobQueue q, VisualizeRequest req) =>
{
    var d = (req.Description ?? "").Trim();
    if (d.Length < 5) return Results.BadRequest(new { error = "אנא תאר את האירוע במעט יותר פירוט" });
    if (d.Length > PromptBuilder.MaxDescriptionLength)
        return Results.BadRequest(new { error = $"התיאור ארוך מדי (עד {PromptBuilder.MaxDescriptionLength} תווים)" });
    var job = q.Enqueue(d);
    return job is null ? Results.Json(new { error = "המערכת עמוסה כרגע, נסו שוב בעוד כמה דקות" }, statusCode: 503)
                       : Results.Ok(new { jobId = job.Id });
}).RequireRateLimiting("visualize");

api.MapGet("/chat/jobs/{id}", (ImageJobQueue q, string id) =>
    q.Get(id) is { } v ? Results.Ok(v) : Results.NotFound());

// ---------- Leads ----------
api.MapPost("/leads", async (ContentStores s, LeadRequest r) =>
{
    var name = (r.Name ?? "").Trim();
    var contact = (r.Contact ?? "").Trim();
    if (name.Length is 0 or > 80) return Results.BadRequest(new { error = "נא למלא שם" });
    var isEmail = System.Text.RegularExpressions.Regex.IsMatch(contact, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    var isPhone = System.Text.RegularExpressions.Regex.IsMatch(contact, @"^[0-9+\-\s]{7,20}$");
    if (!isEmail && !isPhone) return Results.BadRequest(new { error = "נא להזין טלפון או אימייל תקינים" });
    var desc = (r.Description ?? "").Trim();
    if (desc.Length > PromptBuilder.MaxDescriptionLength) desc = desc[..PromptBuilder.MaxDescriptionLength];
    var img = r.ImageUrl ?? "";
    // Only accept images this server generated.
    if (!System.Text.RegularExpressions.Regex.IsMatch(img, @"^/uploads/generated/[0-9a-f]{32}\.(jpg|png|webp)$")) img = "";

    var lead = new Lead { Id = Guid.NewGuid().ToString("N")[..10], Name = name, Contact = contact, Description = desc, ImageUrl = img };
    await s.Leads.UpdateAsync(list => list.Add(lead));
    return Results.Ok(new { ok = true });
}).RequireRateLimiting("leads");

admin.MapGet("/leads", async (ContentStores s) =>
    (await s.Leads.ReadAsync()).OrderByDescending(l => l.CreatedAt));
admin.MapPut("/leads/{id}/handled", async (ContentStores s, string id, HandledUpdate u) =>
{
    var ok = await s.Leads.UpdateAsync(list =>
    {
        var l = list.FirstOrDefault(x => x.Id == id);
        if (l is null) return false;
        l.Handled = u.Handled; return true;
    });
    return ok ? Results.NoContent() : Results.NotFound();
});

api.MapFallback(() => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }
