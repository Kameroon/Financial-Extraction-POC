// =============================================================================
// Point d'entrée : Program.cs
// Rôle : Configuration du serveur, de l'injection de dépendances et des routes.
// Performance : Utilisation des Minimal APIs pour un routage ultra-rapide.
// Sécurité : Configuration CORS restrictive, validation systématique des entrées.
// Résilience : Mise en place du pipeline Polly centralisé.
// =============================================================================

using FinancialManagement.Api.Models;
using FinancialManagement.Api.Repositories;
using FinancialManagement.Api.Services;
using FinancialManagement.Api.Validators;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using System.Security.Cryptography;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------------------------------
// 1. CONFIGURATION DES SERVICES (DI)
// -----------------------------------------------------------------------------

// Logging en français pour toute l'application
builder.Logging.ClearProviders().AddConsole();

// Configuration Options
builder.Services.Configure<ExtractionOptions>(builder.Configuration.GetSection(ExtractionOptions.SectionName));

// Services Métier
builder.Services.AddScoped<IInvoiceRepository, InvoiceRepository>();
builder.Services.AddScoped<IHashService, HashService>();
builder.Services.AddScoped<IExtractionService, ExtractionService>();
builder.Services.AddScoped<IPdfService, PdfService>();

// Validation
builder.Services.AddValidatorsFromAssemblyContaining<InvoiceValidator>();

// Configuration Polly : Pipeline de résilience pour Azure AI
// Choix : Retry exponentiel (3 fois) + Circuit Breaker (protection contre surcharge)
builder.Services.AddResiliencePipeline("azure-ai", pipeline =>
{
    pipeline.AddRetry(new RetryStrategyOptions
    {
        ShouldHandle = new PredicateBuilder().Handle<Exception>(),
        Delay = TimeSpan.FromSeconds(2),
        MaxRetryAttempts = 3,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true
    });

    pipeline.AddCircuitBreaker(new CircuitBreakerStrategyOptions
    {
        ShouldHandle = new PredicateBuilder().Handle<Exception>(),
        FailureRatio = 0.5,
        SamplingDuration = TimeSpan.FromSeconds(30),
        MinimumThroughput = 5,
        BreakDuration = TimeSpan.FromSeconds(30)
    });
});

// CORS : Autoriser le frontend Angular (à restreindre en production)
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyMethod()
              .AllowAnyHeader());
});

var app = builder.Build();

// -----------------------------------------------------------------------------
// 2. MIDDLEWARES ET ROUTES
// -----------------------------------------------------------------------------

app.UseCors();

// --- RÉPARATION AUTO (Startup) ---
// Rôle : Supprimer les règles SQL qui bloquent la suppression/modification (PAF initiale)
using (var scope = app.Services.CreateScope())
{
    var repo = scope.ServiceProvider.GetRequiredService<IInvoiceRepository>();
    try { await repo.RepairDatabaseRulesAsync(); } catch { /* Erreur logguée dans le repo */ }
}

// Route Root : Health Check
app.MapGet("/", () => Results.Ok(new { message = "Backend Financial Management opérationnel (v1.0)" }));

// Groupe : Factures
var invoicesGroup = app.MapGroup("/api/invoices");

// --- 1. UPLOAD : Création et extraction IA ---
invoicesGroup.MapPost("/upload", async (
    IFormFile file,
    IHashService hashService,
    IInvoiceRepository repository,
    IExtractionService extractionService,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    if (file.ContentType != "application/pdf")
    {
        logger.LogWarning("Tentative d'upload d'un fichier non-PDF : {Type}", file.ContentType);
        return Results.BadRequest("Seuls les fichiers PDF sont acceptés.");
    }

    string hash;
    using (var stream = file.OpenReadStream())
    {
        hash = await hashService.ComputeSha256Async(stream, ct);
    }

    // Protection Anti-Doublon / Support Overwrite
    var existingHash = await repository.GetFileHashAsync(hash, ct);
    if (existingHash != null)
    {
        logger.LogInformation("Fichier déjà existant (Hash: {Hash}). Suppression ancienne version.", hash);
        var existingInvoices = repository.GetUserInvoicesAsync("USER_DEMO", null, ct);
        await foreach (var inv in existingInvoices)
        {
            if (inv.FileHashId == existingHash.Id)
            {
                await repository.DeleteInvoiceAsync(inv.Id, "USER_DEMO", ct);
            }
        }
    }

    logger.LogInformation("Extraction IA pour {Name}", file.FileName);
    ExtractionResult extraction;
    using (var stream = file.OpenReadStream())
    {
        extraction = await extractionService.ExtractInvoiceDataAsync(stream, ct);
    }

    byte[] fileContent;
    using (var ms = new MemoryStream())
    {
        using (var stream = file.OpenReadStream())
        {
            await stream.CopyToAsync(ms, ct);
        }
        fileContent = ms.ToArray();
    }

    var fileHashRecord = existingHash ?? new FileHash
    {
        Sha256Hash = hash,
        FileName = file.FileName,
        FileSizeBytes = file.Length,
        UserId = "USER_DEMO",
        UploadDate = DateTimeOffset.UtcNow,
        FileContent = fileContent
    };
    
    // Si le hash existe déjà mais qu'on veut écraser (ou juste s'assurer que le contenu est là)
    if (existingHash != null) {
        fileHashRecord.FileContent = fileContent;
    }

    var invoice = new Invoice
    {
        Id = Guid.NewGuid(),
        UserId = "USER_DEMO",
        Status = InvoiceStatus.Draft,
        InvoiceNumber = extraction.InvoiceNumber,
        IssuerSiren = extraction.IssuerSiren,
        RecipientSiren = extraction.RecipientSiren,
        VatNumber = extraction.VatNumber,
        AmountExclTaxCents = extraction.AmountExclTaxCents,
        VatAmountCents = extraction.VatAmountCents,
        AmountInclTaxCents = extraction.AmountInclTaxCents,
        Currency = extraction.Currency,
        IssueDate = extraction.IssueDate,
        DueDate = extraction.DueDate,
        ExtractionData = extraction.RawData,
        ConfidenceScore = extraction.ConfidenceScore
    };

    var result = await repository.CreateDraftAsync(fileHashRecord, invoice, "127.0.0.1", "Browser", ct);
    return Results.Created($"/api/invoices/{result.InvoiceId}", new UploadResponse(result.FileHashId, result.InvoiceId, "Facture uploadée."));
})
.DisableAntiforgery();

