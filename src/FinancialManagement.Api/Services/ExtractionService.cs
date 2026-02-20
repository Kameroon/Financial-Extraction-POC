// =============================================================================
// Service : ExtractionService
// Rôle : Extraction intelligente des données de factures via Azure AI
//         Document Intelligence avec résilience Polly.
// Résilience : Retry exponentiel (3 tentatives) + Circuit Breaker automatique.
// Performance : Appel asynchrone non-bloquant à l'API Azure.
// Sécurité : Credentials injectés via IConfiguration, jamais codés en dur.
// Alternative challengée : Parser le PDF manuellement via PdfPig serait gratuit
//   mais inefficace pour des factures de formats variés. Azure AI Document
//   Intelligence justifie son coût par la précision et la généricité.
// =============================================================================

using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Registry;
using System.Text.Json;

namespace FinancialManagement.Api.Services;

/// <summary>
/// Configuration du service d'extraction Azure AI.
/// </summary>
public sealed class ExtractionOptions
{
    public const string SectionName = "AzureDocumentIntelligence";
    // URL de l'endpoint Azure AI Document Intelligence
    public required string Endpoint { get; init; }
    // Clé d'API Azure (à stocker dans Azure Key Vault en production)
    public required string ApiKey { get; init; }
    // Identifiant du modèle à utiliser (prebuilt-invoice pour les factures)
    public string ModelId { get; init; } = "prebuilt-invoice";
}

/// <summary>
/// Résultat structuré de l'extraction IA d'une facture.
/// </summary>
public sealed class ExtractionResult
{
    // Numéro de facture extrait
    public string? InvoiceNumber { get; init; }
    // SIREN de l'émetteur extrait
    public string? IssuerSiren { get; init; }
    // SIREN du destinataire extrait
    public string? RecipientSiren { get; init; }
    // Numéro de TVA intracommunautaire
    public string? VatNumber { get; init; }
    // Montant HT en centimes (converti depuis la valeur décimale Azure)
    public long? AmountExclTaxCents { get; init; }
    // Montant TVA en centimes
    public long? VatAmountCents { get; init; }
    // Montant TTC en centimes
    public long? AmountInclTaxCents { get; init; }
    // Devise ISO 4217
    public string Currency { get; init; } = "EUR";
    // Date d'émission extraite
    public DateOnly? IssueDate { get; init; }
    // Date d'échéance extraite
    public DateOnly? DueDate { get; init; }
    // Score de confiance global de l'extraction (0.0 à 1.0)
    public float ConfidenceScore { get; init; }
    // Données brutes JSON pour stockage JSONB — extensibilité maximale
    public JsonElement RawData { get; init; }
}

