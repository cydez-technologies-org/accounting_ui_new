import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ColDef, GridApi, GridReadyEvent } from 'ag-grid-community';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { MasterService } from '../../../master/services/master.service';

interface VoucherRow {
  slNo: number;
  voucherType: string;
  voucherId: number;
  voucherNo: string;
  voucherDate: string;
  paymentMethod: string;
  branchName: string;
  totalAmount: number;
  remarks?: string;
  entries: { ledgerName: string; narration?: string; amount: number }[];
}

@Component({
  selector: 'app-voucher-history',
  standalone: false,
  templateUrl: './voucher-history.component.html',
  styleUrl: './voucher-history.component.scss'
})
export class VoucherHistoryComponent implements OnInit {

  // ── Filters ──
  fromDate = '';
  toDate = '';
  selectedBranchId: number | null = null;
  selectedVoucherType = 'All';

  // ── Dropdowns ──
  branches: any[] = [];
  voucherTypes = ['All', 'PaymentVoucher', 'ReceiptVoucher'];

  // ── Summary ──
  totalRecords = 0;
  totalPayment = 0;
  totalReceipt = 0;

  // ── State ──
  isLoading = false;
  hasSearched = false;

  // ── Data ──
  allRows: VoucherRow[] = [];
  pagedRows: VoucherRow[] = [];

  // ── AG Grid ──
  private gridApi!: GridApi;

