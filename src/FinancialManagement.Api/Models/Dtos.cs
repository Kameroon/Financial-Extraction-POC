// =============================================================================
// DTOs : Objets de transfert pour les requêtes et réponses API.
// Rôle : Isolation entre le modèle de domaine et la surface API.
// Sécurité : Empêche l'exposition directe des propriétés internes.
// Performance : Records C# pour allocation minimale et comparaison par valeur.
// Choix : Records plutôt que classes pour immuabilité et concision.
// =============================================================================

using System.Text.Json;

namespace FinancialManagement.Api.Models;

// =============================================================================
// Requêtes (entrantes)
// =============================================================================

/// <summary>
/// Requête de validation d'une facture en statut brouillon.
/// L'utilisateur peut corriger les données extraites avant validation.
/// </summary>
public sealed record ValidateInvoiceRequest(
    // Numéro de facture corrigé par l'utilisateur
    string? InvoiceNumber,
    // SIREN de l'émetteur corrigé
    string? IssuerSiren,
    // SIREN du destinataire corrigé
    string? RecipientSiren,
    // Numéro de TVA intracommunautaire corrigé
    string? VatNumber,
    // Montant HT en centimes corrigé
    long? AmountExclTaxCents,
    // Montant TVA en centimes corrigé
    long? VatAmountCents,
    // Montant TTC en centimes corrigé
    long? AmountInclTaxCents,
    // Devise ISO 4217
    string Currency,
    // Date d'émission corrigée
    DateOnly? IssueDate,
    // Date d'échéance corrigée
    DateOnly? DueDate
);

/// <summary>
/// Requête de changement de statut d'une facture.
/// Chaque transition est validée et auditée.
/// </summary>
public sealed record ChangeStatusRequest(
    // Nouveau statut cible dans le cycle de vie
    InvoiceStatus NewStatus,
    // Commentaire optionnel justifiant le changement
    string? Comment
);

// =============================================================================
// Réponses (sortantes)
// =============================================================================

/// <summary>
/// Réponse résumée d'une facture pour les listes et tableaux de bord.
/// Performance : seuls les champs nécessaires à l'affichage sont inclus.
/// </summary>
public sealed record InvoiceSummaryResponse(
    // Identifiant unique de la facture
    Guid Id,
    // Numéro de facture extrait ou corrigé
    string? InvoiceNumber,
    // SIREN de l'émetteur
    string? IssuerSiren,
    // Montant TTC en centimes
    long? AmountInclTaxCents,
    // Devise
    string Currency,
    // Date d'émission
    DateOnly? IssueDate,
    // Date d'échéance
    DateOnly? DueDate,
    // Statut actuel
    string Status,
    // Score de confiance IA
    float? ConfidenceScore,
    // Date de création
    DateTimeOffset CreatedAt
);

/// <summary>
/// Réponse détaillée d'une facture pour la vue de validation.
/// Inclut les données brutes d'extraction IA pour comparaison Side-by-Side.
/// </summary>
public sealed record InvoiceDetailResponse(
    // Identifiant unique
    Guid Id,
    // Identifiant du fichier hash source
    Guid FileHashId,
    // Numéro de facture
    string? InvoiceNumber,
    // SIREN émetteur
    string? IssuerSiren,
    // SIREN destinataire
    string? RecipientSiren,
    // Numéro TVA
    string? VatNumber,
    // Montant HT centimes
    long? AmountExclTaxCents,
    // Montant TVA centimes
    long? VatAmountCents,
    // Montant TTC centimes
    long? AmountInclTaxCents,
    // Devise
    string Currency,
    // Date d'émission
    DateOnly? IssueDate,
    // Date d'échéance
    DateOnly? DueDate,
    // Statut actuel
    string Status,
    // Données brutes extraction IA (JSONB)
    JsonElement? ExtractionData,
    // Score de confiance IA
    float? ConfidenceScore,
    // Date de création
    DateTimeOffset CreatedAt,
    // Date de dernière modification
    DateTimeOffset UpdatedAt,
    // Nom du fichier original
    string FileName
);

/// <summary>
/// Réponse après un upload réussi de fichier PDF.
/// </summary>
public sealed record UploadResponse(
    // Identifiant du fichier hash créé
    Guid FileHashId,
    // Identifiant de la facture créée en brouillon
    Guid InvoiceId,
    // Message de confirmation
    string Message
);

/// <summary>
/// Réponse d'un log d'audit pour l'historique d'une facture.
/// </summary>
public sealed record AuditLogResponse(
    // Identifiant du log
    Guid Id,
    // Action effectuée
    string Action,
    // Statut avant
    string? StatusBefore,
    // Statut après
    string? StatusAfter,
    // Détails JSONB
    JsonElement? Details,
    // Utilisateur
    string UserId,
    // Horodatage
    DateTimeOffset ActionDate
);
