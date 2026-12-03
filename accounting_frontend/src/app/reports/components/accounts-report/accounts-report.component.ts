import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ColDef, GridApi, GridReadyEvent } from 'ag-grid-community';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { ExportService, ExportColumn } from '../../../shared/services/export.service';
import { MasterService, LedgerDto } from '../../../master/services/master.service';

@Component({
  selector: 'app-accounts-report',
  standalone: false,
  templateUrl: './accounts-report.component.html',
  styleUrl: './accounts-report.component.scss'
})
export class AccountsReportComponent implements OnInit {

  // ── Filters ──
  selectedReportType = 'billFifoSettlement';
  fromDate = '';
  toDate = '';
  selectedBranchId: number | null = null;

  // ── Voucher Report Filters ──
  selectedVoucherType = 'All';
  selectedLedgerId: number | null = null;
  voucherTypes = ['All', 'PaymentVoucher', 'ReceiptVoucher'];

  // ── Dropdowns ──
  branches: any[] = [];
  ledgers: LedgerDto[] = [];

  // ── Summary ──
  totalRecords = 0;
  totalAmount = 0;
  totalSettled = 0;
  // Voucher Report summaries
  totalPayment = 0;
  totalReceipt = 0;

  // ── Grid ──
  private gridApi!: GridApi;
  rowData: any[] = [];
  private rawData: any[] = [];

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: { display: 'flex', alignItems: 'center', fontSize: '14px', color: '#333' }
  };

  columnDefs: ColDef[] = [];

  // ── Pagination ──
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  get totalFilteredCount(): number { return this.rawData.length; }
  get totalPages(): number { return Math.ceil(this.totalFilteredCount / this.pageSize); }
  get startItem(): number { return this.totalFilteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1; }
  get endItem(): number { return Math.min(this.currentPage * this.pageSize, this.totalFilteredCount); }

  constructor(
    private readonly http: HttpClient,
    private readonly masterService: MasterService,
    private readonly exportService: ExportService
  ) {}

  ngOnInit(): void {
    const today = new Date().toISOString().split('T')[0];
    this.fromDate = today;
    this.toDate = today;
    this.setColumnDefs();
    this.loadBranches();
    this.loadLedgers();
  }

  loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (res) => this.branches = res.branches || res.branch || [],
      error: (err) => console.error('Error loading branches:', err)
    });
  }

  loadLedgers(): void {
    this.masterService.getLedgers().subscribe({
      next: (res) => this.ledgers = res,
      error: (err) => console.error('Error loading ledgers:', err)
    });
  }

  onReportTypeChange(): void {
    this.rawData = [];
    this.rowData = [];
    this.totalRecords = 0;
    this.totalAmount = 0;
    this.totalSettled = 0;
    this.totalPayment = 0;
    this.totalReceipt = 0;
    this.setColumnDefs();
  }

  setColumnDefs(): void {
    switch (this.selectedReportType) {
      case 'voucherReport':
        // fall through to set columns below
        this.columnDefs = [
          { headerName: '#', field: 'slNo', width: 70 },
          {
            headerName: 'Date', field: 'voucherDate', width: 130,
            valueFormatter: (p: any) => p.value ? new Date(p.value).toLocaleDateString('en-IN', { day: '2-digit', month: '2-digit', year: 'numeric' }) : ''
          },
          {
            headerName: 'Voucher No', field: 'voucherNo', width: 150,
            cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">${p.value || ''}</span>`
          },
          {
            headerName: 'Type', field: 'voucherType', width: 170,
            cellRenderer: (p: any) => {
              const isPayment = p.value === 'PaymentVoucher';
              const color  = isPayment ? '#D97706' : '#059669';
              const bg     = isPayment ? '#FFF8E1' : '#ECFDF5';
              const border = isPayment ? '#FCD34D' : '#6EE7B7';
              const label  = isPayment ? 'Payment Voucher' : 'Receipt Voucher';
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
          }
        ];
        break;

      case 'billFifoSettlement':
      default:
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 70 },
          { headerName: 'Customer', field: 'customerName', flex: 1, minWidth: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:500;">${p.value || 'N/A'}</span>` },
          { headerName: 'Invoice Date', field: 'invoiceDate', width: 130, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Invoice Amount', field: 'invoiceAmount', width: 145, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Receipt No', field: 'receiptNo', width: 130, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Receipt Date', field: 'receiptDate', width: 130, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Settled Amount', field: 'settledAmount', width: 145, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Balance', field: 'balanceAmount', width: 130, cellRenderer: (p: any) => `<span style="color:#EF4444;font-weight:600;">₹${(p.value || 0).toLocaleString('en-IN')}</span>` }
        ];
        break;
    }
  }

  getReportTitle(): string {
    switch (this.selectedReportType) {
      case 'billFifoSettlement': return 'Bill FIFO Settlement Report';
      case 'voucherReport': return 'Voucher Report';
      default: return 'Accounts Report';
    }
  }

  private getExportReportName(): string {
    switch (this.selectedReportType) {
      case 'billFifoSettlement': return 'Bill_FIFO_Settlement';
      case 'voucherReport': return 'Voucher_Report';
      default: return 'Accounts_Report';
    }
  }

  applyFilter(): void {
    if (!this.fromDate || !this.toDate) return;
    this.setColumnDefs();

    const params: any = { fromDate: this.fromDate, toDate: this.toDate };
    if (this.selectedBranchId != null) params.branchId = this.selectedBranchId;

    switch (this.selectedReportType) {
      case 'voucherReport':
        if (this.selectedVoucherType !== 'All') params.voucherType = this.selectedVoucherType;
        if (this.selectedLedgerId != null) params.ledgerId = this.selectedLedgerId;
        this.http.get<any>(`${API_BASE_URL}/Reports/VoucherHistory`, { params }).subscribe({
          next: (res) => {
            this.rawData = res.rows || [];
            this.totalRecords = this.rawData.length;
            this.totalPayment = res.totalPaymentAmount ?? 0;
            this.totalReceipt = res.totalReceiptAmount ?? 0;
            this.totalAmount = 0;
            this.totalSettled = 0;
            this.currentPage = 1;
            this.updatePageData();
          },
          error: (err) => console.error('Error fetching Voucher Report:', err)
        });
        break;

      case 'billFifoSettlement':
      default:
        this.http.get<any>(`${API_BASE_URL}/Reports/BillFifoSettlement`, { params }).subscribe({
          next: (res) => {
            this.rawData = res.details || res.data || [];
            this.currentPage = 1;
            this.updatePageData();
            this.totalRecords = this.rawData.length;
            const t = res.total || {};
            this.totalAmount = t.totalInvoiceAmount ?? t.totalAmount ?? 0;
            this.totalSettled = t.totalSettledAmount ?? t.settledAmount ?? 0;
            this.totalPayment = 0;
            this.totalReceipt = 0;
          },
          error: (err) => console.error('Error fetching Bill FIFO Settlement:', err)
        });
        break;
    }
  }

  private updatePageData(): void {
    const start = (this.currentPage - 1) * this.pageSize;
    this.rowData = [...this.rawData.slice(start, start + this.pageSize)];
  }

  onGridReady(event: GridReadyEvent): void {
    this.gridApi = event.api;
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

  formatDate(dateString: string): string {
    if (!dateString) return '';
    return new Date(dateString).toLocaleDateString('en-IN');
  }

  exportToExcel(): void {
    if (!this.rawData.length) { alert('No data to export'); return; }
    const columns: ExportColumn[] = this.columnDefs
      .filter(c => c.field)
      .map(c => ({ header: c.headerName || c.field || '', field: c.field || '' }));
    this.exportService.exportToExcel(this.rawData, {
      fileName: `${this.getExportReportName()}_${this.fromDate}_to_${this.toDate}`,
      sheetName: this.getReportTitle(),
      columns
    });
  }
}
