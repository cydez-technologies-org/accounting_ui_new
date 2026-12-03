import { Component, NgZone, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { finalize, Subject, takeUntil } from 'rxjs';
import { ColDef } from 'ag-grid-community';

import { MasterService, VendorDto } from '../../../master/services/master.service';
import { PurchaseService, PurchaseHeaderDto, PurchaseItemDto } from '../../services/purchase.service';
import { CreatePurchaseReturnDto, PurchaseReturnService } from '../../services/purchase-return.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

interface ReturnRow {
  itemId: number;
  itemCode: string;
  itemName: string;
  purchasedQty: number;
  availableQty: number;
  returnQty: number;
  rate: number;
  taxPercent: number;
  taxAmount: number;
  subAmount: number;
  lineTotal: number;
  reason: string;
  discountPercent: number;
  purchaseTaxInclusive: boolean;
}

@Component({
  selector: 'app-purchase-return',
  standalone: false,
  templateUrl: './purchase-return.component.html',
  styleUrl: './purchase-return.component.scss'
})
export class PurchaseReturnComponent implements OnInit, OnDestroy {
  returnForm: FormGroup;
  vendors: VendorDto[] = [];
  purchase: PurchaseHeaderDto | null = null;
  rows: ReturnRow[] = [];
  purchasesCache: PurchaseHeaderDto[] = [];
  invoiceSuggestions: string[] = [];

  isLoadingPurchase = false;
  isSaving = false;

  private readonly destroy$ = new Subject<void>();

  returnReasons = [
    'Damaged',
    'Expired',
    'Wrong Item Sent',
    'Quality Issue',
    'Quantity Mismatch',
    'Other'
  ];

  defaultColDef: ColDef = {
    sortable: false,
    resizable: false,
    cellStyle: {
      display: "flex",
      alignItems: "center",
      fontSize: "14px"
    }
  };

  columnDefs: ColDef[] = [
    {
      headerName: "ITEM",
      field: "itemName",
      flex: 2,
      cellRenderer: (params: any) => {
        const row = params.data;
        const taxBadge = row.purchaseTaxInclusive
          ? `<span style="display:inline-block;background:#EBF5FF;color:#007BFF;font-size:11px;font-weight:600;padding:2px 8px;border-radius:12px;margin-left:6px;">Inclusive</span>`
          : `<span style="display:inline-block;background:#FFF8E1;color:#E67E22;font-size:11px;font-weight:600;padding:2px 8px;border-radius:12px;margin-left:6px;">Exclusive</span>`;
        return `<div style="line-height:1.4;">
          <span style="font-weight:500;">${params.value || ''}</span><br/>
          <span style="color:#888;font-size:12px;">Code: ${row.itemCode || ''}</span>${taxBadge}
        </div>`;
      }
    },
    {
      headerName: "AVAILABLE QTY",
      field: "availableQty",
      width: 140,
      cellRenderer: (params: any) => {
        return `<span style="font-weight:500;">${params.value?.toFixed(2) || '0.00'}</span>`;
      }
    },
    {
      headerName: "RETURN QTY",
      field: "returnQty",
      width: 140,
      cellRenderer: (params: any) => {
        const input = document.createElement('input');
        input.type = 'number';
        input.value = params.value;
        input.min = '1';
        input.max = params.data.availableQty;
        input.step = '1';
        input.style.width = '80px';
        input.style.height = '38px';
        input.style.borderRadius = '8px';
        input.style.border = '1px solid #ddd';
        input.style.textAlign = 'center';
        input.style.background = '#fff';
        input.addEventListener('change', (event: any) => {
          let newQty = Math.round(Number(event.target.value));
          if (newQty < 1) newQty = 1;
          if (newQty > params.data.availableQty) newQty = params.data.availableQty;
          input.value = newQty.toString();
          this.ngZone.run(() => {
            this.updateQty(params.data, newQty);
            this.rows = [...this.rows];
          });
        });
        return input;
      }
    },
    {
      headerName: "REASON",
      field: "reason",
      flex: 2,
      cellRenderer: (params: any) => {
        const select = document.createElement('select');
        select.style.width = '100%';
        select.style.height = '38px';
        select.style.borderRadius = '8px';
        select.style.border = '1px solid #ddd';
        select.style.padding = '0 8px';
        select.style.background = '#fff';
        
        const defaultOption = document.createElement('option');
        defaultOption.value = '';
        defaultOption.text = 'Select reason';
        if (!params.value || params.value === '') defaultOption.selected = true;
        select.appendChild(defaultOption);
        
        this.returnReasons.forEach((r: string) => {
          const option = document.createElement('option');
          option.value = r;
          option.text = r;
          if (r === params.value) option.selected = true;
          select.appendChild(option);
        });
        select.addEventListener('change', (event: any) => {
          this.ngZone.run(() => {
            params.data.reason = event.target.value;
            this.rows = [...this.rows];
          });
        });
        return select;
      }
    },
    {
      headerName: "RATE",
      field: "rate",
      width: 120,
      cellRenderer: (params: any) => {
        return `<span style="font-weight:500;">₹${params.value?.toFixed(2) || '0.00'}</span>`;
      }
    },
    {
      headerName: "DISCOUNT",
      field: "discountPercent",
      width: 130,
      cellRenderer: (params: any) => {
        const row = params.data;
        if (!row.discountPercent || row.discountPercent <= 0) return '-';
        const discountAmt = (row.rate * row.returnQty * row.discountPercent / 100).toFixed(2);
        return `<span style="display:inline-block;background:#FFF3F3;color:#E04646;font-size:11px;font-weight:600;padding:2px 8px;border-radius:12px;">-₹${discountAmt} (${row.discountPercent}%)</span>`;
      }
    },
    {
      headerName: "AMOUNT",
      field: "lineTotal",
      width: 140,
      cellRenderer: (params: any) => {
        return `<span style="color:#007BFF;font-weight:600;">₹${params.value?.toFixed(2) || '0.00'}</span>`;
      }
    },
    {
      headerName: '',
      width: 70,
      cellRenderer: (params: any) => {
        return `<i class='bi bi-trash' style='font-size:20px;color:#E04646;cursor:pointer;'></i>`;
      },
      onCellClicked: (params: any) => {
        this.ngZone.run(() => {
          this.deleteRow(params.rowIndex);
        });
      }
    }
  ];

  constructor(
    private readonly fb: FormBuilder,
    private readonly masterService: MasterService,
    private readonly purchaseService: PurchaseService,
    private readonly purchaseReturnService: PurchaseReturnService,
    private readonly ngZone: NgZone,
    private readonly toast: ToastService,
    private readonly router: Router
  ) {
    this.returnForm = this.fb.group({
      vendorId: [null, Validators.required],
      purchaseInvoiceNumber: ['', Validators.required],
      returnDate: [this.todayIsoString(), Validators.required],
      paymentType: ['Cash', Validators.required],
      reason: [''],
      remarks: ['']
    });
  }

  ngOnInit(): void {
    this.loadVendors();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  get subTotal(): number {
    const total = this.rows.reduce((sum, row) => sum + row.subAmount, 0);
    return this.roundToTwo(total);
  }

  get taxAmount(): number {
    const total = this.rows.reduce((sum, row) => sum + row.taxAmount, 0);
    return this.roundToTwo(total);
  }

  get grandTotal(): number {
    return this.roundToTwo(this.subTotal + this.taxAmount);
  }

  deleteRow(index: number): void {
    this.rows = this.rows.filter((_, i) => i !== index);
    this.updateDiscountColumnVisibility();
  }

  private updateDiscountColumnVisibility(): void {
    const hasDiscount = this.rows.some(row => row.discountPercent > 0);
    this.columnDefs = this.columnDefs.map(col =>
      col.field === 'discountPercent' ? { ...col, hide: !hasDiscount } : col
    );
  }

  fetchPurchase(): void {
    const invoice = (this.returnForm.get('purchaseInvoiceNumber')?.value || '').trim();
    if (!invoice) {
      this.toast.error('Enter an invoice number to fetch the purchase.');
      return;
    }

    this.isLoadingPurchase = true;
    this.purchaseService.getPurchaseByInvoice(invoice)
      .pipe(takeUntil(this.destroy$), finalize(() => this.isLoadingPurchase = false))
      .subscribe({
        next: (purchase) => {
          this.purchase = purchase;
          // Filter only items with available quantity > 0
          const returnableItems = purchase.purchaseItems.filter(item => item.availableQuantity > 0);
          if (returnableItems.length === 0) {
            this.toast.error('No items available for return. All items may have already been returned.');
            this.rows = [];
            return;
          }
          this.rows = returnableItems.map(item => this.mapPurchaseItem(item));
          this.updateDiscountColumnVisibility();
          this.returnForm.patchValue({
            vendorId: purchase.vendorId,
            paymentType: purchase.paymentType || 'Cash'
          });
        },
        error: (error) => {
          this.purchase = null;
          this.rows = [];
          if (error?.status === 404) {
            this.toast.error(`Invoice "${invoice}" not found.`);
          } else {
            this.toast.error(getApiErrorMessage(error, 'Unable to load purchase by invoice.'));
          }
        }
      });
  }

  onInvoiceInput(event: Event): void {
    const target = event.target as HTMLInputElement | null;
    const query = (target?.value || '').trim();
    this.invoiceSuggestions = [];

    if (!query) return;

    const lower = query.toLowerCase();

    const doFilter = () => {
      this.invoiceSuggestions = this.purchasesCache
        .filter(p => (p.invoiceNumber || '').toLowerCase().startsWith(lower))
        .map(p => p.invoiceNumber)
        .filter(Boolean)
        .slice(0, 10);
    };

    if (this.purchasesCache && this.purchasesCache.length) {
      doFilter();
      return;
    }

    this.purchaseService.getPurchases()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: list => {
          this.purchasesCache = list || [];
          doFilter();
        },
        error: () => {
          this.purchasesCache = [];
        }
      });
  }

  selectInvoice(invoiceNumber: string): void {
    this.returnForm.patchValue({ purchaseInvoiceNumber: invoiceNumber });
    this.invoiceSuggestions = [];
    // auto fetch the selected purchase
    this.fetchPurchase();
  }

  updateQty(row: ReturnRow, value: string | number): void {
    const input = Math.round(Number(value));
    const qty = Number.isFinite(input) ? input : 1;
    const clamped = Math.max(1, Math.min(qty, row.availableQty));
    row.returnQty = clamped;
    this.recalculateRow(row);
  }

  onQtyInput(row: ReturnRow, event: Event): void {
    const target = event.target as HTMLInputElement | null;
    const value = target?.value ?? '';
    this.updateQty(row, value);
  }

  saveReturn(): void {
    const invoice = (this.returnForm.get('purchaseInvoiceNumber')?.value || '').trim();
    if (!invoice) {
      this.returnForm.markAllAsTouched();
      this.toast.error('Please enter invoice number.');
      return;
    }

    if (this.returnForm.invalid) {
      this.returnForm.markAllAsTouched();
      this.toast.error('Please fill all mandatory purchase return details.');
      return;
    }

    if (!this.purchase) {
      this.toast.error('Fetch the original purchase before saving a return.');
      return;
    }

    if (!this.rows.length) {
      this.toast.error('Add at least one item to return.');
      return;
    }

    // Validate all items have a reason selected
    const missingReason = this.rows.some(row => !row.reason || row.reason.trim() === '');
    if (missingReason) {
      this.toast.error('Please select a reason for all return items.');
      return;
    }

    const items = this.rows.map(row => ({
      itemId: row.itemId,
      quantity: this.roundToTwo(row.returnQty),
      reason: row.reason?.trim() || null
    }));

    const { returnDate, reason, remarks, vendorId, paymentType } = this.returnForm.value;
    const now = new Date();
    const returnDateWithTime = `${returnDate}T${now.getHours().toString().padStart(2, '0')}:${now.getMinutes().toString().padStart(2, '0')}:${now.getSeconds().toString().padStart(2, '0')}`;
    const payload: CreatePurchaseReturnDto = {
      branchId: this.purchase.branchId,
      purchaseId: this.purchase.purchaseId,
      returnDate: returnDateWithTime,
      vendorId: Number(vendorId),
      subTotal: this.subTotal,
      taxAmount: this.taxAmount,
      grandTotal: this.grandTotal,
      reason: reason?.trim() || null,
      remarks: remarks?.trim() || null,
      paymentType: paymentType || 'Cash',
      taxType: this.purchase.taxType || 'GST',
      purchaseReturnItems: items
    };

    this.isSaving = true;
    this.purchaseReturnService.createPurchaseReturn(payload)
      .pipe(takeUntil(this.destroy$), finalize(() => this.isSaving = false))
      .subscribe({
        next: () => {
          this.toast.success('Purchase return saved successfully.');
          this.router.navigate(['/app/purchase/purchase-return']);
        },
        error: (error) => {
          this.toast.error(getApiErrorMessage(error, 'Unable to save purchase return.'));
        }
      });
  }

  resetForm(): void {
    this.returnForm.reset({
      vendorId: null,
      purchaseInvoiceNumber: '',
      returnDate: this.todayIsoString(),
      paymentType: 'Cash',
      reason: '',
      remarks: ''
    });
    this.purchase = null;
    this.rows = [];
  }

  private loadVendors(): void {
    this.masterService.getVendors()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (vendors) => this.vendors = vendors,
        error: (error) => this.toast.error(getApiErrorMessage(error, 'Unable to load vendors.'))
      });
  }

  private mapPurchaseItem(item: PurchaseItemDto): ReturnRow {
    const row: ReturnRow = {
      itemId: item.itemId,
      itemCode: item.itemCode,
      itemName: item.itemName,
      purchasedQty: item.quantity,
      availableQty: item.availableQuantity,
      returnQty: item.availableQuantity, // Default to full available quantity
      rate: item.rate,
      taxPercent: item.taxPercent,
      taxAmount: 0,
      subAmount: 0,
      lineTotal: 0,
      reason: '',
      discountPercent: item.discountPercent,
      purchaseTaxInclusive: item.purchaseTaxInclusive
    };

    return this.recalculateRow(row);
  }

  private recalculateRow(row: ReturnRow): ReturnRow {
    const qty = Math.max(1, Math.min(row.returnQty, row.availableQty));
    let baseAmount: number;
    let taxAmount: number;

    const grossAmount = qty * row.rate;

    if (row.purchaseTaxInclusive) {
      // Rate includes tax — extract base first, then apply discount on base
      const basePrice = grossAmount / (1 + row.taxPercent / 100);
      const discountAmt = basePrice * (row.discountPercent / 100);
      baseAmount = basePrice - discountAmt;
      taxAmount = baseAmount * (row.taxPercent / 100);
    } else {
      const discountAmt = grossAmount * (row.discountPercent / 100);
      baseAmount = grossAmount - discountAmt;
      taxAmount = baseAmount * (row.taxPercent / 100);
    }

    row.returnQty = Math.round(qty);
    row.subAmount = this.roundToTwo(baseAmount);
    row.taxAmount = this.roundToTwo(taxAmount);
    row.lineTotal = this.roundToTwo(baseAmount + taxAmount);
    return row;
  }

  private todayIsoString(): string {
    return new Date().toISOString().substring(0, 10);
  }

  private roundToTwo(value: number): number {
    return Math.round((value + Number.EPSILON) * 100) / 100;
  }
}
