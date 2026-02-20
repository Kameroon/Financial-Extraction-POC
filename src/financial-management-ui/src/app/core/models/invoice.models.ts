export enum InvoiceStatus {
    Draft = 'draft',
    Submitted = 'submitted',
    Received = 'received',
    Rejected = 'rejected',
    Paid = 'paid'
}

export interface InvoiceSummary {
    id: string;
    invoiceNumber: string | null;
    issuerSiren: string | null;
    amountInclTaxCents: number | null;
    currency: string;
    issueDate: string | null;
    dueDate: string | null;
    status: InvoiceStatus;
    confidenceScore: number | null;
    createdAt: string;
}

export interface InvoiceDetail extends InvoiceSummary {
    fileHashId: string;
    recipientSiren: string | null;
    vatNumber: string | null;
    amountExclTaxCents: number | null;
    vatAmountCents: number | null;
    extractionData: any | null;
    updatedAt: string;
    fileName: string;
}

export interface ValidateInvoiceRequest {
    invoiceNumber: string | null;
    issuerSiren: string | null;
    recipientSiren: string | null;
    vatNumber: string | null;
    amountExclTaxCents: number | null;
    vatAmountCents: number | null;
    amountInclTaxCents: number | null;
    currency: string;
    issueDate: string | null;
    dueDate: string | null;
}

export interface UploadResponse {
    fileHashId: string;
    invoiceId: string;
    message: string;
}

export interface AuditLog {
    id: string;
    action: string;
    statusBefore: InvoiceStatus | null;
    statusAfter: InvoiceStatus | null;
    details: any;
    userId: string;
    actionDate: string;
}