  columnDefs: ColDef[] = [
    { headerName: '#', field: 'slNo', width: 70 },
    {
      headerName: 'Date', field: 'voucherDate', width: 130,
      valueFormatter: (p) => p.value ? new Date(p.value).toLocaleDateString('en-IN', { day: '2-digit', month: '2-digit', year: 'numeric' }) : ''
    },
    {
      headerName: 'Voucher No', field: 'voucherNo', width: 150,
      cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">${p.value || ''}</span>`
    },
    {
      headerName: 'Type', field: 'voucherType', width: 170,
      cellRenderer: (p: any) => {
        const isPayment = p.value === 'PaymentVoucher';
        const color   = isPayment ? '#D97706' : '#059669';
        const bg      = isPayment ? '#FFF8E1' : '#ECFDF5';
        const border  = isPayment ? '#FCD34D' : '#6EE7B7';
        const label   = isPayment ? 'Payment Voucher' : 'Receipt Voucher';
        return `<span style="background:${bg};color:${color};border:1px solid ${border};padding:3px 10px;border-radius:999px;font-size:12px;font-weight:600;">${label}</span>`;
      }
    },
    {
      headerName: 'Ledgers', flex: 1, minWidth: 160,
      valueGetter: (p: any) => p.data.entries?.map((e: any) => e.ledgerName).join(', ') || ''
    },
    { headerName: 'Remarks', field: 'remarks', width: 160 },
    { headerName: 'Branch', field: 'branchName', width: 140 },
    { headerName: 'Payment Method', field: 'paymentMethod', width: 160 },
    {
      headerName: 'Amount', field: 'totalAmount', width: 140,
      cellRenderer: (p: any) =>
        `<span style="color:#2563EB;font-weight:700;">₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Actions', width: 90, sortable: false,
      cellRenderer: () => `
        <div class="table-actions">
          <button class="action-btn delete-btn" title="Delete"><i class="bi bi-trash"></i></button>
        </div>
      `,
      onCellClicked: (params: any) => {
        const target = params.event?.target as HTMLElement;
        if (target?.closest('.delete-btn')) {
          this.deleteVoucher(params.data);
        }
      },
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
    }
  ];

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: { display: 'flex', alignItems: 'center', fontSize: '14px', color: '#333' }
  };

  onGridReady(event: GridReadyEvent): void {
    this.gridApi = event.api;
  }

  // ── Pagination ──
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  get totalFilteredCount(): number { return this.allRows.length; }
  get totalPages(): number { return Math.ceil(this.totalFilteredCount / this.pageSize); }
  get startItem(): number { return this.totalFilteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1; }
  get endItem(): number { return Math.min(this.currentPage * this.pageSize, this.totalFilteredCount); }

  constructor(
    private readonly http: HttpClient,
    private readonly masterService: MasterService
  ) {}

  ngOnInit(): void {
    this.selectToday();
    this.loadBranches();
  }

  loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (res) => this.branches = res.branches || res.branch || [],
      error: (err) => console.error('Error loading branches:', err)
    });
  }

  // ── Quick Selection ──
  selectToday(): void {
    const today = new Date().toISOString().split('T')[0];
    this.fromDate = today;
    this.toDate = today;
  }

  selectThisWeek(): void {
    const now = new Date();
    const day = now.getDay();
    const monday = new Date(now);
    monday.setDate(now.getDate() - (day === 0 ? 6 : day - 1));
    this.fromDate = monday.toISOString().split('T')[0];
    this.toDate = new Date().toISOString().split('T')[0];
  }

  selectThisMonth(): void {
    const now = new Date();
    const first = new Date(now.getFullYear(), now.getMonth(), 1);
    this.fromDate = first.toISOString().split('T')[0];
    this.toDate = new Date().toISOString().split('T')[0];
  }

  isQuickActive(period: 'today' | 'week' | 'month'): boolean {
    const today = new Date();
    const todayStr = today.toISOString().split('T')[0];
    if (period === 'today') {
      return this.fromDate === todayStr && this.toDate === todayStr;
    } else if (period === 'week') {
      const day = today.getDay();
      const monday = new Date(today);
      monday.setDate(today.getDate() - (day === 0 ? 6 : day - 1));
      return this.fromDate === monday.toISOString().split('T')[0] && this.toDate === todayStr;
    } else if (period === 'month') {
      const first = new Date(today.getFullYear(), today.getMonth(), 1);
      return this.fromDate === first.toISOString().split('T')[0] && this.toDate === todayStr;
    }
    return false;
  }

  applyFilter(): void {
    if (!this.fromDate || !this.toDate) return;

    const params: any = { fromDate: this.fromDate, toDate: this.toDate };
    if (this.selectedBranchId != null) params.branchId = this.selectedBranchId;
    if (this.selectedVoucherType !== 'All') params.voucherType = this.selectedVoucherType;

    this.isLoading = true;
    this.http.get<any>(`${API_BASE_URL}/Reports/VoucherHistory`, { params }).subscribe({
      next: (res) => {
        this.allRows = res.rows || [];
        this.totalRecords = this.allRows.length;
        this.totalPayment = res.totalPaymentAmount ?? 0;
        this.totalReceipt = res.totalReceiptAmount ?? 0;
        this.currentPage = 1;
        this.updatePageData();
        this.hasSearched = true;
        this.isLoading = false;
      },
      error: (err) => {
        console.error('Error fetching voucher history:', err);
        this.isLoading = false;
      }
    });
  }

  private updatePageData(): void {
    const start = (this.currentPage - 1) * this.pageSize;
    this.pagedRows = this.allRows.slice(start, start + this.pageSize);
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages && page !== this.currentPage) {
      this.currentPage = page;
      this.updatePageData();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.updatePageData();
  }

  getPageNumbers(): number[] {
    const pages: number[] = [];
    const maxVisible = 5;
    let start = Math.max(1, this.currentPage - Math.floor(maxVisible / 2));
    const end = Math.min(this.totalPages, start + maxVisible - 1);
    if (end - start + 1 < maxVisible) start = Math.max(1, end - maxVisible + 1);
    for (let i = start; i <= end; i++) pages.push(i);
    return pages;
  }

  isPayment(row: VoucherRow): boolean {
    return row.voucherType === 'PaymentVoucher';
  }

  deleteVoucher(row: VoucherRow): void {
    if (!confirm(`Delete ${row.voucherType === 'PaymentVoucher' ? 'Payment' : 'Receipt'} Voucher "${row.voucherNo}"?`)) return;
    const endpoint = row.voucherType === 'PaymentVoucher'
      ? `${API_BASE_URL}/PaymentVoucher/${row.voucherId}`
      : `${API_BASE_URL}/ReceiptVoucher/${row.voucherId}`;
    this.http.delete(endpoint).subscribe({
      next: () => this.applyFilter(),
      error: (err) => {
        console.error('Error deleting voucher:', err);
        alert('Failed to delete voucher. Please try again.');
      }
    });
  }

  getEntryNames(row: VoucherRow): string {
    return row.entries?.map(e => e.ledgerName).filter(Boolean).join(', ') || '';
  }

  formatDate(dateString: string): string {
    if (!dateString) return '';
    return new Date(dateString).toLocaleDateString('en-IN', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  exportToExcel(): void {
    if (this.allRows.length === 0) return;
    const headers = ['No', 'Date', 'Voucher No', 'Type', 'Ledgers', 'Remarks', 'Payment Method', 'Branch', 'Amount'];
    const rows = this.allRows.map((r) => [
      r.slNo,
      this.formatDate(r.voucherDate),
      r.voucherNo,
      r.voucherType,
      this.getEntryNames(r),
      r.remarks || '',
      r.paymentMethod,
      r.branchName,
      r.totalAmount
    ]);
    const csvContent = [headers, ...rows].map(r => r.join(',')).join('\n');
    const blob = new Blob([csvContent], { type: 'text/csv' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'voucher-history.csv';
    a.click();
    URL.revokeObjectURL(url);
  }
}
