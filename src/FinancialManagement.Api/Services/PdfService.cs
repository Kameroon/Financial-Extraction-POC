// =============================================================================
// Service : PdfService
// Rôle : Génération de documents PDF (Factur-X / PDF/A-3).
// Performance : QuestPDF est extrêmement rapide et peu gourmand en mémoire
//         comparé aux bibliothèques basées sur HTML (Chrome DevTools).
// Sécurité : Génération côté serveur pure, pas de rendu de scripts externes.
// Choix : QuestPDF pour son API fluide (DSL) et sa performance native.
// =============================================================================

using FinancialManagement.Api.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QuestPDF.Previewer;

namespace FinancialManagement.Api.Services;

/// <summary>
/// Interface du service de génération PDF.
/// </summary>
public interface IPdfService
{
    /// <summary>
    /// Génère un fichier PDF pour une facture donnée.
    /// </summary>
    byte[] GenerateInvoicePdf(Invoice invoice, string fileName);

    /// <summary>
    /// Génère un flux PDF en streaming (plus performant pour les fichiers lourds).
    /// </summary>
    void GenerateInvoicePdfToStream(Invoice invoice, Stream stream);
}

/// <summary>
/// Implémentation QuestPDF pour la génération de factures professionnelles.
/// Note: Le support complet Factur-X (XML embarqué) nécessite l'intégration
/// de métadonnées PDF/A-3 spécifiques.
/// </summary>
public sealed class PdfService : IPdfService
{
    private readonly ILogger<PdfService> _logger;

    public PdfService(ILogger<PdfService> logger)
    {
        _logger = logger;
        // QuestPDF requiert l'acceptation de la licence (Community/Pro)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <inheritdoc/>
    public byte[] GenerateInvoicePdf(Invoice invoice, string fileName)
    {
        _logger.LogInformation("Génération du buffer PDF pour la facture {Id}", invoice.Id);
        return Document.Create(container => ComposeDocument(container, invoice, fileName)).GeneratePdf();
    }

    /// <inheritdoc/>
    public void GenerateInvoicePdfToStream(Invoice invoice, Stream stream)
    {
        _logger.LogInformation("Génération du flux PDF en streaming pour la facture {Id}", invoice.Id);
        Document.Create(container => ComposeDocument(container, invoice, fileName: "facture.pdf")).GeneratePdf(stream);
    }

    // -------------------------------------------------------------------------
    // Logique de composition du document (DSL QuestPDF)
    // -------------------------------------------------------------------------
    private void ComposeDocument(IDocumentContainer container, Invoice invoice, string fileName)
    {
        container.Page(page =>
        {
            page.Margin(50);
            page.Size(PageSizes.A4);
            page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.Verdana));

            // En-tête : Logo et Titre
            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("FACTURE").FontSize(24).ExtraBold().FontColor(Colors.Blue.Medium);
                    col.Item().Text($"N° : {invoice.InvoiceNumber ?? "BROUILLON"}").FontSize(14);
                });

                row.RelativeItem().AlignRight().Column(col =>
                {
                    col.Item().Text($"Date : {invoice.IssueDate?.ToString("dd/MM/yyyy") ?? "N/A"}");
                    col.Item().Text($"Emetteur (SIREN) : {invoice.IssuerSiren ?? "N/A"}");
                });
            });

            // Contenu central : Détails et Montants
            page.Content().PaddingVertical(25).Column(col =>
            {
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                    });

                    // Header de la table
                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Désignation");
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).AlignRight().Text("Taux TVA");
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).AlignRight().Text("Total");
                    });

                    // Ligne unique (résumé de l'extraction)
                    table.Cell().Padding(5).Text($"Facture extraite : {fileName}");
                    table.Cell().Padding(5).AlignRight().Text("Standard");
                    table.Cell().Padding(5).AlignRight().Text($"{((invoice.AmountInclTaxCents ?? 0) / 100d):N2} {invoice.Currency}");
                });

                col.Item().PaddingTop(20).AlignRight().Width(200).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn();
                        c.RelativeColumn();
                    });

                    AddSummaryLine(table, "Total HT", $"{(invoice.AmountExclTaxCents ?? 0) / 100d:N2} {invoice.Currency}");
                    AddSummaryLine(table, "TVA", $"{(invoice.VatAmountCents ?? 0) / 100d:N2} {invoice.Currency}");
                    table.Cell().BorderTop(1).Padding(5).Text("Total TTC").Bold().FontSize(12);
                    table.Cell().BorderTop(1).Padding(5).AlignRight().Text($"{((invoice.AmountInclTaxCents ?? 0) / 100d):N2} {invoice.Currency}").Bold().FontSize(12);
                });
            });

            // Pied de page : Piste d'audit et mentions légales
            page.Footer().AlignCenter().Column(c =>
            {
                c.Item().LineHorizontal(1);
                c.Item().PaddingTop(5).Text(x =>
                {
                    x.Span("Document généré par l'application de gestion financière sécurisée (Conformité 2026). ").FontSize(8);
                    x.Span($"ID Facture : {invoice.Id}").FontSize(8).Italic();
                });
            });
        });
    }

    private void AddSummaryLine(TableDescriptor table, string label, string value)
    {
        table.Cell().Padding(5).Text(label);
        table.Cell().Padding(5).AlignRight().Text(value);
    }
}
