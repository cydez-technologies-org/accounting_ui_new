import { Injectable } from '@angular/core';
import {
  ReceiptTemplateService,
  ReceiptDefaultSettings,
  ReceiptSettingsDto,
} from '../../settings/services/receipt-template.service';
import { PurchaseHeaderDto, PurchaseItemDto } from '../../purchase/services/purchase.service';
import { SaleDetails, SaleItemDetails } from '../../sales/components/invoice/invoice.component';
import { ActivityTrackingService } from './activity-tracking.service';
import { LocalPrintService } from '../../settings/services/local-print.service';

/**
 * Service that generates a thermal-receipt HTML from the currently applied
 * receipt-template settings and prints it via Local Print Service when available,
 * falling back to hidden iframe + window.print() when the service is offline.
 */
@Injectable({ providedIn: 'root' })
export class ReceiptPrintService {
  private cachedSettings: ReceiptSettingsDto | null = null;

  constructor(
    private readonly receiptTemplateService: ReceiptTemplateService,
    private readonly activityTracking: ActivityTrackingService,
    private readonly localPrintService: LocalPrintService
  ) {}

  // ── Public API ───────────────────────────────────────────────

  /**
   * Print a purchase invoice using the applied receipt template.
   * Fetches the latest settings, builds the receipt HTML,
   * and opens the browser print dialog.
   */
  printPurchaseInvoice(purchase: PurchaseHeaderDto): void {
    this.activityTracking.logPrintReceipt(purchase.invoiceNumber || '', purchase.grandTotal || 0, 'Purchase');
    this.receiptTemplateService.getSettings().subscribe({
      next: (res) => {
        this.cachedSettings = res.data;
        const html = this.buildReceiptHtml(purchase, res.data.defaultSettings, res.data.paperSize);
        this.printHtml(html);
      },
      error: (err) => {
        console.error('Failed to load receipt settings, printing with defaults', err);
        // Fallback — print with a sensible default
        const fallback = this.getDefaultSettings();
        const html = this.buildReceiptHtml(purchase, fallback, '80mm');
        this.printHtml(html);
      },
    });
  }

  /**
   * Print a sales invoice using the applied receipt template.
   * Fetches the latest settings, builds the receipt HTML,
   * and opens the browser print dialog.
   */
  printSalesInvoice(sale: SaleDetails, useRegionalLanguage = false): void {
    this.activityTracking.logPrintReceipt(sale.billNo || '', sale.total || 0, 'Sales');
    this.receiptTemplateService.getSettings().subscribe({
      next: (res) => {
        this.cachedSettings = res.data;
        const html = this.buildSalesReceiptHtml(sale, res.data.defaultSettings, res.data.paperSize, useRegionalLanguage);
        this.printHtml(html);
      },
      error: (err) => {
        console.error('Failed to load receipt settings, printing with defaults', err);
        const fallback = this.getDefaultSettings();
        const html = this.buildSalesReceiptHtml(sale, fallback, '80mm', useRegionalLanguage);
        this.printHtml(html);
      },
    });
  }

  // ── HTML Builder ─────────────────────────────────────────────

