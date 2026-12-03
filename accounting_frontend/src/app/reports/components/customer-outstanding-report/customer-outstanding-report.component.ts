import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ColDef, GridApi, GridReadyEvent } from 'ag-grid-community';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { ExportService, ExportColumn } from '../../../shared/services/export.service';
import { MasterService } from '../../../master/services/master.service';

@Component({
  selector: 'app-customer-outstanding-report',
  standalone: false,
  templateUrl: './customer-outstanding-report.component.html',
  styleUrl: './customer-outstanding-report.component.scss'
})
export class CustomerOutstandingReportComponent implements OnInit {

  // ── Filters ──
  fromDate = '';
  toDate = '';
  selectedBranchId: number | null = null;
  selectedCustomerId: number | null = null;

  // ── Dropdowns ──
  branches: any[] = [];
  customers: any[] = [];

  // ── Summary ──
  totalRecords = 0;
  totalOutstanding = 0;

  // ── Grid ──
  private gridApi!: GridApi;
  rowData: any[] = [];
  private rawData: any[] = [];

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: { display: 'flex', alignItems: 'center', fontSize: '14px', color: '#333' }
  };

  columnDefs: ColDef[] = [
    { headerName: 'No', field: 'no', width: 70 },
    { headerName: 'Customer', field: 'customerName', flex: 1, minWidth: 150, valueFormatter: (p: any) => p.value || 'N/A' },
    { headerName: 'Phone', field: 'phone', width: 130, valueFormatter: (p: any) => p.value || 'N/A' },
    { headerName: 'Invoice No', field: 'invoiceNo', width: 140, valueFormatter: (p: any) => p.value || 'N/A' },
    { headerName: 'Invoice Date', field: 'invoiceDate', width: 130, valueFormatter: (p: any) => this.formatDate(p.value) },
    { headerName: 'Invoice Amount', field: 'invoiceAmount', width: 140, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
    { headerName: 'Paid Amount', field: 'paidAmount', width: 130, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
    { headerName: 'Outstanding', field: 'outstandingAmount', width: 140, cellRenderer: (p: any) => `<span style="color:#EF4444;font-weight:600;">₹${(p.value || 0).toLocaleString('en-IN')}</span>` }
  ];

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
    this.loadBranches();
    this.loadCustomers();
  }

  loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (res) => this.branches = res.branches || res.branch || [],
      error: (err) => console.error('Error loading branches:', err)
    });
  }

  loadCustomers(): void {
    this.masterService.getCustomers().subscribe({
      next: (res) => this.customers = res || [],
      error: (err) => console.error('Error loading customers:', err)
    });
  }

  applyFilter(): void {
    if (!this.fromDate || !this.toDate) return;

    const params: any = { fromDate: this.fromDate, toDate: this.toDate };
    if (this.selectedBranchId != null) params.branchId = this.selectedBranchId;
    if (this.selectedCustomerId != null) params.customerId = this.selectedCustomerId;

    this.http.get<any>(`${API_BASE_URL}/Reports/CustomerOutstanding`, { params }).subscribe({
      next: (res) => {
        this.rawData = res.details || res.data || res || [];
        this.currentPage = 1;
        this.updatePageData();
        this.totalRecords = this.rawData.length;
        const total = res.total || {};
        this.totalOutstanding = total.totalOutstanding ?? total.outstandingAmount ?? 0;
      },
      error: (err) => console.error('Error fetching customer outstanding report:', err)
    });
  }

  private updatePageData(): void {
    const start = (this.currentPage - 1) * this.pageSize;
    this.rowData = this.rawData.slice(start, start + this.pageSize);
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
      .map(c => ({ header: c.headerName || c.field!, field: c.field! }));
    this.exportService.exportToExcel(this.rawData, {
      fileName: `Customer_Outstanding_${this.fromDate}_to_${this.toDate}`,
      sheetName: 'Customer Outstanding',
      columns
    });
  }
}
