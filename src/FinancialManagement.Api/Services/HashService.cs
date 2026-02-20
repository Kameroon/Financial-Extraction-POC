// =============================================================================
// Service : HashService
// Rôle : Calcul de l'empreinte SHA-256 d'un fichier PDF en streaming.
// Performance : Traitement en flux continu, aucun chargement en mémoire du fichier.
// Sécurité : SHA-256 résistant aux collisions, unique par contenu de fichier.
// Alternative challengée : MD5/SHA-1 sont plus rapides mais cryptographiquement
//   compromis. SHA-256 est le standard minimal pour la conformité légale.
// =============================================================================

using System.Security.Cryptography;

namespace FinancialManagement.Api.Services;

/// <summary>
/// Interface du service de hachage SHA-256 pour la protection anti-doublon.
/// </summary>
public interface IHashService
{
    /// <summary>
    /// Calcule l'empreinte SHA-256 d'un flux de données en streaming.
    /// Le flux n'est pas entièrement chargé en mémoire.
    /// </summary>
    Task<string> ComputeSha256Async(Stream stream, CancellationToken cancellationToken = default);

    /// <summary>
    /// Vérifie si un hash est bien au format SHA-256 valide (64 caractères hex).
    /// </summary>
    bool IsValidHash(string hash);
}

/// <summary>
/// Implémentation du service de hachage SHA-256 en streaming.
/// Aucune allocation mémoire proportionnelle à la taille du fichier.
/// </summary>
public sealed class HashService : IHashService
{
    // Taille du buffer de lecture : 80 Ko — compromis optimal entre
    // nombre d'appels système et pression mémoire
    private const int BufferSize = 81_920;

    private readonly ILogger<HashService> _logger;

    /// <summary>Constructeur avec injection du logger.</summary>
    public HashService(ILogger<HashService> logger)
    {
        // Initialisation du logger pour traçabilité des opérations de hachage
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<string> ComputeSha256Async(Stream stream, CancellationToken cancellationToken = default)
    {
        // Vérification préalable : le flux doit être lisible
        if (!stream.CanRead)
            // Le flux fourni ne permet pas la lecture
            throw new ArgumentException("Le flux fourni n'est pas lisible.", nameof(stream));

        // Remise à zéro de la position si possible, pour un calcul depuis le début
        if (stream.CanSeek)
            stream.Position = 0;

        // Journalisation du début de l'opération de hachage
        _logger.LogInformation("Début du calcul du hash SHA-256 en mode streaming.");

        // Création de l'instance SHA-256 — thread-safe car créée par appel
        using var sha256 = SHA256.Create();

        // Calcul du hash en streaming — aucun buffer complet du fichier
        var hashBytes = await sha256.ComputeHashAsync(stream, cancellationToken);

        // Conversion en chaîne hexadécimale minuscule (64 caractères)
        var hashString = Convert.ToHexString(hashBytes).ToLowerInvariant();

        // Journalisation du succès avec les premiers caractères du hash pour traçabilité
        _logger.LogInformation(
            "Hash SHA-256 calculé avec succès. Préfixe : {HashPrefix}...",
            hashString[..8]);

        // Remise à zéro après le calcul pour permettre une lecture ultérieure du flux
        if (stream.CanSeek)
            stream.Position = 0;

        return hashString;
    }

    /// <inheritdoc/>
    public bool IsValidHash(string hash)
    {
        // Un hash SHA-256 = 64 caractères hexadécimaux exactement
        if (string.IsNullOrWhiteSpace(hash) || hash.Length != 64)
            return false;

        // Vérification que chaque caractère est bien un chiffre hexadécimal
        return hash.All(c => char.IsAsciiHexDigit(c));
    }
}
