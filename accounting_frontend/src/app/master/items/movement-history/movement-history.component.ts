import { Component, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize } from 'rxjs';
import { MasterService, ItemStockMovementHistoryDto } from '../../services/master.service';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-movement-history',
  standalone: false,
  templateUrl: './movement-history.component.html',
  styleUrls: ['./movement-history.component.scss']
})
export class MovementHistoryComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly masterService = inject(MasterService);
  private readonly toast = inject(ToastService);

  itemId!: number;
  fromDate = '';
  toDate = '';
  isLoading = false;

  historyData: ItemStockMovementHistoryDto | null = null;
  expandedIndex: number | null = null;

  ngOnInit(): void {
    this.itemId = Number(this.route.snapshot.paramMap.get('id'));

    const state = history.state;
    if (state?.fromDate && state?.toDate) {
      this.fromDate = state.fromDate;
      this.toDate = state.toDate;
    }

    if (this.fromDate && this.toDate) {
      this.loadHistory();
    }
  }

  loadHistory(): void {
    if (!this.fromDate || !this.toDate) return;

    this.isLoading = true;
    this.expandedIndex = null;
    this.masterService.getStockMovementHistory(this.itemId, this.fromDate, this.toDate)
      .pipe(finalize(() => this.isLoading = false))
      .subscribe({
        next: (res) => {
          this.historyData = res;
        },
        error: (err) => {
          this.toast.error(getApiErrorMessage(err, 'Unable to load movement history.'));
        }
      });
  }

  toggleExpand(index: number): void {
    this.expandedIndex = this.expandedIndex === index ? null : index;
  }

  getFormattedDate(dateStr: string): { date: string; time: string } {
    const d = new Date(dateStr);
    const day = d.getDate();
    const month = d.toLocaleString('en-US', { month: 'short' });
    const year = d.getFullYear().toString().slice(-2);
    const hours = d.getHours();
    const minutes = d.getMinutes().toString().padStart(2, '0');
    const ampm = hours >= 12 ? 'PM' : 'AM';
    const h = hours % 12 || 12;
    return {
      date: `${day} ${month} ${year}`,
      time: `${h}:${minutes} ${ampm}`
    };
  }

  getDateRangeLabel(): string {
    if (!this.fromDate || !this.toDate) return '';
    const from = new Date(this.fromDate);
    const to = new Date(this.toDate);
    const fDay = from.getDate().toString().padStart(2, '0');
    const fMonth = from.toLocaleString('en-US', { month: 'short' });
    const tDay = to.getDate().toString().padStart(2, '0');
    const tMonth = to.toLocaleString('en-US', { month: 'short' });
    return `${fDay} ${fMonth} - ${tDay} ${tMonth}`;
  }

  getQtyClass(qty: number): string {
    return qty < 0 ? 'qty-negative' : 'qty-positive';
  }

  goBack(): void {
    this.router.navigate(['/app/master/items']);
  }
}
