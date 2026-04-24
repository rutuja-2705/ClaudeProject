using System.Diagnostics;
using System.Net.Mime;
using System.Text.Json;
using CodeBridge.Api.Services;
using CodeBridge.Shared;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// ── Configuration ──────────────────────────────────────────────────────────────
// Env vars override JSON using double-underscore separator: AzureOpenAI__Endpoint, etc.
builder.Services.Configure<AppSettings>(builder.Configuration);
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<AppSettings>>().Value);

// ── CORS — permissive for local dev; tighten for any real deployment ──────────
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins("http://localhost:3000", "http://127.0.0.1:5500")
    .AllowAnyMethod()
    .AllowAnyHeader()));

// ── OpenAPI / Swagger ──────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ── Singletons — stateless Azure SDK clients, safe to share across requests ───
builder.Services.AddSingleton<EmbeddingService>();
builder.Services.AddSingleton<SearchIndexService>();
builder.Services.AddSingleton<WorkItemIngester>();

// ── Scoped — one instance per HTTP request ────────────────────────────────────
builder.Services.AddScoped<RetrievalService>();
builder.Services.AddScoped<QnAService>();
builder.Services.AddScoped<DraftingService>();
builder.Services.AddScoped<IntentClassifier>();

var app = builder.Build();

// ── Exception handler — must be first so it wraps all subsequent middleware ───
app.Use(async (ctx, next) =>
{
    try
    {
        await next(ctx);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Unhandled exception for {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
        ctx.Response.StatusCode  = 500;
        ctx.Response.ContentType = MediaTypeNames.Application.Json;
        await ctx.Response.WriteAsync(
            JsonSerializer.Serialize(new { error = "Something went wrong. Try again." }));
    }
});

// ── Request logging ────────────────────────────────────────────────────────────
app.Use(async (ctx, next) =>
{
    var sw = Stopwatch.StartNew();
    await next(ctx);
    app.Logger.LogInformation("{Method} {Path} {Status} {ElapsedMs}ms",
        ctx.Request.Method, ctx.Request.Path, ctx.Response.StatusCode, sw.ElapsedMilliseconds);
});

// ── Standard middleware ────────────────────────────────────────────────────────
app.UseCors();
app.UseStaticFiles();
app.UseSwagger();
app.UseSwaggerUI();

// ── Endpoints ─────────────────────────────────────────────────────────────────
app.MapPost("/api/ask", async (AskRequest req, QnAService svc) => await svc.AskAsync(req));
app.MapPost("/api/draft", async (DraftRequest req, DraftingService svc) =>
{
    try   { return Results.Ok(await svc.DraftAsync(req)); }
    catch (JsonException) { return Results.BadRequest(new { error = "The AI response could not be parsed. Please try again." }); }
});
// app.MapPost("/api/admin/ingest", ...);

app.Run();
