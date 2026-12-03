import { Component, OnInit, OnDestroy } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { PurchaseHeaderDto, PurchaseService } from '../../services/purchase.service';
import { ReceiptPrintService } from '../../../shared/services/receipt-print.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-purchase-summary',
  standalone: false,
  templateUrl: './purchase-summary.component.html',
  styleUrl: './purchase-summary.component.scss'
})
export class PurchaseSummaryComponent implements OnInit, OnDestroy {
  purchase: PurchaseHeaderDto | null = null;
  loading = true;
  error: string | null = null;
  
  // Bottom sheet states
  showPrintOptions = false;
  
  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly purchaseService: PurchaseService,
    private readonly receiptPrintService: ReceiptPrintService,
    private readonly toast: ToastService
  ) {}

  ngOnInit(): void {
    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(params => {
      const id = params['id'];
      if (id) {
        this.loadPurchase(+id);
      } else {
        this.error = 'Purchase ID not provided';
        this.loading = false;
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadPurchase(purchaseId: number): void {
    this.loading = true;
    this.error = null;
    
    this.purchaseService.getPurchase(purchaseId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (purchase) => {
          this.purchase = purchase;
          this.loading = false;
        },
        error: (err) => {
          console.error('Failed to load purchase:', err);
          this.error = getApiErrorMessage(err, 'Failed to load purchase details.');
          this.toast.error(this.error);
          this.loading = false;
        }
      });
  }

  get invoiceDate(): string {
    if (!this.purchase?.invoiceDate) return '';
    const d = new Date(this.purchase.invoiceDate);
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  get totalMRP(): number {
    if (!this.purchase?.purchaseItems) return 0;
    return this.purchase.purchaseItems.reduce((sum, item) => sum + ((item.mrp || item.rate) * item.quantity), 0);
  }

  formatCurrency(value: number | null | undefined): string {
    const amount = Number(value) || 0;
    return amount.toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    });
  }

  backToList(): void {
    this.router.navigate(['/app/purchase/purchase-entry']);
  }

  newPurchase(): void {
    this.router.navigate(['/app/purchase/purchase-entry/add']);
  }

  printInvoice(): void {
    this.showPrintOptions = true;
  }

  closePrintOptions(): void {
    this.showPrintOptions = false;
  }

  printThermalReceipt(): void {
    this.showPrintOptions = false;
    if (!this.purchase) return;
    this.receiptPrintService.printPurchaseInvoice(this.purchase);
  }
}