// --- 2. LISTE ---
invoicesGroup.MapGet("/", async (
    [FromQuery] string? status,
    IInvoiceRepository repository,
    CancellationToken ct) =>
{
    InvoiceStatus? targetStatus = Enum.TryParse<InvoiceStatus>(status, true, out var s) ? s : null;
    var invoices = repository.GetUserInvoicesAsync("USER_DEMO", targetStatus, ct);
    return Results.Ok(invoices);
});

// --- 3. DÉTAIL & SUPPRESSION ---
invoicesGroup.MapGet("/{id:guid}", async (Guid id, IInvoiceRepository repository, CancellationToken ct) =>
{
    var invoice = await repository.GetByIdAsync(id, "USER_DEMO", ct);
    return invoice is not null ? Results.Ok(invoice) : Results.NotFound();
});

invoicesGroup.MapDelete("/{id:guid}", async (Guid id, IInvoiceRepository repository, CancellationToken ct) =>
{
    var success = await repository.DeleteInvoiceAsync(id, "USER_DEMO", ct);
    return success ? Results.NoContent() : Results.NotFound();
});

// --- 4. VALIDATION & ACTIONS ---
invoicesGroup.MapPut("/{id:guid}/validate", async (
    Guid id,
    [FromBody] ValidateInvoiceRequest req,
    IInvoiceRepository repository,
    IValidator<Invoice> validator,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var invoice = await repository.GetByIdAsync(id, "USER_DEMO", ct);
    if (invoice is null) return Results.NotFound();
    
    invoice.InvoiceNumber = req.InvoiceNumber;
    invoice.IssuerSiren = req.IssuerSiren;
    invoice.RecipientSiren = req.RecipientSiren;
    invoice.VatNumber = req.VatNumber;
    invoice.AmountExclTaxCents = req.AmountExclTaxCents;
    invoice.VatAmountCents = req.VatAmountCents;
    invoice.AmountInclTaxCents = req.AmountInclTaxCents;
    invoice.Currency = req.Currency;
    invoice.IssueDate = req.IssueDate;
    invoice.DueDate = req.DueDate;
    invoice.Status = InvoiceStatus.Submitted;

    var validationResult = await validator.ValidateAsync(invoice, ct);
    if (!validationResult.IsValid) return Results.ValidationProblem(validationResult.ToDictionary());

    await repository.UpdateInvoiceDataAsync(invoice, "127.0.0.1", "Browser", ct);
    return Results.Ok(new { message = "Validée." });
});

invoicesGroup.MapPut("/{id:guid}/status", async (
    Guid id,
    [FromBody] ChangeStatusRequest req,
    IInvoiceRepository repository,
    CancellationToken ct) =>
{
    var success = await repository.UpdateStatusAsync(id, "USER_DEMO", req.NewStatus, "status_change", 
        JsonSerializer.SerializeToElement(new { comment = req.Comment }), "127.0.0.1", "Browser", ct);
    return success ? Results.Ok(new { message = "Statut mis à jour." }) : Results.NotFound();
});

invoicesGroup.MapGet("/{id:guid}/pdf", async (Guid id, IInvoiceRepository repository, IPdfService pdfService, CancellationToken ct) =>
{
    var invoice = await repository.GetByIdAsync(id, "USER_DEMO", ct);
    if (invoice is null) return Results.NotFound();
    var pdf = pdfService.GenerateInvoicePdf(invoice, $"facture_{id}.pdf");
    // Suppression du filename pour forcer l'affichage INLINE dans l'iframe
    return Results.File(pdf, "application/pdf");
});

invoicesGroup.MapGet("/{id:guid}/original", async (Guid id, IInvoiceRepository repository, IPdfService pdfService, CancellationToken ct) =>
{
    var content = await repository.GetFileContentAsync(id, "USER_DEMO", ct);
    
    // Fallback : Si l'original est manquant (vieux uploads), on affiche le résumé généré
    if (content is null)
    {
        var invoice = await repository.GetByIdAsync(id, "USER_DEMO", ct);
        if (invoice is null) return Results.NotFound();
        var pdf = pdfService.GenerateInvoicePdf(invoice, $"facture_{id}.pdf");
        return Results.File(pdf, "application/pdf");
    }

    return Results.File(content, "application/pdf");
});

invoicesGroup.MapGet("/{id:guid}/audit", async (Guid id, IInvoiceRepository repository, CancellationToken ct) =>
{
    var logs = await repository.GetAuditLogsAsync(id, "USER_DEMO", ct);
    return Results.Ok(logs);
});

app.Run();