/// <summary>
/// Interface du service d'extraction résilient.
/// </summary>
public interface IExtractionService
{
    /// <summary>
    /// Extrait les données structurées d'un flux PDF via Azure AI Document Intelligence.
    /// Les appels sont protégés par une politique Polly de retry et circuit breaker.
    /// </summary>
    Task<ExtractionResult> ExtractInvoiceDataAsync(Stream pdfStream, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implémentation résiliente du service d'extraction IA.
/// </summary>
public sealed class ExtractionService : IExtractionService
{
    private readonly DocumentAnalysisClient _client;
    private readonly ExtractionOptions _options;
    private readonly ILogger<ExtractionService> _logger;

    // Politique Polly : retry exponentiel (2s, 4s, 8s) + circuit breaker
    // Alternative challengée : Un retry linéaire surchargerait Azure en cas
    //   de panne. L'exponentiel est le standard de l'industrie.
    private readonly ResiliencePipeline _resiliencePipeline;

    /// <summary>Constructeur avec injection des dépendances.</summary>
    public ExtractionService(
        IOptions<ExtractionOptions> options,
        ResiliencePipelineProvider<string> pipelineProvider,
        ILogger<ExtractionService> logger)
    {
        // Récupération de la configuration Azure AI
        _options = options.Value;

        // Initialisation du client Azure AI Document Intelligence
        // AzureKeyCredential ne stocke pas la clé en clair après initialisation
        _client = new DocumentAnalysisClient(
            new Uri(_options.Endpoint),
            new AzureKeyCredential(_options.ApiKey));

        // Récupération du pipeline de résilience nommé "azure-ai"
        _resiliencePipeline = pipelineProvider.GetPipeline("azure-ai");

        // Initialisation du logger pour traçabilité des appels IA
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<ExtractionResult> ExtractInvoiceDataAsync(Stream pdfStream, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Démarrage de l'extraction IA via le modèle '{ModelId}'.",
            _options.ModelId);

        // Performance / Robustesse : On copie le flux dans un MemoryStream pour permettre les retries.
        using var ms = new MemoryStream();
        await pdfStream.CopyToAsync(ms, cancellationToken);

        // On enveloppe le MemoryStream pour empêcher le client Azure de le fermer/disposer lors du premier essai.
        // Cela garantit que le flux reste disponible pour les tentatives suivantes de Polly.
        using var wrapper = new NonClosingStream(ms);

        // Exécution de l'appel Azure protégé par la politique Polly
        return await _resiliencePipeline.ExecuteAsync<ExtractionResult>(async (token) =>
        {
            // Remise à zéro du flux mémoire avant chaque tentative (Polly retry)
            ms.Position = 0;

            // Soumission du flux PDF à Azure AI Document Intelligence
            var operation = await _client.AnalyzeDocumentAsync(
                WaitUntil.Completed,
                _options.ModelId,
                wrapper,
                cancellationToken: token);

            // Récupération du résultat d'analyse
            var result = operation.Value;
            var document = result.Documents.FirstOrDefault();

            // Si aucun document n'a été détecté, journaliser et retourner un résultat vide
            if (document is null)
            {
                _logger.LogWarning("Aucun document reconnu dans le PDF soumis — résultat vide retourné.");
                return new ExtractionResult { ConfidenceScore = 0f };
            }

            _logger.LogInformation(
                "Extraction réussie. Score de confiance : {Confidence:P1}. Champs détectés : {Fields}",
                document.Confidence,
                string.Join(", ", document.Fields.Keys));

            _logger.LogInformation("==================== AZURE OCR CONTENT ====================\n{Content}\n===========================================================", result.Content);

            foreach (var field in document.Fields)
            {
                _logger.LogInformation("[DEBUG IA] Champ '[{Key}]' : '{Content}' (Confiance: {FieldConfidence:P1})", 
                    field.Key, field.Value.Content, field.Value.Confidence);
            }

            var data = MapToExtractionResult(document, _logger);

            return data;

        }, cancellationToken);
    }

    /// <summary>
    /// Wrapper de flux qui ignore les appels à Close() et Dispose().
    /// Nécessaire car certains SDK Azure disposent le flux passé en paramètre,
    /// ce qui casse les politiques de retry Polly.
    /// </summary>
    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        
        // On intercepte et ignore la fermeture
        public override void Close() { /* Ne rien faire */ }
        protected override void Dispose(bool disposing) { /* Ne rien faire */ }
    }

    // -------------------------------------------------------------------------
    // Méthode privée : Mapping des champs Azure vers le modèle de domaine
    // Rôle : Centraliser la logique de conversion en un seul endroit.
    // Performance : Utilisation de TryGetValue pour éviter les exceptions.
    // -------------------------------------------------------------------------
    private static ExtractionResult MapToExtractionResult(AnalyzedDocument document, ILogger logger)
    {
        logger.LogInformation("[MAPPING START] Début du mapping des champs Azure.");
        
        // Aliases pour gérer la "diversité" des noms de champs renvoyés par Azure
        var invoiceNumberField = GetFieldByAliases(document, "InvoiceId", "InvoiceNumber", "InvoiceNo", "NoFacture", "Reference");
        var vendorTaxIdField   = GetFieldByAliases(document, "VendorTaxId", "VendorId", "TaxId", "Siren", "Siret", "VatId", "VatNumber");
        var customerTaxIdField = GetFieldByAliases(document, "CustomerTaxId", "CustomerId", "RecipientTaxId", "ClientTaxId");
        var subtotalField      = GetFieldByAliases(document, "SubTotal", "TotalExclTax", "TotalHT", "MontantHT");
        var vatAmountField     = GetFieldByAliases(document, "TotalTax", "VatAmount", "Vat", "Tax", "TVA", "MontantTVA");
        var totalField         = GetFieldByAliases(document, "InvoiceTotal", "TotalInclTax", "TotalTTC", "AmountDue", "MontantTTC");
        var issueDateField     = GetFieldByAliases(document, "InvoiceDate", "Date", "IssuedDate");
        var dueDateField       = GetFieldByAliases(document, "DueDate", "Due", "Echeance");
        var currencyField      = GetFieldByAliases(document, "CurrencyCode", "Currency", "Devise");

        logger.LogInformation("[DEBUG MAPPING] InvoiceNumber: '{Val}' (via field: {F})", invoiceNumberField?.Content, GetActiveAlias(document, "InvoiceId", "InvoiceNumber", "InvoiceNo", "NoFacture", "Reference"));
        logger.LogInformation("[DEBUG MAPPING] VendorTaxId:   '{Val}' (via field: {F})", vendorTaxIdField?.Content, GetActiveAlias(document, "VendorTaxId", "VendorId", "TaxId", "Siren", "Siret", "VatId", "VatNumber"));
        logger.LogInformation("[DEBUG MAPPING] Total:          '{Val}' (via field: {F})", totalField?.Content, GetActiveAlias(document, "InvoiceTotal", "TotalInclTax", "TotalTTC", "AmountDue", "MontantTTC"));

        // Aliases et fallbacks pour SIREN
        var issuerSiren = ExtractSiren(vendorTaxIdField?.Content);
        var recipientSiren = ExtractSiren(customerTaxIdField?.Content);
        
        logger.LogInformation("[DEBUG MAPPING] IssuerSiren initial: '{Val}'", issuerSiren);

        // --- DEEP SCAN SIREN ---
        if (string.IsNullOrEmpty(issuerSiren) || string.IsNullOrEmpty(recipientSiren))
        {
            var allSirenCandidates = document.Fields
                .Select(f => ExtractSiren(f.Value.Content))
                .Where(s => !string.IsNullOrEmpty(s))
                .Distinct()
                .ToList();

            logger.LogInformation("[DEBUG DEEP SCAN] Candidats SIREN trouvés : {Count} ({Candidates})", allSirenCandidates.Count, string.Join(", ", allSirenCandidates));

            if (allSirenCandidates.Count > 0)
            {
                if (string.IsNullOrEmpty(issuerSiren)) 
                {
                    issuerSiren = allSirenCandidates[0];
                    logger.LogInformation("SIREN Émetteur fixé via Deep Scan: {Val}", issuerSiren);
                }
                
                if (string.IsNullOrEmpty(recipientSiren) && allSirenCandidates.Count > 1) 
                {
                    recipientSiren = allSirenCandidates[1];
                    logger.LogInformation("SIREN Destinataire fixé via Deep Scan: {Val}", recipientSiren);
                }
            }
        }

        // Conversion des montants
        var amountExcl = ConvertToCents(subtotalField);
        var vatAmount  = ConvertToCents(vatAmountField);
        var amountIncl = ConvertToCents(totalField);

        logger.LogInformation("[DEBUG MAPPING] Montants convertis (cents) : HT={HT}, TVA={TVA}, TTC={TTC}", amountExcl, vatAmount, amountIncl);

        // Sérialisation des champs bruts pour le JSONB
        var rawJson = JsonSerializer.SerializeToElement(
            document.Fields.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Content));

        return new ExtractionResult
        {
            InvoiceNumber      = invoiceNumberField?.Content,
            IssuerSiren        = issuerSiren,
            RecipientSiren     = recipientSiren,
            VatNumber          = vendorTaxIdField?.Content, // On garde le champ brut pour la TVA
            AmountExclTaxCents = amountExcl,
            VatAmountCents     = vatAmount,
            AmountInclTaxCents = amountIncl,
            Currency           = totalField?.FieldType == DocumentFieldType.Currency 
                                 ? totalField.Value.AsCurrency().Code 
                                 : (currencyField?.Content ?? "EUR"),
            IssueDate          = ConvertToDateOnly(issueDateField?.Value.AsDate()),
            DueDate            = ConvertToDateOnly(dueDateField?.Value.AsDate()),
            ConfidenceScore    = (float)document.Confidence,
            RawData            = rawJson
        };
    }

