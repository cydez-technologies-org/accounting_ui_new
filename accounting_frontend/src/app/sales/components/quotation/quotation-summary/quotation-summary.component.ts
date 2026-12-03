import { Component, OnInit, OnDestroy } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { QuotationService } from '../quotation.service';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';

@Component({
  selector: 'app-quotation-summary',
  standalone: false,
  templateUrl: './quotation-summary.component.html',
  styleUrl: './quotation-summary.component.scss'
})
export class QuotationSummaryComponent implements OnInit, OnDestroy {
  quotation: any = null;
  loading = true;
  error: string | null = null;

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly quotationService: QuotationService,
    private readonly toast: ToastService
  ) {}

  ngOnInit(): void {
    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(params => {
      const id = params['id'];
      if (id) {
        this.loadQuotation(+id);
      } else {
        this.error = 'Quotation ID not provided';
        this.loading = false;
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadQuotation(quotationId: number): void {
    this.loading = true;
    this.error = null;

    this.quotationService.getQuotation(quotationId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (data) => {
          this.quotation = data;
          this.loading = false;
        },
        error: (err) => {
          this.error = getApiErrorMessage(err, 'Failed to load quotation details.');
          this.toast.error(this.error);
          this.loading = false;
        }
      });
  }

  get quotationDate(): string {
    if (!this.quotation?.quotationDate) return '';
    const d = new Date(this.quotation.quotationDate);
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  get statusLabel(): string {
    if (this.quotation?.isConvertedToSale) return 'Converted';
    return 'Open';
  }

  get cgstAmount(): number {
    return (Number(this.quotation?.taxAmount) || 0) / 2;
  }

  get sgstAmount(): number {
    return (Number(this.quotation?.taxAmount) || 0) / 2;
  }

  formatCurrency(value: number | null | undefined): string {
    const amount = Number(value) || 0;
    return amount.toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    });
  }

  backToList(): void {
    this.router.navigate(['/app/sales/quotation']);
  }

  newQuotation(): void {
    this.router.navigate(['/app/sales/quotation/add']);
  }

  editQuotation(): void {
    if (this.quotation) {
      this.router.navigate(['/app/sales/quotation/add'], { queryParams: { edit: this.quotation.quotationId } });
    }
  }
}
