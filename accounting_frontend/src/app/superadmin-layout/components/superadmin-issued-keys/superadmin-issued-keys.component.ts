import { Component, OnInit } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface IssuedKeyTransaction {
  transactionId: number;
  transactionDisplayId: string;
  distributorId: number;
  distributorName: string;
  dealerId: number;
  dealerName: string;
  keysIssued: number;
  keysUsed: number;
  keysAvailable: number;
  keyType: string;
  amountPaid: number;
  transactionDate: string;
}

interface KeyDetail {
  keyCode: string;
  isUsed: boolean;
  keyType: string;
  createdAt: string;
  usedAt: string | null;
  planName: string | null;
  usedBy: string | null;
}

@Component({
  selector: 'app-superadmin-issued-keys',
  standalone: false,
  templateUrl: './superadmin-issued-keys.component.html',
  styleUrls: ['./superadmin-issued-keys.component.scss']
})
export class SuperadminIssuedKeysComponent implements OnInit {
  transactions: IssuedKeyTransaction[] = [];
  filteredTransactions: IssuedKeyTransaction[] = [];
  searchTerm = '';
  dateFrom = '';
  dateTo = '';
  loading = false;
  errorMessage = '';

  // Drill-down
  selectedTransaction: IssuedKeyTransaction | null = null;
  keyDetails: KeyDetail[] = [];
  keysLoading = false;

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.loadTransactions();
  }

  private getHeaders(): HttpHeaders {
    const token = localStorage.getItem('billing.auth.token') ||
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    let headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    if (token && token !== 'null' && token !== 'undefined' && token.trim() !== '') {
      headers = headers.set('Authorization', `Bearer ${token}`);
    }
    return headers;
  }

  loadTransactions(): void {
    this.loading = true;
    this.errorMessage = '';
    this.http.get<IssuedKeyTransaction[]>(
      `${API_BASE_URL}/SuperAdminDashboard/issued-keys`,
      { headers: this.getHeaders() }
    ).subscribe({
      next: (data) => {
        this.transactions = data;
        this.applyFilters();
        this.loading = false;
      },
      error: (err) => {
        this.errorMessage = 'Failed to load issued keys.';
        this.loading = false;
      }
    });
  }

  applyFilters(): void {
    const q = this.searchTerm.toLowerCase();
    this.filteredTransactions = this.transactions.filter(t => {
      const matchesSearch = !this.searchTerm ||
        t.distributorName.toLowerCase().includes(q) ||
        t.dealerName.toLowerCase().includes(q) ||
        t.transactionDisplayId?.toLowerCase().includes(q) ||
        t.keyType.toLowerCase().includes(q);

      let matchesDate = true;
      if (this.dateFrom || this.dateTo) {
        const txDate = t.transactionDate ? new Date(t.transactionDate) : null;
        if (!txDate) {
          matchesDate = false;
        } else {
          if (this.dateFrom) {
            const from = new Date(this.dateFrom);
            from.setHours(0, 0, 0, 0);
            if (txDate < from) matchesDate = false;
          }
          if (this.dateTo) {
            const to = new Date(this.dateTo);
            to.setHours(23, 59, 59, 999);
            if (txDate > to) matchesDate = false;
          }
        }
      }

      return matchesSearch && matchesDate;
    });
  }

  onSearch(): void {
    this.applyFilters();
  }

  clearDates(): void {
    this.dateFrom = '';
    this.dateTo = '';
    this.applyFilters();
  }

  get totalKeysIssued(): number {
    return this.transactions.reduce((sum, t) => sum + t.keysIssued, 0);
  }

  get totalKeysUsed(): number {
    return this.transactions.reduce((sum, t) => sum + t.keysUsed, 0);
  }

  get totalKeysAvailable(): number {
    return this.transactions.reduce((sum, t) => sum + t.keysAvailable, 0);
  }

  // Drill-down: show individual key codes
  viewKeys(transaction: IssuedKeyTransaction): void {
    this.selectedTransaction = transaction;
    this.keysLoading = true;
    this.keyDetails = [];
    this.http.get<KeyDetail[]>(
      `${API_BASE_URL}/SuperAdminDashboard/issued-keys/${transaction.transactionId}/keys`,
      { headers: this.getHeaders() }
    ).subscribe({
      next: (data) => {
        this.keyDetails = data;
        this.keysLoading = false;
      },
      error: () => {
        this.keyDetails = [];
        this.keysLoading = false;
      }
    });
  }

  closeKeyDetails(): void {
    this.selectedTransaction = null;
    this.keyDetails = [];
  }

  getUsedCount(): number {
    return this.keyDetails.filter(k => k.isUsed).length;
  }

  getAvailableCount(): number {
    return this.keyDetails.filter(k => !k.isUsed).length;
  }

  exportCsv(): void {
    if (this.filteredTransactions.length === 0) return;
    const headers = ['Transaction ID', 'Distributor', 'Dealer', 'Keys Issued', 'Keys Used', 'Keys Available', 'Key Type', 'Amount Paid', 'Transaction Date'];
    const rows = this.filteredTransactions.map(t => [
      t.transactionDisplayId || t.transactionId,
      t.distributorName,
      t.dealerName,
      t.keysIssued,
      t.keysUsed,
      t.keysAvailable,
      t.keyType,
      t.amountPaid,
      t.transactionDate ? new Date(t.transactionDate).toLocaleDateString() : ''
    ]);
    const csv = [headers, ...rows].map(r => r.map(v => `"${String(v).replace(/"/g, '""')}"`).join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `issued-keys-${new Date().toISOString().split('T')[0]}.csv`;
    a.style.display = 'none';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
  }

  exportKeyDetailsCsv(): void {
    if (this.keyDetails.length === 0 || !this.selectedTransaction) return;
    const headers = ['Key Code', 'Status', 'Key Type', 'Plan', 'Created At', 'Used At', 'Used By'];
    const rows = this.keyDetails.map(k => [
      k.keyCode,
      k.isUsed ? 'Used' : 'Available',
      k.keyType,
      k.planName || '',
      k.createdAt ? new Date(k.createdAt).toLocaleDateString() : '',
      k.usedAt ? new Date(k.usedAt).toLocaleDateString() : '',
      k.usedBy || ''
    ]);
    const csv = [headers, ...rows].map(r => r.map(v => `"${String(v).replace(/"/g, '""')}"`).join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `key-details-${this.selectedTransaction!.transactionDisplayId || this.selectedTransaction!.transactionId}-${new Date().toISOString().split('T')[0]}.csv`;
    a.style.display = 'none';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
  }
}
