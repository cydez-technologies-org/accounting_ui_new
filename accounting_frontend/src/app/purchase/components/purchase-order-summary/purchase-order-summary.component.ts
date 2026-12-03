import { Component, OnInit, OnDestroy } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { PurchaseOrderHeaderDto, PurchaseOrderService } from '../../services/purchase-order.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-purchase-order-summary',
  standalone: false,
  templateUrl: './purchase-order-summary.component.html',
  styleUrl: './purchase-order-summary.component.scss'
})
export class PurchaseOrderSummaryComponent implements OnInit, OnDestroy {
  order: PurchaseOrderHeaderDto | null = null;
  loading = true;
  error: string | null = null;

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly purchaseOrderService: PurchaseOrderService,
    private readonly toast: ToastService
  ) {}

  ngOnInit(): void {
    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(params => {
      const id = params['id'];
      if (id) {
        this.loadOrder(+id);
      } else {
        this.error = 'Purchase Order ID not provided';
        this.loading = false;
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadOrder(orderId: number): void {
    this.loading = true;
    this.error = null;

    this.purchaseOrderService.getPurchaseOrder(orderId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (order) => {
          this.order = order;
          this.loading = false;
        },
        error: (err) => {
          this.error = getApiErrorMessage(err, 'Failed to load purchase order details.');
          this.toast.error(this.error);
          this.loading = false;
        }
      });
  }

  get orderDate(): string {
    if (!this.order?.orderDate) return '';
    const d = new Date(this.order.orderDate);
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  get statusLabel(): string {
    if (this.order?.isConverted) return 'Converted';
    return 'Pending';
  }

  formatCurrency(value: number | null | undefined): string {
    const amount = Number(value) || 0;
    return amount.toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    });
  }

  backToList(): void {
    this.router.navigate(['/app/purchase/purchase-order']);
  }

  newOrder(): void {
    this.router.navigate(['/app/purchase/purchase-order/add']);
  }

  editOrder(): void {
    if (this.order) {
      this.router.navigate(['/app/purchase/purchase-order/edit', this.order.purchaseOrderId]);
    }
  }
}