  private buildSalesReceiptHtml(
    sale: SaleDetails,
    s: ReceiptDefaultSettings,
    paperSize: string,
    useRegionalLanguage: boolean
  ): string {
    const width = paperSize === '58mm' ? '58mm' : '80mm';
    const fontBase = paperSize === '58mm' ? '10px' : '12px';
    const invoiceDate = this.formatDate(sale.billDates);
    const itemsHtml = sale.items.map((item) => this.buildSaleItemRow(item, s, useRegionalLanguage)).join('');
    const store = sale.storeDetails;

    return `
<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<title>Receipt - ${this.escHtml(sale.billNo)}</title>
<style>
  @page { size: ${width} auto; margin: 2mm; }

  * { box-sizing: border-box; margin: 0; padding: 0; }

  body {
    font-family: 'Courier New', Courier, monospace;
    font-size: ${fontBase};
    width: ${width};
    color: #000;
    background: #fff;
    -webkit-print-color-adjust: exact;
    print-color-adjust: exact;
  }

  .receipt { padding: 2mm; }

  .center { text-align: center; }
  .bold   { font-weight: bold; }
  .row    { display: flex; justify-content: space-between; padding: 1px 0; }
  .divider { border-top: 1px dashed #000; margin: 3px 0; }
  .divider-text { text-align: center; font-weight: bold; margin: 3px 0; }

  .tbl { width: 100%; border-collapse: collapse; }
  .tbl th, .tbl td { padding: 1px 2px; font-size: inherit; }
  .tbl th { text-align: left; border-bottom: 1px dashed #000; }
  .tbl td { vertical-align: top; }
  .tbl .r { text-align: right; }

  .total-row { font-weight: bold; font-size: 1.15em; }
  .savings { font-weight: bold; margin: 3px 0; }
  .footer-msg { margin-top: 4px; font-size: 0.9em; }
</style>
</head>
<body>
<div class="receipt">

${s.showLogo && store?.logo ? `<div class="center" style="margin-bottom:4px;"><img src="${store.logo}" style="max-width:80%;max-height:60px;" /></div>` : ''}

${s.header.showStoreName ? `<div class="center bold" style="font-size:1.3em;">${this.escHtml(store?.storeName || '')}</div>` : ''}
${s.header.showStoreAddress ? `<div class="center">${this.escHtml(store?.address || '')}${store?.city ? ', ' + this.escHtml(store.city) : ''}</div>` : ''}
${s.header.showStorePhone ? `<div class="center">Tel: ${this.escHtml(store?.phone || '')}</div>` : ''}
${s.header.showGstNumber && store?.gstin ? `<div class="center">GSTIN: ${this.escHtml(store.gstin)}</div>` : ''}

<div class="divider-text">--- SALES INVOICE ---</div>

<div class="row"><span>Bill No:</span><span>${this.escHtml(sale.billNo)}</span></div>
<div class="row"><span>Date:</span><span>${invoiceDate}</span></div>
${s.header.showCustomerName ? `<div class="row"><span>Customer:</span><span>${this.escHtml(sale.customerName || 'Walk-In Customer')}</span></div>` : ''}
${sale.branchName ? `<div class="row"><span>Branch:</span><span>${this.escHtml(sale.branchName)}</span></div>` : ''}

<div class="divider"></div>

<table class="tbl">
  <thead>
    <tr>
      <th>ITEM</th>
      ${s.itemColumns.showHsn ? '<th>HSN</th>' : ''}
      <th class="r">QTY</th>
      ${s.itemColumns.showMrp ? '<th class="r">MRP</th>' : ''}
      ${s.itemColumns.showRate ? '<th class="r">RATE</th>' : ''}
      ${s.itemColumns.showTotal !== false ? '<th class="r">AMT</th>' : ''}
    </tr>
  </thead>
  <tbody>
    ${itemsHtml}
  </tbody>
</table>

<div class="divider"></div>

${s.showMrp ? `<div class="row"><span>Total MRP:</span><span>\u20B9${this.fmt(this.saleTotalMrp(sale))}</span></div>` : ''}
<div class="row"><span>Subtotal:</span><span>\u20B9${this.fmt(sale.subtotal)}</span></div>

${s.showTaxBreakdown ? this.buildSaleTaxRows(sale) : ''}

${sale.discount > 0 ? `<div class="row"><span>Discount:</span><span>-\u20B9${this.fmt(sale.discount)}</span></div>` : ''}

<div class="divider"></div>
<div class="row total-row"><span>TOTAL:</span><span>\u20B9${this.fmt(sale.total)}</span></div>

${s.showAmountInWords ? `<div class="center" style="margin:3px 0;"><em>${sale.totalInWords || this.amountInWords(sale.total)}</em></div>` : ''}

${s.showSavings && sale.totalSavings > 0 ? `<div class="center savings">*** You Saved \u20B9${this.fmt(sale.totalSavings)}! ***</div>` : ''}

<div class="row"><span>Payment:</span><span>${this.escHtml(sale.paymentMethod)}</span></div>
${sale.taxType ? `<div class="row"><span>Tax Type:</span><span>${this.escHtml(sale.taxType)}</span></div>` : ''}

${s.showCashReceived && sale.cashGiven > 0 ? `<div class="row"><span>Cash Received:</span><span>\u20B9${this.fmt(sale.cashGiven)}</span></div>` : ''}
${s.showBalanceGiven && sale.balanceGiven > 0 ? `<div class="row"><span>Balance Given:</span><span>\u20B9${this.fmt(sale.balanceGiven)}</span></div>` : ''}

<div class="divider"></div>

${s.showBarcode ? `<div class="center" style="margin:4px 0;font-size:0.85em;">||||||||||||||||||||<br/><small>BLX-${this.escHtml(sale.billNo)}-${this.fmt(sale.total)}</small></div>` : ''}
${s.showQrCode ? '<div class="center" style="margin:4px 0;font-size:2em;">\u28FF\u28FF\u28FF<br/><small style="font-size:0.4em;">Scan for UPI Payment</small></div>' : ''}

${s.footer.showReturnPolicy ? `
<div class="divider"></div>
<div class="center footer-msg"><strong>RETURN POLICY:</strong><br/>${this.escHtml(s.footer.returnPolicyText || 'Returns accepted within 7 days with receipt.')}</div>
` : ''}

${s.footer.showThankYouMessage ? `<div class="center footer-msg">${this.escHtml(s.footer.thankYouMessage || 'Thank you for your purchase!')}</div>` : ''}

${s.footer.customMessage ? `<div class="center footer-msg">${this.escHtml(s.footer.customMessage)}</div>` : ''}

</div>
</body>
</html>`;
  }

