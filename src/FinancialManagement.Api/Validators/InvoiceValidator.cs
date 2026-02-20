// =============================================================================
// Validateur : InvoiceValidator
// Rôle : Validation métier et cohérence comptable des factures.
// Sécurité : Empêche l'enregistrement de données comptables incohérentes.
// Performance : Validation asynchrone légère intégrée au pipeline Minimal API.
// Règles : HT + TVA = TTC, SIREN valide (9 chiffres), dates cohérentes.
// Choix : FluentValidation pour sa syntaxe expressive et sa testabilité.
// =============================================================================

using FluentValidation;
using FinancialManagement.Api.Models;

namespace FinancialManagement.Api.Validators;

/// <summary>
/// Validateur pour l'entité Invoice.
/// Garantit la conformité comptable (HT + TVA = TTC) et légale (SIREN).
/// </summary>
public sealed class InvoiceValidator : AbstractValidator<Invoice>
{
    public InvoiceValidator()
    {
        // 1. Validation du SIREN (9 chiffres exactement)
        RuleFor(x => x.IssuerSiren)
            .Matches(@"^\d{9}$")
            .WithMessage("Le SIREN de l'émetteur doit comporter exactement 9 chiffres.")
            .When(x => !string.IsNullOrEmpty(x.IssuerSiren));

        RuleFor(x => x.RecipientSiren)
            .Matches(@"^\d{9}$")
            .WithMessage("Le SIREN du destinataire doit comporter exactement 9 chiffres.")
            .When(x => !string.IsNullOrEmpty(x.RecipientSiren));

        // 2. Validation des montants (ne peuvent pas être négatifs)
        RuleFor(x => x.AmountExclTaxCents).GreaterThanOrEqualTo(0)
            .WithMessage("Le montant HT ne peut pas être négatif.");
        
        RuleFor(x => x.VatAmountCents).GreaterThanOrEqualTo(0)
            .WithMessage("Le montant de la TVA ne peut pas être négatif.");
        
        RuleFor(x => x.AmountInclTaxCents).GreaterThanOrEqualTo(0)
            .WithMessage("Le montant TTC ne peut pas être négatif.");

        // 3. Cohérence comptable : HT + TVA = TTC
        // Crucial pour l'intégrité financière.
        RuleFor(x => x)
            .Must(x => (x.AmountExclTaxCents ?? 0) + (x.VatAmountCents ?? 0) == (x.AmountInclTaxCents ?? 0))
            .WithMessage("La somme HT + TVA doit être égale au montant TTC.")
            .When(x => x.AmountExclTaxCents.HasValue && x.VatAmountCents.HasValue && x.AmountInclTaxCents.HasValue);

        // 4. Validation des dates
        RuleFor(x => x.IssueDate)
            .NotEmpty().WithMessage("La date d'émission est obligatoire.")
            .When(x => x.Status != InvoiceStatus.Draft);

        RuleFor(x => x.DueDate)
            .GreaterThanOrEqualTo(x => x.IssueDate)
            .WithMessage("La date d'échéance doit être postérieure ou égale à la date d'émission.")
            .When(x => x.IssueDate.HasValue && x.DueDate.HasValue);

        // 5. Devises autorisées
        RuleFor(x => x.Currency)
            .Length(3).WithMessage("La devise doit comporter 3 caractères (code ISO 4217).")
            .NotEmpty().WithMessage("La devise est obligatoire.");
    }
}
