import { Component, OnInit, OnDestroy } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { PurchaseReturnService, PurchaseReturnDto } from '../../services/purchase-return.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-purchase-return-summary',
  standalone: false,
  templateUrl: './purchase-return-summary.component.html',
  styleUrl: './purchase-return-summary.component.scss'
})
export class PurchaseReturnSummaryComponent implements OnInit, OnDestroy {
  purchaseReturn: PurchaseReturnDto | null = null;
  loading = true;
  error: string | null = null;

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly purchaseReturnService: PurchaseReturnService,
    private readonly toast: ToastService
  ) {}

  ngOnInit(): void {
    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(params => {
      const id = params['id'];
      if (id) {
        this.loadPurchaseReturn(+id);
      } else {
        this.error = 'Purchase Return ID not provided';
        this.loading = false;
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadPurchaseReturn(id: number): void {
    this.loading = true;
    this.error = null;

    this.purchaseReturnService.getPurchaseReturn(id)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (data) => {
          this.purchaseReturn = data;
          this.loading = false;
        },
        error: (err) => {
          console.error('Failed to load purchase return:', err);
          this.error = getApiErrorMessage(err, 'Failed to load purchase return details.');
          this.toast.error(this.error);
          this.loading = false;
        }
      });
  }

  get returnDate(): string {
    if (!this.purchaseReturn?.returnDate) return '';
    const d = new Date(this.purchaseReturn.returnDate);
    return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  get invoiceDate(): string {
    if (!this.purchaseReturn?.purchaseInvoiceDate) return '-';
    const d = new Date(this.purchaseReturn.purchaseInvoiceDate);
    return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  formatCurrency(value: number | null | undefined): string {
    const amount = Number(value) || 0;
    return amount.toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    });
  }

  backToList(): void {
    this.router.navigate(['/app/purchase/purchase-return']);
  }

  newReturn(): void {
    this.router.navigate(['/app/purchase/purchase-return/add']);
  }
}
