// =============================================================================
// Modèle : AuditLog
// Rôle : Entrée de la Piste d'Audit Fiable (PAF).
// Sécurité : Toutes les propriétés sont init-only pour immuabilité.
// Robustesse : L'IP et le User-Agent sont tracés pour chaque action.
// =============================================================================

using System.Text.Json;

namespace FinancialManagement.Api.Models;

/// <summary>
/// Entrée immuable de la Piste d'Audit Fiable (PAF).
/// Chaque transition de statut et action utilisateur est tracée.
/// </summary>
public sealed class AuditLog
{
    /// <summary>Identifiant unique UUID v4 généré par PostgreSQL.</summary>
    public Guid Id { get; init; }

    /// <summary>Référence vers la facture concernée (nullable pour actions globales).</summary>
    public Guid? InvoiceId { get; init; }

    /// <summary>Type d'action effectuée (ex : "upload", "validation", "rejet").</summary>
    public required string Action { get; init; }

    /// <summary>Statut avant le changement (nullable pour les créations).</summary>
    public InvoiceStatus? StatusBefore { get; init; }

    /// <summary>Statut après le changement.</summary>
    public InvoiceStatus? StatusAfter { get; init; }

    /// <summary>Détails de l'action en JSON (flexible et extensible).</summary>
    public JsonElement? Details { get; init; }

    /// <summary>Adresse IP de l'utilisateur pour traçabilité.</summary>
    public string? IpAddress { get; init; }

    /// <summary>Agent utilisateur du navigateur.</summary>
    public string? UserAgent { get; init; }

    /// <summary>Identifiant de l'utilisateur ayant effectué l'action.</summary>
    public required string UserId { get; init; }

    /// <summary>Horodatage précis de l'action.</summary>
    public DateTimeOffset ActionDate { get; init; }
}
