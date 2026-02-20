// =============================================================================
// Modèle : Invoice
// Rôle : Modèle de domaine principal — données extraites d'une facture PDF.
// Choix : Montants en centimes (long) pour éviter les erreurs d'arrondi
//         des types flottants. Un montant de 1234 = 12,34 €.
// Alternative challengée : decimal est standard comptable mais long en
//         centimes est plus performant pour les calculs et comparaisons.
// Évolutivité : ExtractionData en JsonElement pour données IA extensibles.
// =============================================================================

using System.Text.Json;

namespace FinancialManagement.Api.Models;

/// <summary>
/// Facture électronique avec données extraites et cycle de vie 2026.
/// Les montants sont stockés en centimes pour précision absolue.
/// </summary>
public sealed class Invoice
{
    /// <summary>Identifiant unique UUID v4 généré par PostgreSQL.</summary>
    public Guid Id { get; init; }

    /// <summary>Référence vers le fichier hash source (anti-doublon).</summary>
    public Guid FileHashId { get; init; }

    /// <summary>Numéro de facture extrait du document PDF.</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>SIREN de l'émetteur (9 chiffres exactement).</summary>
    public string? IssuerSiren { get; set; }

    /// <summary>SIREN du destinataire (9 chiffres exactement).</summary>
    public string? RecipientSiren { get; set; }

    /// <summary>Numéro de TVA intracommunautaire.</summary>
    public string? VatNumber { get; set; }

    /// <summary>Montant HT en centimes (ex : 1234 = 12,34 €).</summary>
    public long? AmountExclTaxCents { get; set; }

    /// <summary>Montant TVA en centimes.</summary>
    public long? VatAmountCents { get; set; }

    /// <summary>Montant TTC en centimes.</summary>
    public long? AmountInclTaxCents { get; set; }

    /// <summary>Devise ISO 4217 (EUR par défaut).</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>Date d'émission de la facture.</summary>
    public DateOnly? IssueDate { get; set; }

    /// <summary>Date d'échéance de paiement.</summary>
    public DateOnly? DueDate { get; set; }

    /// <summary>Statut actuel dans le cycle de vie 2026.</summary>
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    /// <summary>Données brutes de l'extraction IA (JSONB extensible).</summary>
    public JsonElement? ExtractionData { get; set; }

    /// <summary>Score de confiance de l'extraction IA (0.0 à 1.0).</summary>
    public float? ConfidenceScore { get; set; }

    /// <summary>Horodatage de création.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Horodatage de dernière modification.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Identifiant de l'utilisateur propriétaire.</summary>
    public required string UserId { get; init; }
}