  private buildSaleItemRow(item: SaleItemDetails, s: ReceiptDefaultSettings, useRegionalLanguage: boolean): string {
    const name = useRegionalLanguage && item.regionalName ? item.regionalName : item.itemName;
    return `
    <tr>
      <td>${this.escHtml(name)}</td>
      ${s.itemColumns.showHsn ? `<td>${this.escHtml(item.hsnCode || '')}</td>` : ''}
      <td class="r">${item.quantity}</td>
      ${s.itemColumns.showMrp ? `<td class="r">${this.fmt(item.mrp)}</td>` : ''}
      ${s.itemColumns.showRate ? `<td class="r">${this.fmt(item.rate)}</td>` : ''}
      ${s.itemColumns.showTotal !== false ? `<td class="r">${this.fmt(item.amount)}</td>` : ''}
    </tr>`;
  }

  private buildSaleTaxRows(sale: SaleDetails): string {
    let html = '';
    if (sale.cgstAmount > 0) {
      html += `<div class="row"><span>CGST:</span><span>\u20B9${this.fmt(sale.cgstAmount)}</span></div>`;
    }
    if (sale.sgstAmount > 0) {
      html += `<div class="row"><span>SGST:</span><span>\u20B9${this.fmt(sale.sgstAmount)}</span></div>`;
    }
    if (sale.igstAmount > 0) {
      html += `<div class="row"><span>IGST:</span><span>\u20B9${this.fmt(sale.igstAmount)}</span></div>`;
    }
    if (!html) {
      html = `<div class="row"><span>Tax:</span><span>\u20B9${this.fmt(sale.tax)}</span></div>`;
    }
    return html;
  }

  private saleTotalMrp(sale: SaleDetails): number {
    return sale.items.reduce((sum, item) => sum + (item.mrp * item.quantity), 0);
  }

