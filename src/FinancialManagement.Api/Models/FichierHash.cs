// =============================================================================
// Modèle : FileHash
// Rôle : Représentation de l'empreinte SHA-256 d'un fichier PDF uploadé.
// Sécurité : L'unicité du hash garantit la protection anti-doublon.
// Performance : Propriétés init-only pour thread-safety et immuabilité.
// =============================================================================

namespace FinancialManagement.Api.Models;

/// <summary>
/// Empreinte SHA-256 d'un fichier PDF uploadé.
/// Utilisé pour la détection de doublons avant tout traitement.
/// </summary>
public sealed class FileHash
{
    /// <summary>Identifiant unique UUID v4 généré par PostgreSQL.</summary>
    public Guid Id { get; init; }

    /// <summary>Empreinte SHA-256 du fichier PDF (64 caractères hexadécimaux).</summary>
    public required string Sha256Hash { get; init; }

    /// <summary>Nom original du fichier pour affichage utilisateur.</summary>
    public required string FileName { get; init; }

    /// <summary>Taille du fichier en octets pour contrôle et statistiques.</summary>
    public long FileSizeBytes { get; init; }

    /// <summary>Type MIME du fichier (application/pdf attendu).</summary>
    public string MimeType { get; init; } = "application/pdf";

    /// <summary>Horodatage UTC de l'upload du fichier.</summary>
    public DateTimeOffset UploadDate { get; init; }

    /// <summary>Identifiant de l'utilisateur ayant uploadé le fichier.</summary>
    public required string UserId { get; init; }

    /// <summary>Contenu binaire du fichier PDF (BYTEA).</summary>
    public byte[]? FileContent { get; set; }
}
