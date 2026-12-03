import { Component, Input, Output, EventEmitter, OnChanges, SimpleChanges } from '@angular/core';
import { PosService } from '../../../services/pos.service';
import { ReceiptPrintService } from '../../../shared/services/receipt-print.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

export interface SaleDetails {
  id: number;
  customerId: number | null;
  customerName: string;
  customerPhone: string | null;
  billNo: string;
  billDates: string;
  branchId: number | null;
  branchName: string | null;
  paymentMethod: string;
  paymentDetails: { paymentMethod: string; amount: number }[];
  subtotal: number;
  tax: number;
  total: number;
  discount: number;
  invoiceDiscountPercent: number;
  taxType: string | null;
  cgstAmount: number;
  sgstAmount: number;
  igstAmount: number;
  cashGiven: number;
  balanceGiven: number;
  totalInWords: string | null;
  status: number;
  createdByUserName: string | null;
  totalSavings: number;
  items: SaleItemDetails[];
  storeDetails: StoreDetails | null;
  barcodeData: string | null;
  qrCodeData: string | null;
}

export interface SaleItemDetails {
  itemId: number;
  itemName: string;
  regionalName: string | null;
  hsnCode: string | null;
  quantity: number;
  returnedQuantity: number;
  mrp: number;
  rate: number;
  savings: number;
  discountPercent: number;
  taxPercent: number;
  tax: number;
  amount: number;
  variantId: number | null;
  multiplier: number;
  variantName: string | null;
}

export interface StoreDetails {
  storeName: string | null;
  logo: string | null;
  address: string | null;
  city: string | null;
  phone: string | null;
  email: string | null;
  gstin: string | null;
  upiId: string | null;
  bankAccountNumber: string | null;
}

@Component({
  selector: 'app-invoice',
  standalone: false,
  templateUrl: './invoice.component.html',
  styleUrl: './invoice.component.scss'
})
export class InvoiceComponent implements OnChanges {
  @Input() billNo: string = '';
  @Output() close = new EventEmitter<void>();
  @Output() onNewSale = new EventEmitter<void>();

  invoice: SaleDetails | null = null;
  loading = true;
  error: string | null = null;

  // Bottom sheet states
  showPrintOptions = false;
  showShareOptions = false;
  useRegionalLanguage = false;

  constructor(
    private posService: PosService,
    private receiptPrintService: ReceiptPrintService,
    private toast: ToastService
  ) {}

  ngOnChanges(changes: SimpleChanges) {
    if (changes['billNo'] && this.billNo) {
      this.loadInvoice();
    }
  }

  loadInvoice() {
    this.loading = true;
    this.error = null;
    this.posService.getSaleByBillNo(this.billNo).subscribe({
      next: (data: SaleDetails) => {
        this.invoice = data;
        this.loading = false;
      },
      error: (err: any) => {
        this.error = getApiErrorMessage(err, 'Failed to load invoice details.');
        this.toast.error(this.error);
        this.loading = false;
      }
    });
  }

  get totalMRP(): number {
    if (!this.invoice) return 0;
    return this.invoice.items.reduce((sum, item) => sum + (item.mrp * item.quantity), 0);
  }

  get formattedDate(): string {
    if (!this.invoice?.billDates) return '';
    const d = new Date(this.invoice.billDates);
    const dd = String(d.getDate()).padStart(2, '0');
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const yyyy = d.getFullYear();
    const hh = String(d.getHours()).padStart(2, '0');
    const min = String(d.getMinutes()).padStart(2, '0');
    return `${dd}/${mm}/${yyyy} ${hh}:${min}`;
  }

  printInvoice() {
    this.showPrintOptions = true;
  }

  closePrintOptions() {
    this.showPrintOptions = false;
  }

  closeShareOptions() {
    this.showShareOptions = false;
  }

  toggleRegionalLanguage() {
    this.useRegionalLanguage = !this.useRegionalLanguage;
  }

  getItemDisplayName(item: SaleItemDetails): string {
    if (this.useRegionalLanguage && item.regionalName) {
      return item.regionalName;
    }
    return item.itemName;
  }

  previewThermalReceipt() {
    this.showPrintOptions = false;
    if (!this.invoice) return;
    this.receiptPrintService.printSalesInvoice(this.invoice, this.useRegionalLanguage);
  }

  printPdfInvoice() {
    this.showPrintOptions = false;
    if (!this.invoice) return;
    this.posService.regenerateInvoicePdf(this.invoice.billNo).subscribe({
      next: (res) => {
        if (res.success && res.pdfUrl) {
          window.open(res.pdfUrl, '_blank');
        }
      },
      error: () => {
        // Fallback to thermal receipt if PDF generation fails
        this.receiptPrintService.printSalesInvoice(this.invoice!, this.useRegionalLanguage);
      }
    });
  }

  openShareOptions() {
    this.showShareOptions = true;
  }

  get shareMessage(): string {
    if (!this.invoice) return '';
    return `Invoice ${this.invoice.billNo} - Total: ₹${this.invoice.total.toFixed(2)} - Date: ${this.formattedDate}`;
  }

  shareViaWhatsApp() {
    const phone = this.invoice?.customerPhone?.replace(/\D/g, '') || '';
    const message = encodeURIComponent(this.shareMessage);
    const url = phone
      ? `https://wa.me/${phone}?text=${message}`
      : `https://wa.me/?text=${message}`;
    window.open(url, '_blank');
    this.showShareOptions = false;
  }

  shareViaSMS() {
    const phone = this.invoice?.customerPhone || '';
    const message = encodeURIComponent(this.shareMessage);
    window.open(`sms:${phone}?body=${message}`, '_self');
    this.showShareOptions = false;
  }

  shareViaEmail() {
    const subject = encodeURIComponent(`Invoice ${this.invoice?.billNo || ''}`);
    const body = encodeURIComponent(this.shareMessage);
    window.open(`mailto:?subject=${subject}&body=${body}`, '_self');
    this.showShareOptions = false;
  }

  sharePdfInvoice() {
    if (!this.invoice) {
      this.showShareOptions = false;
      return;
    }
    this.posService.regenerateInvoicePdf(this.invoice.billNo).subscribe({
      next: (res) => {
        if (res.success && res.pdfUrl) {
          if (navigator.share) {
            navigator.share({
              title: `Invoice ${this.invoice?.billNo || ''}`,
              text: this.shareMessage,
              url: res.pdfUrl
            }).catch(() => {});
          } else {
            window.open(res.pdfUrl, '_blank');
          }
        }
        this.showShareOptions = false;
      },
      error: () => {
        this.showShareOptions = false;
      }
    });
  }

  closeOverlay() {
    this.close.emit();
  }

  newSale() {
    this.onNewSale.emit();
  }
}