  private buildReceiptHtml(
    p: PurchaseHeaderDto,
    s: ReceiptDefaultSettings,
    paperSize: string
  ): string {
    const width = paperSize === '58mm' ? '58mm' : '80mm';
    const fontBase = paperSize === '58mm' ? '10px' : '12px';

    const invoiceDate = this.formatDate(p.invoiceDate);
    const itemsHtml = p.purchaseItems.map((item) => this.buildItemRow(item, s)).join('');

    return `
<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<title>Receipt - ${this.escHtml(p.invoiceNumber)}</title>
<style>
  @page { size: ${width} auto; margin: 2mm; }

  * { box-sizing: border-box; margin: 0; padding: 0; }

  body {
    font-family: 'Courier New', Courier, monospace;
    font-size: ${fontBase};
    width: ${width};
    color: #000;
    background: #fff;
    -webkit-print-color-adjust: exact;
    print-color-adjust: exact;
  }

  .receipt { padding: 2mm; }

  .center { text-align: center; }
  .bold   { font-weight: bold; }
  .row    { display: flex; justify-content: space-between; padding: 1px 0; }
  .divider { border-top: 1px dashed #000; margin: 3px 0; }
  .divider-text { text-align: center; font-weight: bold; margin: 3px 0; }

  /* Item table */
  .tbl { width: 100%; border-collapse: collapse; }
  .tbl th, .tbl td { padding: 1px 2px; font-size: inherit; }
  .tbl th { text-align: left; border-bottom: 1px dashed #000; }
  .tbl td { vertical-align: top; }
  .tbl .r { text-align: right; }

  .total-row { font-weight: bold; font-size: 1.15em; }
  .savings { font-weight: bold; margin: 3px 0; }
  .footer-msg { margin-top: 4px; font-size: 0.9em; }
</style>
</head>
<body>
<div class="receipt">

${s.showLogo ? '<div class="center" style="margin-bottom:4px;">[LOGO]</div>' : ''}

${s.header.showStoreName ? '<div class="center bold" style="font-size:1.3em;">BILLEX STORE</div>' : ''}
${s.header.showStoreAddress ? '<div class="center">123 Main Street, City</div>' : ''}
${s.header.showStorePhone ? '<div class="center">Tel: +91 98765 43210</div>' : ''}
${s.header.showGstNumber ? '<div class="center">GSTIN: 33AABCT1234E1ZH</div>' : ''}

<div class="divider-text">--- PURCHASE INVOICE ---</div>

<div class="row"><span>Bill No:</span><span>${this.escHtml(p.invoiceNumber)}</span></div>
<div class="row"><span>Date:</span><span>${invoiceDate}</span></div>
<div class="row"><span>Vendor:</span><span>${this.escHtml(p.vendorName)}</span></div>
<div class="row"><span>Branch:</span><span>${this.escHtml(p.branchName)}</span></div>

<div class="divider"></div>

<table class="tbl">
  <thead>
    <tr>
      <th>ITEM</th>
      ${s.itemColumns.showHsn ? '<th>HSN</th>' : ''}
      <th class="r">QTY</th>
      ${s.itemColumns.showMrp ? '<th class="r">MRP</th>' : ''}
      ${s.itemColumns.showRate ? '<th class="r">RATE</th>' : ''}
      ${s.itemColumns.showTotal !== false ? '<th class="r">AMT</th>' : ''}
    </tr>
  </thead>
  <tbody>
    ${itemsHtml}
  </tbody>
</table>

<div class="divider"></div>

${s.showMrp ? `<div class="row"><span>Total MRP:</span><span>₹${this.fmt(this.totalMrp(p))}</span></div>` : ''}
<div class="row"><span>Subtotal:</span><span>₹${this.fmt(p.subTotal)}</span></div>

${s.showTaxBreakdown ? this.buildTaxRows(p) : ''}

${p.discountAmount > 0 ? `<div class="row"><span>Discount:</span><span>-₹${this.fmt(p.discountAmount)}</span></div>` : ''}

<div class="divider"></div>
<div class="row total-row"><span>TOTAL:</span><span>₹${this.fmt(p.grandTotal)}</span></div>

${s.showAmountInWords ? `<div class="center" style="margin:3px 0;"><em>${this.amountInWords(p.grandTotal)}</em></div>` : ''}

${s.showSavings && p.discountAmount > 0 ? `<div class="center savings">*** You Saved ₹${this.fmt(p.discountAmount)}! ***</div>` : ''}

<div class="row"><span>Payment:</span><span>${this.escHtml(p.paymentType)}</span></div>
<div class="row"><span>Tax Type:</span><span>${this.escHtml(p.taxType)}</span></div>

<div class="divider"></div>

${s.showBarcode ? `<div class="center" style="margin:4px 0;font-size:0.85em;">||||||||||||||||||||<br/><small>BLX-${this.escHtml(p.invoiceNumber)}-${this.fmt(p.grandTotal)}</small></div>` : ''}
${s.showQrCode ? '<div class="center" style="margin:4px 0;font-size:2em;">⣿⣿⣿<br/><small style="font-size:0.4em;">Scan for UPI Payment</small></div>' : ''}

${s.footer.showReturnPolicy ? `
<div class="divider"></div>
<div class="center footer-msg"><strong>RETURN POLICY:</strong><br/>${this.escHtml(s.footer.returnPolicyText || 'Returns accepted within 7 days with receipt.')}</div>
` : ''}

${s.footer.showThankYouMessage ? `<div class="center footer-msg">${this.escHtml(s.footer.thankYouMessage || 'Thank you for your business!')}</div>` : ''}

${s.footer.customMessage ? `<div class="center footer-msg">${this.escHtml(s.footer.customMessage)}</div>` : ''}

</div>
</body>
</html>`;
  }

