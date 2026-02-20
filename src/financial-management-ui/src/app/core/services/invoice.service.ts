import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
    InvoiceDetail,
    InvoiceSummary,
    InvoiceStatus,
    UploadResponse,
    ValidateInvoiceRequest,
    AuditLog
} from '../models/invoice.models';

@Injectable({
    providedIn: 'root'
})
export class InvoiceService {
    private http = inject(HttpClient);
    // URL de base de l'API (à configurer via environnement en production)
    private apiUrl = 'http://localhost:49729/api/invoices';

    /**
     * Récupère la liste des factures d'un utilisateur, avec filtre optionnel par statut.
     * Performance : L'API backend utilise IAsyncEnumerable pour le streaming.
     */
    getInvoices(status?: InvoiceStatus): Observable<InvoiceSummary[]> {
        let params = new HttpParams();
        if (status) {
            params = params.set('status', status);
        }
        // Journalisation du chargement des factures
        console.log(`[InvoiceService] Chargement des factures (Statut: ${status || 'Tous'})`);
        return this.http.get<InvoiceSummary[]>(this.apiUrl, { params });
    }

    /**
     * Récupère le détail complet d'une facture.
     */
    getInvoiceById(id: string): Observable<InvoiceDetail> {
        return this.http.get<InvoiceDetail>(`${this.apiUrl}/${id}`);
    }

    /**
     * Upload d'un fichier PDF avec extraction IA immédiate.
     * Sécurité : Utilisation de FormData pour le transfert de fichiers.
     */
    uploadInvoice(file: File): Observable<UploadResponse> {
        const formData = new FormData();
        formData.append('file', file);
        // Journalisation de l'upload
        console.log(`[InvoiceService] Upload du fichier : ${file.name}`);
        return this.http.post<UploadResponse>(`${this.apiUrl}/upload`, formData);
    }

    /**
     * Valide les données d'une facture en brouillon après correction humaine.
     * Vérifie la cohérence comptable côté backend.
     */
    validateInvoice(id: string, request: ValidateInvoiceRequest): Observable<any> {
        return this.http.put(`${this.apiUrl}/${id}/validate`, request);
    }

    /**
     * Change le statut d'une facture (Cycle de vie 2026).
     */
    changeStatus(id: string, newStatus: InvoiceStatus, comment?: string): Observable<any> {
        return this.http.put(`${this.apiUrl}/${id}/status`, { newStatus, comment });
    }

    /**
     * Récupère l'historique d'audit (PAF) d'une facture.
     */
    getAuditLogs(id: string): Observable<AuditLog[]> {
        return this.http.get<AuditLog[]>(`${this.apiUrl}/${id}/audit`);
    }

    /**
     * Récupère l'URL de téléchargement du PDF généré par QuestPDF (Résumé).
     */
    getPdfUrl(id: string): string {
        return `${this.apiUrl}/${id}/pdf`;
    }

    /**
     * Récupère l'URL du PDF original stocké en base (Source).
     */
    getOriginalPdfUrl(id: string): string {
        return `${this.apiUrl}/${id}/original`;
    }

    /**
     * Supprime une facture et ses logs d'audit.
     */
    deleteInvoice(id: string): Observable<any> {
        return this.http.delete(`${this.apiUrl}/${id}`);
    }
}
