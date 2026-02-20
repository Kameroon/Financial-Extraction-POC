import { Component, OnInit, inject } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule, ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { InputNumberModule } from 'primeng/inputnumber';
import { DatePickerModule } from 'primeng/datepicker';
import { CardModule } from 'primeng/card';
import { ToastModule } from 'primeng/toast';
import { MessageService } from 'primeng/api';
import { InvoiceService } from '../../core/services/invoice.service';
import { InvoiceDetail, ValidateInvoiceRequest } from '../../core/models/invoice.models';

@Component({
  selector: 'app-validation',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    InputNumberModule,
    DatePickerModule,
    CardModule,
    ToastModule
  ],
  providers: [MessageService],
  template: `
    <div class="container-fluid" style="padding: 1rem;">
      <p-toast></p-toast>
      
      <div class="flex justify-content-between align-items-center mb-3">
        <h1>Validation Side-by-Side (ID: {{ invoiceId | slice:0:8 }})</h1>
        <div class="flex gap-3">
          <button pButton label="Annuler" icon="pi pi-times" class="p-button-text p-button-secondary" (click)="goBack()"></button>
          <button pButton label="Rejeter" icon="pi pi-trash" class="p-button-danger p-button-outlined" (click)="reject()"></button>
          <button pButton label="Confirmer & Valider" icon="pi pi-check" (click)="validate()" [disabled]="invoiceForm.invalid || loading"></button>
        </div>
      </div>

      <div class="flex gap-3" style="height: calc(100vh - 120px);">
        <!-- Gauche : Le PDF Original (Streaming) -->
        <div class="pdf-container" style="flex: 1.2;">
           <iframe [src]="pdfUrl" title="Facture PDF"></iframe>
        </div>

        <!-- Droite : Formulaire de Correction -->
        <div style="flex: 0.8; overflow-y: auto; padding-right: 10px;">
          <p-card>
            <ng-template pTemplate="header">
              <div class="flex justify-content-between align-items-center p-3 border-bottom-1 surface-border">
                <span class="text-xl font-bold">Données Extraites</span>
                <div class="flex gap-2 align-items-center">
                  <span [class]="getConfidenceClass()" style="padding: 0.2rem 0.6rem; border-radius: 4px; font-size: 0.8rem;">
                    Score : {{ (confidenceScore * 100).toFixed(0) }}%
                  </span>
                  <button pButton icon="pi pi-eye" class="p-button-rounded p-button-text p-button-sm" 
                          title="Voir données brutes" (click)="showRaw = !showRaw"></button>
                </div>
              </div>
            </ng-template>

            <div *ngIf="showRaw" class="mb-3 p-3 surface-100 border-round font-monospace text-xs" style="max-height: 200px; overflow: auto; border-left: 4px solid var(--primary-color);">
               <pre>{{ extractionData | json }}</pre>
            </div>

            <form [formGroup]="invoiceForm" class="flex flex-column gap-3">
              <div class="flex flex-column gap-2">
                <label for="invoiceNumber">Numéro de Facture</label>
                <input pInputText id="invoiceNumber" formControlName="invoiceNumber" />
              </div>

              <div class="flex gap-3">
                <div class="flex flex-column gap-2 w-full">
                  <label for="issuerSiren">SIREN Émetteur</label>
                  <input pInputText id="issuerSiren" formControlName="issuerSiren" maxlength="9" />
                </div>
                <div class="flex flex-column gap-2 w-full">
                  <label for="recipientSiren">SIREN Destinataire</label>
                  <input pInputText id="recipientSiren" formControlName="recipientSiren" maxlength="9" />
                </div>
              </div>

              <div class="flex flex-column gap-2">
                <label for="vatNumber">Numéro de TVA</label>
                <input pInputText id="vatNumber" formControlName="vatNumber" />
              </div>

              <div class="flex gap-3">
                <div class="flex flex-column gap-2 w-full">
                  <label for="issueDate">Date d'Émission</label>
                  <p-datepicker id="issueDate" formControlName="issueDate" [showIcon]="true" dateFormat="dd/mm/yy"></p-datepicker>
                </div>
                <div class="flex flex-column gap-2 w-full">
                  <label for="dueDate">Date d'Échéance</label>
                  <p-datepicker id="dueDate" formControlName="dueDate" [showIcon]="true" dateFormat="dd/mm/yy"></p-datepicker>
                </div>
              </div>

              <div class="flex flex-column gap-3 mt-4" style="background: #f1f5f9; padding: 1rem; border-radius: 8px;">
                <div class="flex justify-content-between align-items-center">
                  <label>Montant HT (€)</label>
                  <p-inputNumber formControlName="amountExclTaxCentVal" mode="decimal" [minFractionDigits]="2" [maxFractionDigits]="2"></p-inputNumber>
                </div>
                <div class="flex justify-content-between align-items-center">
                  <label>Montant TVA (€)</label>
                  <p-inputNumber formControlName="vatAmountCentVal" mode="decimal" [minFractionDigits]="2" [maxFractionDigits]="2"></p-inputNumber>
                </div>
                <div class="flex justify-content-between align-items-center" style="font-weight: bold; border-top: 1px solid #cbd5e1; padding-top: 0.5rem;">
                  <label>Total TTC (€)</label>
                  <p-inputNumber formControlName="amountInclTaxCentVal" mode="decimal" [minFractionDigits]="2" [maxFractionDigits]="2"></p-inputNumber>
                </div>
                <!-- Alerte si HT + TVA != TTC -->
                <small class="p-error" *ngIf="isSumInvalid()">Calcul incohérent : HT + TVA ≠ TTC</small>
              </div>
            </form>
          </p-card>
        </div>
      </div>
    </div>
  `
})
export class ValidationComponent implements OnInit {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private fb = inject(FormBuilder);
  private invoiceService = inject(InvoiceService);
  private sanitizer = inject(DomSanitizer);
  private messageService = inject(MessageService);