  // ── Item row builder ─────────────────────────────────────────

  private buildItemRow(item: PurchaseItemDto, s: ReceiptDefaultSettings): string {
    return `
    <tr>
      <td>${this.escHtml(item.itemName)}</td>
      ${s.itemColumns.showHsn ? `<td>${item.itemCode || ''}</td>` : ''}
      <td class="r">${item.quantity}</td>
      ${s.itemColumns.showMrp ? `<td class="r">${this.fmt(item.mrp)}</td>` : ''}
      ${s.itemColumns.showRate ? `<td class="r">${this.fmt(item.rate)}</td>` : ''}
      ${s.itemColumns.showTotal !== false ? `<td class="r">${this.fmt(item.lineTotal)}</td>` : ''}
    </tr>`;
  }

  // ── Tax rows ─────────────────────────────────────────────────

  private buildTaxRows(p: PurchaseHeaderDto): string {
    let html = '';
    if (p.cgstAmount > 0) {
      html += `<div class="row"><span>CGST:</span><span>₹${this.fmt(p.cgstAmount)}</span></div>`;
    }
    if (p.sgstAmount > 0) {
      html += `<div class="row"><span>SGST:</span><span>₹${this.fmt(p.sgstAmount)}</span></div>`;
    }
    if (p.igstAmount > 0) {
      html += `<div class="row"><span>IGST:</span><span>₹${this.fmt(p.igstAmount)}</span></div>`;
    }
    if (!html) {
      html = `<div class="row"><span>Tax:</span><span>₹${this.fmt(p.taxAmount)}</span></div>`;
    }
    return html;
  }

  // ── Print: try local service first, fall back to browser ──

  private printHtml(html: string): void {
    this.localPrintService.checkHealth().subscribe(online => {
      if (online) {
        this.localPrintService.printHtml(html).subscribe(result => {
          if (!result.success) {
            console.warn('Local print service failed, falling back to browser print:', result.error);
            this.browserPrintHtml(html);
          }
        });
      } else {
        this.browserPrintHtml(html);
      }
    });
  }

  private browserPrintHtml(html: string): void {
    const iframe = document.createElement('iframe');
    iframe.style.position = 'fixed';
    iframe.style.right = '0';
    iframe.style.bottom = '0';
    iframe.style.width = '0';
    iframe.style.height = '0';
    iframe.style.border = 'none';
    document.body.appendChild(iframe);

    const doc = iframe.contentWindow?.document;
    if (!doc) {
      console.error('Could not access iframe document');
      document.body.removeChild(iframe);
      return;
    }

    doc.open();
    doc.write(html);
    doc.close();

    // Wait for content to render then trigger print
    let printed = false;

    iframe.contentWindow!.onload = () => {
      setTimeout(() => {
        if (printed) return;
        printed = true;
        iframe.contentWindow!.focus();
        iframe.contentWindow!.print();
        // Clean up after print dialog closes
        setTimeout(() => {
          if (iframe.parentNode) {
            document.body.removeChild(iframe);
          }
        }, 1000);
      }, 250);
    };

    // Fallback if onload doesn't fire (some browsers)
    setTimeout(() => {
      if (printed) return;
      printed = true;
      try {
        iframe.contentWindow!.focus();
        iframe.contentWindow!.print();
      } catch { /* iframe may already be removed */ }
      setTimeout(() => {
        if (iframe.parentNode) {
          document.body.removeChild(iframe);
        }
      }, 1000);
    }, 1500);
  }

  // ── Helpers ──────────────────────────────────────────────────

  private totalMrp(p: PurchaseHeaderDto): number {
    return p.purchaseItems.reduce((sum, item) => sum + (item.mrp * item.quantity), 0);
  }

  private fmt(value: number): string {
    return (value || 0).toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
  }

