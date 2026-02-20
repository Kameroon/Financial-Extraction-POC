// =============================================================================
// Énumération : InvoiceStatus
// Rôle : Cycle de vie officiel 2026 des factures électroniques.
// Choix : Enum C# mappé sur l'ENUM PostgreSQL pour cohérence bout en bout.
// Sécurité : Impossible d'utiliser un statut non défini à la compilation.
// =============================================================================

namespace FinancialManagement.Api.Models;

/// <summary>
/// Cycle de vie officiel 2026 d'une facture électronique.
/// Chaque transition est auditée dans la table audit_logs.
/// </summary>
public enum InvoiceStatus
{
    /// <summary>Données extraites par l'IA, en attente de validation humaine.</summary>
    Draft = 0,

    /// <summary>Validée par l'utilisateur et déposée dans le système.</summary>
    Submitted = 1,

    /// <summary>Réceptionnée et acceptée par le destinataire.</summary>
    Received = 2,

    /// <summary>Rejetée pour erreur, doublon ou non-conformité.</summary>
    Rejected = 3,

    /// <summary>Paiement effectué, facture clôturée.</summary>
    Paid = 4
}
