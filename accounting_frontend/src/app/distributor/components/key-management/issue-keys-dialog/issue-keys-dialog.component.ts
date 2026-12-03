import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { DistributorKeyService, CreateKeyTransaction, KeyTransaction } from '../../../services/distributor-key.service';
import { API_BASE_URL } from '../../../../shared/constants/api.constants';

export interface DealerOption {
  id: number;
  dealerId: string;         // "DLR-001"
  dealerCompanyName: string;
}

@Component({
  selector: 'app-issue-keys-dialog',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './issue-keys-dialog.component.html',
  styleUrls: ['./issue-keys-dialog.component.scss']
})
export class IssueKeysDialogComponent implements OnChanges {
  @Input() distributorId: number = 0;
  @Input() visible = false;
  @Output() closed = new EventEmitter<void>();
  @Output() issued = new EventEmitter<KeyTransaction>();

  dealers: DealerOption[] = [];
  selectedDealerId: number | null = null;
  keyType: string = 'Commercial';
  amount: number | null = null;
  numberOfKeys: number | null = null;
  notes = '';
  isSubmitting = false;
  errorMessage = '';

  constructor(
    private http: HttpClient,
    private keyService: DistributorKeyService
  ) {}

  private getAuthHeaders(): HttpHeaders {
    const token = localStorage.getItem('billing.auth.token') ||
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    let headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    if (token && token !== 'null' && token !== 'undefined' && token.trim() !== '') {
      headers = headers.set('Authorization', `Bearer ${token}`);
    }
    return headers;
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['visible'] && this.visible && this.distributorId) {
      this.loadDealers();
    }
  }

  private loadDealers(): void {
    this.http.get<DealerOption[]>(
      `${API_BASE_URL}/Dealer/distributor/${this.distributorId}`,
      { headers: this.getAuthHeaders() }
    ).subscribe({
        next: (list) => {
          console.log('Dealers loaded:', list);
          this.dealers = list;
        },
        error: (err) => {
          console.error('Failed to load dealers:', err);
          this.dealers = [];
        }
      });
  }

  get isFormValid(): boolean {
    return !!this.selectedDealerId && !!this.amount && this.amount >= 0 && !!this.numberOfKeys && this.numberOfKeys > 0;
  }

  onSubmit(): void {
    if (!this.isFormValid || this.isSubmitting) return;

    this.isSubmitting = true;
    this.errorMessage = '';

    // Always use POST — the backend adds new keys to the dealer's existing balance
    const dto: CreateKeyTransaction = {
      dealerId: this.selectedDealerId!,
      distributorId: this.distributorId,
      amountPaid: this.amount!,
      numberOfKeys: this.numberOfKeys!,
      keyType: this.keyType,
      notes: this.notes || undefined
    };
    this.keyService.issueKeys(dto).subscribe({
      next: (txn) => {
        this.isSubmitting = false;
        this.issued.emit(txn);
        this.resetForm();
        this.close();
      },
      error: (err) => {
        this.isSubmitting = false;
        this.errorMessage = err?.error?.message || 'Failed to issue keys. Please try again.';
      }
    });
  }

  close(): void {
    this.errorMessage = '';
    this.closed.emit();
  }

  onBackdropClick(event: MouseEvent): void {
    if ((event.target as HTMLElement).classList.contains('dialog-backdrop')) {
      this.close();
    }
  }

  private resetForm(): void {
    this.selectedDealerId = null;
    this.keyType = 'Commercial';
    this.amount = null;
    this.numberOfKeys = null;
    this.notes = '';
    this.errorMessage = '';
  }
}