  private formatDate(iso: string): string {
    if (!iso) return '';
    const d = new Date(iso);
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: '2-digit', year: 'numeric' })
      + ' ' + d.toLocaleTimeString('en-IN', { hour: '2-digit', minute: '2-digit' });
  }

  private escHtml(text: string | null | undefined): string {
    if (!text) return '';
    return text
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  /** Convert number to Indian-style words (basic implementation) */
  private amountInWords(amount: number): string {
    const ones = ['', 'One', 'Two', 'Three', 'Four', 'Five', 'Six', 'Seven', 'Eight', 'Nine',
      'Ten', 'Eleven', 'Twelve', 'Thirteen', 'Fourteen', 'Fifteen', 'Sixteen', 'Seventeen',
      'Eighteen', 'Nineteen'];
    const tens = ['', '', 'Twenty', 'Thirty', 'Forty', 'Fifty', 'Sixty', 'Seventy', 'Eighty', 'Ninety'];

    const num = Math.round(amount);
    if (num === 0) return 'Rupees Zero Only';

    const convert = (n: number): string => {
      if (n < 20) return ones[n];
      if (n < 100) return tens[Math.floor(n / 10)] + (n % 10 ? ' ' + ones[n % 10] : '');
      if (n < 1000) return ones[Math.floor(n / 100)] + ' Hundred' + (n % 100 ? ' and ' + convert(n % 100) : '');
      if (n < 100000) return convert(Math.floor(n / 1000)) + ' Thousand' + (n % 1000 ? ' ' + convert(n % 1000) : '');
      if (n < 10000000) return convert(Math.floor(n / 100000)) + ' Lakh' + (n % 100000 ? ' ' + convert(n % 100000) : '');
      return convert(Math.floor(n / 10000000)) + ' Crore' + (n % 10000000 ? ' ' + convert(n % 10000000) : '');
    };

    return 'Rupees ' + convert(num) + ' Only';
  }

  // ── Cake Order Receipt ──────────────────────────────────────

  /**
   * Print a cake order advance receipt
   */
  printCakeOrderAdvanceReceipt(order: any): void {
    this.receiptTemplateService.getSettings().subscribe({
      next: (res) => {
        const html = this.buildCakeOrderReceiptHtml(order, 'ADVANCE', res.data.defaultSettings, res.data.paperSize);
        this.printHtml(html);
      },
      error: () => {
        const fallback = this.getDefaultSettings();
        const html = this.buildCakeOrderReceiptHtml(order, 'ADVANCE', fallback, '80mm');
        this.printHtml(html);
      }
    });
  }

  /**
   * Print a cake order balance/delivery receipt
   */
  printCakeOrderBalanceReceipt(order: any): void {
    this.receiptTemplateService.getSettings().subscribe({
      next: (res) => {
        const html = this.buildCakeOrderReceiptHtml(order, 'BALANCE', res.data.defaultSettings, res.data.paperSize);
        this.printHtml(html);
      },
      error: () => {
        const fallback = this.getDefaultSettings();
        const html = this.buildCakeOrderReceiptHtml(order, 'BALANCE', fallback, '80mm');
        this.printHtml(html);
      }
    });
  }

  private buildCakeOrderReceiptHtml(
    order: any,
    receiptType: 'ADVANCE' | 'BALANCE',
    s: ReceiptDefaultSettings,
    paperSize: string
  ): string {
    const width = paperSize === '58mm' ? '58mm' : '80mm';
    const fontBase = paperSize === '58mm' ? '10px' : '12px';
    const now = new Date();
    const dateStr = now.toLocaleDateString('en-GB', { day: '2-digit', month: '2-digit', year: 'numeric' })
      + ' ' + now.toLocaleTimeString('en-IN', { hour: '2-digit', minute: '2-digit' });
    const deliveryDate = order.deliveryDate ? new Date(order.deliveryDate).toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' }) : '';

    const isAdvance = receiptType === 'ADVANCE';
    const title = isAdvance ? 'CAKE ORDER - ADVANCE RECEIPT' : 'CAKE ORDER - DELIVERY RECEIPT';
    const paidAmount = isAdvance ? order.advanceAmount : order.balanceAmount;
    const paymentMethod = isAdvance ? (order.advancePaymentMethod || 'Cash') : (order.balancePaymentMethod || 'Cash');

    // Convert "HH:mm" (24h) → "h:mm AM/PM"
    const formatTime12h = (t: string): string => {
      if (!t) return '';
      const [hStr, mStr] = t.split(':');
      let h = parseInt(hStr, 10);
      const m = mStr || '00';
      const ampm = h >= 12 ? 'PM' : 'AM';
      h = h % 12 || 12;
      return `${h}:${m} ${ampm}`;
    };
    const deliveryTime12h = formatTime12h(order.deliveryTime);

    const itemsHtml = (order.items || []).map((item: any, i: number) => `
    <tr>
      <td>${i + 1}</td>
      <td>${this.escHtml(item.cakeName)}${item.cakeFlavour ? '<br/><small>' + this.escHtml(item.cakeFlavour) + '</small>' : ''}</td>
      <td class="r">${this.escHtml(item.weight)}</td>
      <td class="r">${item.quantity}</td>
      <td class="r">${this.fmt(item.rate)}</td>
      <td class="r">${this.fmt(item.amount)}</td>
    </tr>
    ${item.remarks ? `<tr><td colspan="6" style="font-size:0.85em;padding:0 2px 3px;">✍ ${this.escHtml(item.remarks)}</td></tr>` : ''}`
    ).join('');

    // Extra items added during delivery conversion
    const extraItems: any[] = order.extraItems || [];
    const extraItemsHtml = extraItems.map((item: any, i: number) => `
    <tr>
      <td>${(order.items || []).length + i + 1}</td>
      <td>${this.escHtml(item.itemName || item.cakeName || '')}</td>
      <td class="r">—</td>
      <td class="r">${item.quantity}</td>
      <td class="r">${this.fmt(item.rate)}</td>
      <td class="r">${this.fmt(item.amount)}</td>
    </tr>`
    ).join('');

    const extraItemsTotal: number = order.extraItemsTotal ?? extraItems.reduce((s: number, i: any) => s + (i.amount || 0), 0);
    const grandTotal: number = order.grandTotal ?? order.totalAmount;
    const finalBalance: number = order.finalBalance ?? order.balanceAmount;

    const store = order.storeDetails;

    return `
<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<title>${title} - ${this.escHtml(order.orderNo)}</title>
<style>
  @page { size: ${width} auto; margin: 2mm; }
  * { box-sizing: border-box; margin: 0; padding: 0; }
  body {
    font-family: 'Courier New', Courier, monospace;
    font-size: ${fontBase}; width: ${width};
    color: #000; background: #fff;
    -webkit-print-color-adjust: exact; print-color-adjust: exact;
  }
  .receipt { padding: 2mm; }
  .center { text-align: center; }
  .bold { font-weight: bold; }
  .row { display: flex; justify-content: space-between; padding: 1px 0; }
  .divider { border-top: 1px dashed #000; margin: 3px 0; }
  .divider-text { text-align: center; font-weight: bold; margin: 3px 0; }
  .tbl { width: 100%; border-collapse: collapse; }
  .tbl th, .tbl td { padding: 1px 2px; font-size: inherit; }
  .tbl th { text-align: left; border-bottom: 1px dashed #000; }
  .tbl td { vertical-align: top; }
  .tbl .r { text-align: right; }
  .total-row { font-weight: bold; font-size: 1.15em; }
  .highlight { font-weight: bold; font-size: 1.2em; }
  .footer-msg { margin-top: 4px; font-size: 0.9em; }
</style>
</head>
<body>
<div class="receipt">

${s.showLogo && store?.logo ? `<div class="center" style="margin-bottom:4px;"><img src="${store.logo}" style="max-width:80%;max-height:60px;" /></div>` : ''}
${s.header.showStoreName ? `<div class="center bold" style="font-size:1.3em;">${this.escHtml(store?.storeName || '')}</div>` : ''}
${s.header.showStoreAddress ? `<div class="center">${this.escHtml(store?.address || '')}${store?.city ? ', ' + this.escHtml(store.city) : ''}</div>` : ''}
${s.header.showStorePhone ? `<div class="center">Tel: ${this.escHtml(store?.phone || '')}</div>` : ''}

<div class="divider-text">--- ${title} ---</div>

<div class="row"><span>Order No:</span><span class="bold">${this.escHtml(order.orderNo)}</span></div>
<div class="row"><span>Date:</span><span>${dateStr}</span></div>
<div class="row"><span>Customer:</span><span>${this.escHtml(order.customerName)}</span></div>
${order.customerPhone ? `<div class="row"><span>Phone:</span><span>${this.escHtml(order.customerPhone)}</span></div>` : ''}
<div class="row"><span>Delivery:</span><span class="bold">${deliveryDate}${deliveryTime12h ? ' ' + this.escHtml(deliveryTime12h) : ''}</span></div>

<div class="divider"></div>

<table class="tbl">
  <thead>
    <tr>
      <th>#</th>
      <th>CAKE</th>
      <th class="r">WT</th>
      <th class="r">QTY</th>
      <th class="r">RATE</th>
      <th class="r">AMT</th>
    </tr>
  </thead>
  <tbody>
    ${itemsHtml}
    ${extraItemsHtml}
    ${!isAdvance && extraItems.length > 0 ? `<tr><td colspan="6" style="border-top:1px dashed #000;font-size:0.85em;padding:2px 2px 0;">* Extra items added at delivery</td></tr>` : ''}
  </tbody>
</table>

<div class="divider"></div>

${!isAdvance && extraItems.length > 0 ? `
<div class="row"><span>Cake Order Total:</span><span>₹${this.fmt(order.totalAmount)}</span></div>
<div class="row"><span>Extra Items:</span><span>+ ₹${this.fmt(extraItemsTotal)}</span></div>
<div class="row total-row"><span>GRAND TOTAL:</span><span>₹${this.fmt(grandTotal)}</span></div>
` : `
<div class="row total-row"><span>ORDER TOTAL:</span><span>₹${this.fmt(grandTotal)}</span></div>
`}

<div class="divider"></div>

<div class="row"><span>Advance Paid:</span><span>₹${this.fmt(order.advanceAmount)}</span></div>
<div class="row"><span>Balance Due:</span><span>₹${this.fmt(finalBalance)}</span></div>

<div class="divider"></div>

<div class="row highlight">
  <span>${isAdvance ? 'ADVANCE PAID:' : 'BALANCE PAID:'}</span>
  <span>₹${this.fmt(isAdvance ? paidAmount : finalBalance)}</span>
</div>
<div class="row"><span>Payment Mode:</span><span>${this.escHtml(paymentMethod)}</span></div>

${!isAdvance ? `
<div class="divider"></div>
<div class="center bold" style="font-size:1.1em;">*** FULLY PAID ***</div>
` : `
<div class="divider"></div>
<div class="center bold">Balance \u20B9${this.fmt(order.balanceAmount)} due on delivery</div>
<div class="center">${deliveryDate}${deliveryTime12h ? ' at ' + this.escHtml(deliveryTime12h) : ''}</div>
`}

${order.remarks ? `
<div class="divider"></div>
<div class="row"><span>Remarks:</span><span>${this.escHtml(order.remarks)}</span></div>
` : ''}

<div class="divider"></div>

${s.footer.showThankYouMessage ? `<div class="center footer-msg">${this.escHtml(s.footer.thankYouMessage || 'Thank you!')}</div>` : ''}
<div class="center footer-msg" style="font-size:0.8em;">This is a computer generated receipt</div>

</div>
</body>
</html>`;
  }

  private getDefaultSettings(): ReceiptDefaultSettings {
    return {
      showLogo: false,
      showQrCode: false,
      showBarcode: false,
      showMrp: true,
      showSavings: true,
      showTaxBreakdown: true,
      showAmountInWords: true,
      showCashReceived: false,
      showBalanceGiven: false,
      header: {
        showStoreName: true,
        showStoreAddress: true,
        showStorePhone: true,
        showGstNumber: true,
        showCustomerName: true,
      },
      footer: {
        showThankYouMessage: true,
        thankYouMessage: 'Thank you for your business!',
        showReturnPolicy: false,
        returnPolicyText: null,
        customMessage: null,
      },
      itemColumns: {
        showHsn: true,
        showMrp: true,
        showRate: true,
        showTotal: true,
      },
    };
  }
}