  invoiceId: string = '';
  invoiceForm!: FormGroup;
  pdfUrl!: SafeResourceUrl;
  loading: boolean = false;

  // Nouveaux outils pour la robustesse (Diversité des PDF)
  confidenceScore: number = 0;
  extractionData: any = null;
  showRaw: boolean = false;

  ngOnInit() {
    this.invoiceId = this.route.snapshot.params['id'];
    this.pdfUrl = this.sanitizer.bypassSecurityTrustResourceUrl(this.invoiceService.getOriginalPdfUrl(this.invoiceId));

    this.initForm();
    this.loadInvoice();
  }

  private initForm() {
    this.invoiceForm = this.fb.group({
      invoiceNumber: [''],
      issuerSiren: ['', [Validators.required, Validators.pattern(/^\d{9}$/)]],
      recipientSiren: ['', [Validators.required, Validators.pattern(/^\d{9}$/)]],
      vatNumber: [''],
      amountExclTaxCentVal: [0, Validators.required],
      vatAmountCentVal: [0, Validators.required],
      amountInclTaxCentVal: [0, Validators.required],
      currency: ['EUR'],
      issueDate: [null, Validators.required],
      dueDate: [null]
    });
  }

  private loadInvoice() {
    this.loading = true;
    this.invoiceService.getInvoiceById(this.invoiceId).subscribe({
      next: (inv) => {
        this.confidenceScore = inv.confidenceScore || 0;
        this.extractionData = inv.extractionData;

        this.invoiceForm.patchValue({
          invoiceNumber: inv.invoiceNumber,
          issuerSiren: inv.issuerSiren,
          recipientSiren: inv.recipientSiren,
          vatNumber: inv.vatNumber,
          amountExclTaxCentVal: (inv.amountExclTaxCents || 0) / 100,
          vatAmountCentVal: (inv.vatAmountCents || 0) / 100,
          amountInclTaxCentVal: (inv.amountInclTaxCents || 0) / 100,
          currency: inv.currency,
          issueDate: inv.issueDate ? new Date(inv.issueDate) : null,
          dueDate: inv.dueDate ? new Date(inv.dueDate) : null
        });
        this.loading = false;
      },
      error: (err) => {
        this.messageService.add({ severity: 'error', summary: 'Erreur', detail: 'Impossible de charger la facture.' });
        this.loading = false;
      }
    });
  }

  getConfidenceClass(): string {
    if (this.confidenceScore >= 0.8) return 'bg-green-100 text-green-700';
    if (this.confidenceScore >= 0.5) return 'bg-orange-100 text-orange-700';
    return 'bg-red-100 text-red-700';
  }

  isSumInvalid(): boolean {
    const vals = this.invoiceForm.value;
    return Math.abs((vals.amountExclTaxCentVal + vals.vatAmountCentVal) - vals.amountInclTaxCentVal) > 0.01;
  }

  validate() {
    if (this.isSumInvalid()) {
      this.messageService.add({ severity: 'error', summary: 'Erreur Comptable', detail: 'La somme HT + TVA doit être égale au TTC.' });
      return;
    }

    const formVal = this.invoiceForm.value;
    const request: ValidateInvoiceRequest = {
      invoiceNumber: formVal.invoiceNumber,
      issuerSiren: formVal.issuerSiren,
      recipientSiren: formVal.recipientSiren,
      vatNumber: formVal.vatNumber,
      amountExclTaxCents: Math.round(formVal.amountExclTaxCentVal * 100),
      vatAmountCents: Math.round(formVal.vatAmountCentVal * 100),
      amountInclTaxCents: Math.round(formVal.amountInclTaxCentVal * 100),
      currency: formVal.currency,
      issueDate: formVal.issueDate ? formVal.issueDate.toISOString().split('T')[0] : null,
      dueDate: formVal.dueDate ? formVal.dueDate.toISOString().split('T')[0] : null
    };

    this.loading = true;
    this.invoiceService.validateInvoice(this.invoiceId, request).subscribe({
      next: () => {
        this.messageService.add({ severity: 'success', summary: 'Validée', detail: 'La facture a été enregistrée avec succès.' });
        setTimeout(() => this.router.navigate(['/dashboard']), 1000);
      },
      error: (err) => {
        this.messageService.add({ severity: 'error', summary: 'Erreur Backend', detail: err.error?.title || 'Échec de validation.' });
        this.loading = false;
      }
    });
  }

  reject() {
    this.invoiceService.changeStatus(this.invoiceId, 'rejected' as any, 'Rejet manuel lors de la validation').subscribe(() => {
      this.router.navigate(['/dashboard']);
    });
  }

  goBack() {
    this.router.navigate(['/dashboard']);
  }
}
