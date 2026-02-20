import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { FileUploadModule, FileUploadHandlerEvent } from 'primeng/fileupload';
import { MessageService } from 'primeng/api';
import { ToastModule } from 'primeng/toast';
import { InvoiceService } from '../../core/services/invoice.service';

@Component({
  selector: 'app-upload',
  standalone: true,
  imports: [CommonModule, FileUploadModule, ToastModule],
  providers: [MessageService],
  template: `
    <div class="container">
      <div class="mb-4">
        <h1>Upload de Facture</h1>
        <p>Le fichier sera analysé par notre IA pour extraire les montants et métadonnées.</p>
      </div>

      <p-toast></p-toast>
      <div class="card">
        <p-fileUpload 
          name="file" 
          mode="advanced" 
          accept="application/pdf" 
          [maxFileSize]="50000000"
          customUpload="true" 
          (uploadHandler)="onUpload($event)"
          (onSelect)="onSelect($event)"
          (onClear)="onClear()"
          chooseLabel="Sélectionner PDF"
          uploadLabel="Lancer l'Extraction"
          cancelLabel="Annuler">
          <ng-template pTemplate="content">
            <div *ngIf="uploadedFiles.length" class="mt-3">
              <div *ngFor="let file of uploadedFiles" class="flex align-items-center p-3 border-round surface-100 mb-2">
                <i class="pi pi-file-pdf text-red-500 text-2xl mr-3"></i>
                <div class="flex-grow-1">
                  <div class="font-bold">{{ file.name }}</div>
                  <div class="text-sm text-500">{{ (file.size / 1024).toFixed(1) }} KB</div>
                </div>
              </div>
            </div>
          </ng-template>
        </p-fileUpload>
      </div>
      
      <div class="mt-4">
        <button (click)="goBack()" class="p-button p-button-secondary p-button-text">
            <i class="pi pi-arrow-left mr-2"></i> Retour au tableau de bord
        </button>
      </div>
    </div>
  `
})
export class UploadComponent {
  private invoiceService = inject(InvoiceService);
  private messageService = inject(MessageService);
  private router = inject(Router);

  uploadedFiles: any[] = [];

  onSelect(event: any) {
    this.uploadedFiles = [...event.currentFiles];
  }

  onClear() {
    this.uploadedFiles = [];
  }

  onUpload(event: FileUploadHandlerEvent) {
    const file = event.files[0];
    if (!file) return;

    this.invoiceService.uploadInvoice(file).subscribe({
      next: (res) => {
        this.messageService.add({ severity: 'success', summary: 'Extraction terminée', detail: res.message });
        console.log(`[Upload] Facture créée : ${res.invoiceId}`);
        // Redirection vers la validation side-by-side
        setTimeout(() => {
          this.router.navigate(['/validation', res.invoiceId]);
        }, 1500);
      },
      error: (err) => {
        this.messageService.add({ severity: 'error', summary: 'Échec de l\'upload', detail: err.error?.message || 'Erreur inconnue' });
        console.error('[Upload] Erreur', err);
      }
    });
  }

  goBack() {
    this.router.navigate(['/dashboard']);
  }
}
