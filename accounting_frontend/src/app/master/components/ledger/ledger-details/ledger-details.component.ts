import { Component, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { ColDef } from 'ag-grid-community';
import { finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';
import { LedgerTransactionDto, LedgerTransactionResponse, MasterService } from '../../../services/master.service';

@Component({
  selector: 'app-ledger-details',
  standalone: false,
  templateUrl: './ledger-details.component.html',
  styleUrl: './ledger-details.component.scss'
})
export class LedgerDetailsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly masterService = inject(MasterService);
  private readonly toast = inject(ToastService);

  ledgerId = 0;
  ledgerTitle = '';
  accountGroupName = '';
  openingBalance = 0;
  closingBalance = 0;

  allTransactions: LedgerTransactionDto[] = [];
  transactions: LedgerTransactionDto[] = [];
  rowData: LedgerTransactionDto[] = [];
  isLoading = true;
  error = '';

  // Date filters
  fromDate = '';
  toDate = '';

  // Pagination
  currentPage = 1;
  rowsPerPage = 10;

  get totalPages(): number {
    return Math.ceil(this.transactions.length / this.rowsPerPage) || 1;
  }

  get pageNumbers(): number[] {
    const pages: number[] = [];
    for (let i = 1; i <= this.totalPages; i++) pages.push(i);
    return pages;
  }

  get paginationStart(): number {
    return this.transactions.length === 0 ? 0 : (this.currentPage - 1) * this.rowsPerPage + 1;
  }

  get paginationEnd(): number {
    return Math.min(this.currentPage * this.rowsPerPage, this.transactions.length);
  }

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px',
      color: '#333'
    }
  };

  columnDefs: ColDef[] = [
    { headerName: '#', field: 'no', width: 60, cellStyle: { justifyContent: 'center' } },
    { headerName: 'Date ', field: 'invoiceDate', width: 150, valueFormatter: p => { if (!p.value) return '—'; const d = new Date(p.value); const dd = String(d.getDate()).padStart(2, '0'); const mm = String(d.getMonth() + 1).padStart(2, '0'); const yy = String(d.getFullYear()).slice(-2); return `${dd}-${mm}-${yy}`; } },
    { headerName: 'Particular', field: 'particular', flex: 1.8 },
    { headerName: 'Type', field: 'invoiceType', width: 130 },
    { headerName: 'Invoice ', field: 'invoiceNumber', width: 140 },
    { headerName: 'Debit', field: 'debitAmount', width: 130, valueFormatter: p => p.value != null ? `₹${Number(p.value).toLocaleString('en-IN')}` : '—', cellStyle: { justifyContent: 'flex-end', color: '#dc3545' } },
    { headerName: 'Credit', field: 'creditAmount', width: 130, valueFormatter: p => p.value != null ? `₹${Number(p.value).toLocaleString('en-IN')}` : '—', cellStyle: { justifyContent: 'flex-end', color: '#28a745' } },
    { headerName: 'Balance', field: 'balanceAmount', width: 140, valueFormatter: p => p.value != null ? `₹${Number(p.value).toLocaleString('en-IN')}` : '—', cellStyle: { justifyContent: 'flex-end', fontWeight: '600' } }
  ];

  ngOnInit(): void {
    this.ledgerId = Number(this.route.snapshot.paramMap.get('id'));
    if (!this.ledgerId) {
      this.router.navigate(['/master/ledger']);
      return;
    }
    this.loadTransactions();
  }

  goBack(): void {
    this.router.navigate(['/app/master/ledger']);
  }

  applyDateFilter(): void {
    this.filterAndPaginate();
  }

  clearDateFilter(): void {
    this.fromDate = '';
    this.toDate = '';
    this.filterAndPaginate();
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages) return;
    this.currentPage = page;
    this.applyPagination();
  }

  onRowsPerPageChange(value: number): void {
    this.rowsPerPage = value;
    this.currentPage = 1;
    this.applyPagination();
  }

  private applyPagination(): void {
    const start = (this.currentPage - 1) * this.rowsPerPage;
    this.rowData = this.transactions.slice(start, start + this.rowsPerPage);
  }

  private filterAndPaginate(): void {
    let filtered = this.allTransactions;

    if (this.fromDate) {
      filtered = filtered.filter(t => {
        if (!t.invoiceDate) return false;
        return t.invoiceDate.substring(0, 10) >= this.fromDate;
      });
    }

    if (this.toDate) {
      filtered = filtered.filter(t => {
        if (!t.invoiceDate) return false;
        return t.invoiceDate.substring(0, 10) <= this.toDate;
      });
    }

    this.transactions = filtered;
    this.currentPage = 1;
    this.applyPagination();
  }

  private loadTransactions(): void {
    this.isLoading = true;
    this.error = '';
    this.masterService
      .getLedgerTransactions(this.ledgerId)
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: (res: LedgerTransactionResponse) => {
          this.ledgerTitle = res.ledgerTitle;
          this.accountGroupName = res.accountGroupName;
          this.openingBalance = res.openingBalance;
          this.closingBalance = res.closingBalance;
          this.allTransactions = res.transactions;
          this.filterAndPaginate();
        },
        error: (err: unknown) => {
          this.error = getApiErrorMessage(err, 'Unable to load transactions.');
          this.toast.error(this.error);
        }
      });
  }

  formatCurrency(value: number): string {
    return '₹' + value.toLocaleString('en-IN');
  }
}