    private static string GetActiveAlias(AnalyzedDocument doc, params string[] aliases)
        => aliases.FirstOrDefault(a => doc.Fields.ContainsKey(a)) ?? "None";

    /// <summary>
    /// Recherche un champ parmi une liste d'alias possibles.
    /// </summary>
    private static DocumentField? GetFieldByAliases(AnalyzedDocument document, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            if (document.Fields.TryGetValue(alias, out var field))
            {
                return field;
            }
        }
        return null;
    }

    private static string? ExtractSiren(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        // Supprimer "FR", espaces, et caractères spéciaux
        var cleaned = input.Replace("FR", "", StringComparison.OrdinalIgnoreCase);
        var digits = new string(cleaned.Where(char.IsDigit).ToArray());
        
        // Un SIREN fait 9 chiffres. Un SIRET fait 14 chiffres (dont les 9 premiers sont le SIREN).
        if (digits.Length == 9) return digits;
        if (digits.Length == 14) return digits[..9];
        
        // Si plus long (ex: avec TVA), on tente de trouver une séquence de 9 ou 14
        if (digits.Length > 9)
        {
            // On cherche la première occurence de 9 chiffres consécutifs
            var match = System.Text.RegularExpressions.Regex.Match(digits, @"\d{9,14}");
            if (match.Success) return match.Value[..9];
        }
        
        return null;
    }

    private static long? ConvertToCents(DocumentField? field)
    {
        if (field == null) return null;

        double? val = field.FieldType switch
        {
            DocumentFieldType.Double   => field.Value.AsDouble(),
            DocumentFieldType.Currency => field.Value.AsCurrency().Amount,
            DocumentFieldType.Int64    => (double)field.Value.AsInt64(),
            _ => null
        };

        // Fallback : Si le type n'est pas reconnu par le SDK mais qu'on a du texte
        if (!val.HasValue && !string.IsNullOrWhiteSpace(field.Content))
        {
            // Nettoyage agressif pour les montants
            var content = field.Content
                .Replace(" ", "")
                .Replace("€", "")
                .Replace("$", "")
                .Replace("\xA0", ""); // Espace insécable

            // On essaie de détecter si le séparateur est une virgule ou un point
            if (content.Count(c => c == ',') == 1 && content.Count(c => c == '.') == 0)
            {
                content = content.Replace(",", ".");
            }
            else if (content.Count(c => c == '.') > 1) // Plusieurs points (milliers)
            {
                content = content.Replace(".", "");
                content = content.Replace(",", ".");
            }
            else if (content.Count(c => c == ',') > 1) // Plusieurs virgules (milliers)
            {
                content = content.Replace(",", "");
            }

            if (double.TryParse(content, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
            {
                val = parsed;
            }
        }

        return val.HasValue ? (long)Math.Round(val.Value * 100) : null;
    }

    private static DateOnly? ConvertToDateOnly(DateTimeOffset? value)
        => value.HasValue ? DateOnly.FromDateTime(value.Value.Date) : null;
}
