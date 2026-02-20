import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { TableModule } from 'primeng/table';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { ToastModule } from 'primeng/toast';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { ConfirmationService, MessageService } from 'primeng/api';
import { InvoiceService } from '../../core/services/invoice.service';
import { InvoiceSummary, InvoiceStatus } from '../../core/models/invoice.models';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    TableModule,
    ButtonModule,
    TagModule,
    SelectModule,
    InputTextModule,
    FormsModule,
    ToastModule,
    ConfirmDialogModule
  ],
  providers: [ConfirmationService, MessageService],
  template: `
    <div class="container">
      <p-toast></p-toast>
      <p-confirmDialog></p-confirmDialog>
      <div class="flex justify-content-between align-items-center mb-4">
        <h1>Gestion des Factures</h1>
        <button pButton label="Nouvel Upload" icon="pi pi-plus" (click)="goToUpload()"></button>
      </div>

      <div class="card">
        <p-table 
          [value]="invoices" 
          [loading]="loading"
          [paginator]="true" 
          [rows]="10"
          [globalFilterFields]="['invoiceNumber', 'issuerSiren']"
          responsiveLayout="stack"
          styleClass="p-datatable-striped">
          
          <ng-template pTemplate="header">
            <tr>
              <th>Numéro</th>
              <th>Emetteur</th>
              <th>Date</th>
              <th>Montant TTC</th>
              <th>Statut</th>
              <th>Actions</th>
            </tr>
          </ng-template>

          <ng-template pTemplate="body" let-invoice>
            <tr>
              <td>{{ invoice.invoiceNumber || 'N/A' }}</td>
              <td>{{ invoice.issuerSiren || 'N/A' }}</td>
              <td>{{ invoice.issueDate | date:'dd/MM/yyyy' }}</td>
              <td>{{ (invoice.amountInclTaxCents / 100) | number:'1.2-2' }} {{ invoice.currency }}</td>
              <td>
                <p-tag [value]="formatStatus(invoice.status)" [severity]="getStatusSeverity(invoice.status)"></p-tag>
              </td>
              <td>
                <button pButton icon="pi pi-eye" class="p-button-text" (click)="viewDetail(invoice)" pTooltip="Détails/Validation"></button>
                <button pButton icon="pi pi-file-pdf" class="p-button-text p-button-danger" (click)="downloadPdf(invoice.id)" pTooltip="Télécharger PDF"></button>
                <button pButton icon="pi pi-trash" class="p-button-text p-button-danger" (click)="confirmDelete($event, invoice.id)" pTooltip="Supprimer"></button>
              </td>
            </tr>
          </ng-template>

          <ng-template pTemplate="emptymessage">
            <tr>
              <td colspan="6">Aucune facture trouvée.</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </div>
  `
})
export class DashboardComponent implements OnInit {
  private invoiceService = inject(InvoiceService);
  private router = inject(Router);
  private confirmationService = inject(ConfirmationService);
  private messageService = inject(MessageService);

  invoices: InvoiceSummary[] = [];
  loading: boolean = true;

  ngOnInit() {
    this.loadInvoices();
  }

  loadInvoices() {
    this.loading = true;
    this.invoiceService.getInvoices().subscribe({
      next: (data) => {
        this.invoices = data;
        this.loading = false;
        console.log(`[Dashboard] ${data.length} factures chargées.`);
      },
      error: (err) => {
        console.error('[Dashboard] Erreur chargement factures', err);
        this.loading = false;
      }
    });
  }

  formatStatus(status: InvoiceStatus): string {
    const map: any = {
      [InvoiceStatus.Draft]: 'Brouillon',
      [InvoiceStatus.Submitted]: 'Déposée',
      [InvoiceStatus.Received]: 'Reçue',
      [InvoiceStatus.Rejected]: 'Rejetée',
      [InvoiceStatus.Paid]: 'Encaissée'
    };
    return map[status] || status;
  }

  getStatusSeverity(status: InvoiceStatus): "success" | "secondary" | "info" | "warn" | "danger" | "contrast" | undefined {
    switch (status) {
      case InvoiceStatus.Draft: return 'warn';
      case InvoiceStatus.Submitted: return 'info';
      case InvoiceStatus.Received: return 'success';
      case InvoiceStatus.Rejected: return 'danger';
      case InvoiceStatus.Paid: return 'secondary';
      default: return undefined;
    }
  }

  goToUpload() {
    this.router.navigate(['/upload']);
  }

  viewDetail(invoice: InvoiceSummary) {
    if (invoice.status === InvoiceStatus.Draft) {
      this.router.navigate(['/validation', invoice.id]);
    } else {
      // Pourrait ouvrir un modal de détail ou l'historique d'audit
      console.log('Détail de la facture :', invoice.id);
    }
  }

  downloadPdf(id: string) {
    window.open(this.invoiceService.getPdfUrl(id), '_blank');
  }

  confirmDelete(event: Event, id: string) {
    this.confirmationService.confirm({
      target: event.target as HTMLButtonElement,
      message: 'Êtes-vous sûr de vouloir supprimer cette facture et tout son historique ?',
      header: 'Confirmation de suppression',
      icon: 'pi pi-exclamation-triangle',
      acceptIcon: "none",
      rejectIcon: "none",
      rejectButtonStyleClass: "p-button-text",
      accept: () => {
        this.deleteInvoice(id);
      }
    });
  }

  private deleteInvoice(id: string) {
    this.invoiceService.deleteInvoice(id).subscribe({
      next: () => {
        this.messageService.add({ severity: 'success', summary: 'Supprimée', detail: 'Facture supprimée avec succès.' });
        this.loadInvoices();
      },
      error: (err) => {
        this.messageService.add({ severity: 'error', summary: 'Erreur', detail: 'Impossible de supprimer la facture.' });
      }
    });
  }
}
