/**
 * TaxDetailRendererComponent
 * --------------------------
 * Full-width cell renderer for ag-grid Community.
 * Renders an inline tax breakdown panel inside the grid row.
 * Receives the parent data row via `params.data._parentRow`,
 * extracts non-zero GST slab values, and displays them in a
 * compact table with header info and footer totals.
 */
import { Component } from '@angular/core';
import { ICellRendererAngularComp } from 'ag-grid-angular';
import { ICellRendererParams } from 'ag-grid-community';

interface TaxSlab {
  percentage: string;
  amount: number;
  sgst: number;
  cgst: number;
}

@Component({
  selector: 'app-tax-detail-renderer',
  standalone: false,
  template: `
    <div class="tax-detail-inline">
      <div class="detail-header-row">
        <div class="detail-info">
          <span class="detail-label">Invoice</span>
          <span class="detail-val invoice-no">{{ parentRow.invoiceNo || 'N/A' }}</span>
        </div>
        <div class="detail-info">
          <span class="detail-label">Party</span>
          <span class="detail-val">{{ parentRow.party || 'N/A' }}</span>
        </div>
        <div class="detail-info">
          <span class="detail-label">Invoice Type</span>
          <span class="detail-val">{{ parentRow.invoiceType || 'N/A' }}</span>
        </div>
        <div class="detail-info">
          <span class="detail-label">MOP</span>
          <span class="detail-val">{{ parentRow.mop || 'N/A' }}</span>
        </div>
        <div class="detail-info">
          <span class="detail-label">GSTIN</span>
          <span class="detail-val">{{ parentRow.gstin || 'N/A' }}</span>
        </div>
      </div>

      <h5 class="breakdown-title">Tax Breakdown</h5>
      <table class="breakdown-table">
        <thead>
          <tr>
            <th>Tax %</th>
            <th>Amount</th>
            <th>SGST</th>
            <th>CGST</th>
          </tr>
        </thead>
        <tbody>
          <tr *ngFor="let slab of taxSlabs">
            <td class="tax-pct">{{ slab.percentage }}</td>
            <td>₹{{ slab.amount | number:'1.2-2' }}</td>
            <td>₹{{ slab.sgst | number:'1.2-2' }}</td>
            <td>₹{{ slab.cgst | number:'1.2-2' }}</td>
          </tr>
        </tbody>
      </table>

      <div class="detail-footer-row">
        <div class="footer-item">
          <span class="detail-label">Cash Discount</span>
          <span class="detail-val">₹{{ parentRow.cashDiscount | number:'1.2-2' }}</span>
        </div>
        <div class="footer-item">
          <span class="detail-label">Round Off</span>
          <span class="detail-val">₹{{ parentRow.roundOff | number:'1.2-2' }}</span>
        </div>
        <div class="footer-item total-item">
          <span class="detail-label">Total</span>
          <span class="detail-val total-value">₹{{ parentRow.total | number:'1.2-2' }}</span>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .tax-detail-inline {
      padding: 16px 24px;
      background: #f8fafc;
      border-top: 2px solid #e0e7ef;
      border-bottom: 2px solid #e0e7ef;
      box-sizing: border-box;
      width: 100%;
    }

    .detail-header-row {
      display: flex;
      justify-content: space-between;
      margin-bottom: 14px;
      flex-wrap: wrap;
      gap: 12px;
    }

    .detail-info {
      display: flex;
      flex-direction: column;
      gap: 2px;
    }

    .detail-label {
      font-size: 11px;
      color: #888;
      font-weight: 500;
      text-transform: uppercase;
      letter-spacing: 0.5px;
    }

    .detail-val {
      font-size: 14px;
      font-weight: 600;
      color: #333;
    }

    .invoice-no {
      color: #2563EB;
    }

    .breakdown-title {
      font-size: 14px;
      font-weight: 700;
      color: #333;
      margin: 0 0 10px 0;
    }

    .breakdown-table {
      width: 100%;
      border-collapse: collapse;
      margin-bottom: 14px;
    }

    .breakdown-table th {
      text-align: left;
      font-size: 12px;
      font-weight: 600;
      color: #888;
      text-transform: uppercase;
      padding: 6px 12px;
      border-bottom: 2px solid #e0e7ef;
    }

    .breakdown-table td {
      padding: 8px 12px;
      font-size: 14px;
      color: #333;
      border-bottom: 1px solid #eee;
    }

    .breakdown-table td.tax-pct {
      font-weight: 700;
      color: #2563EB;
    }

    .breakdown-table tr:last-child td {
      border-bottom: none;
    }

    .detail-footer-row {
      display: flex;
      gap: 32px;
      padding-top: 10px;
      border-top: 1px solid #e0e7ef;
      flex-wrap: wrap;
      justify-content: flex-start;
    }

    .footer-item {
      display: flex;
      flex-direction: column;
      gap: 2px;
    }

    .total-item .total-value {
      color: #2563EB;
      font-size: 16px;
      font-weight: 700;
    }
  `]
})
export class TaxDetailRendererComponent implements ICellRendererAngularComp {
  parentRow: any = {};
  taxSlabs: TaxSlab[] = [];

  agInit(params: ICellRendererParams): void {
    this.parentRow = params.data?._parentRow || {};
    this.taxSlabs = this.extractSlabs(this.parentRow);
  }

  refresh(params: ICellRendererParams): boolean {
    this.parentRow = params.data?._parentRow || {};
    this.taxSlabs = this.extractSlabs(this.parentRow);
    return true;
  }

  /** Extracts only non-zero GST slab entries (0%, 1%, 3%, 5%, 12%, 18%, 40%) from the row */
  private extractSlabs(row: any): TaxSlab[] {
    const slabs = [
      { pct: '0%', amount: row.amount0, sgst: row.sgst0, cgst: row.cgst0 },
      { pct: '1%', amount: row.amount1, sgst: row.sgst1, cgst: row.cgst1 },
      { pct: '3%', amount: row.amount3, sgst: row.sgst3, cgst: row.cgst3 },
      { pct: '5%', amount: row.amount5, sgst: row.sgst5, cgst: row.cgst5 },
      { pct: '12%', amount: row.amount12, sgst: row.sgst12, cgst: row.cgst12 },
      { pct: '18%', amount: row.amount18, sgst: row.sgst18, cgst: row.cgst18 },
      { pct: '40%', amount: row.amount40, sgst: row.sgst40, cgst: row.cgst40 }
    ];
    return slabs
      .filter(s => s.amount || s.sgst || s.cgst)
      .map(s => ({ percentage: s.pct, amount: s.amount || 0, sgst: s.sgst || 0, cgst: s.cgst || 0 }));
  }
}
