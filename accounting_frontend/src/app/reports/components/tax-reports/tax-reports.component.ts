/**
 * TaxReportsComponent
 * --------------------
 * Displays 4 report types: Sales Register, Purchase Register,
 * Sales Tax Split, and Purchase Tax Split.
 *
 * Tax-split reports use ag-grid Community's full-width row feature
 * to render an inline detail panel (TaxDetailRendererComponent)
 * directly under the clicked row — no Enterprise license required.
 */
import { Component, OnInit } from '@angular/core';
import { ColDef, GridApi, GridReadyEvent, IsFullWidthRowParams, RowClickedEvent, RowHeightParams } from 'ag-grid-community';
import { ReportsService, CommonReportParams } from '../../services/reports.service';
import { MasterService, CustomerDto, VendorDto } from '../../../master/services/master.service';
import { TaxDetailRendererComponent } from './tax-detail-renderer.component';
import { ExportService, ExportColumn } from '../../../shared/services/export.service';

@Component({
  selector: 'app-tax-reports',
  standalone: false,
  templateUrl: './tax-reports.component.html',
  styleUrl: './tax-reports.component.scss'
})
export class TaxReportsComponent implements OnInit {

  // ── Filter fields ──
  selectedReportType: string = 'salesRegister';
  fromDate = '';
  toDate = '';
  selectedBranchId: number | null = null;
  selectedCustomerId: number | null = null;
  selectedVendorId: number | null = null;

  // ── Dropdown data ──
  branches: any[] = [];
  customers: CustomerDto[] = [];
  vendors: VendorDto[] = [];

  // ── Summary card totals ──
  totalRecords = 0;
  totalTaxableAmount = 0;
  totalTaxAmount = 0;
  totalAmount = 0;

  // ── Full-width detail row support (ag-grid Community workaround) ──
  // rawData holds the original API rows; rowData may include injected detail rows.
  // expandedNo tracks which row (by `no` field) is currently expanded.
  private gridApi!: GridApi;
  private rawData: any[] = [];
  private expandedNo: number | null = null;

  /** Angular component used to render inline detail for full-width rows */
  fullWidthCellRenderer = TaxDetailRendererComponent;

  /** Callback: returns true for injected detail-row objects */
  isFullWidthRow = (params: IsFullWidthRowParams): boolean => {
    return params.rowNode.data?._isDetail === true;
  };

  /** Callback: returns dynamic height for detail rows, standard 54px for data rows */
  getRowHeight = (params: RowHeightParams): number => {
    if (params.data?._isDetail) {
      const row = params.data._parentRow;
      const slabCount = this.countNonZeroSlabs(row);
      // header(60) + title(30) + thead(34) + rows(slabCount*36) + footer(50) + padding(40) + border(6)
      return 220 + slabCount * 36;
    }
    return 54; // must match [rowHeight]="54" in template
  };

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

  rowData: any[] = [];
  columnDefs: ColDef[] = [];

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  get totalFilteredCount(): number {
    return this.rawData.length;
  }

  get totalPages(): number {
    return Math.ceil(this.totalFilteredCount / this.pageSize);
  }

  get startItem(): number {
    return this.totalFilteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.totalFilteredCount);
  }

  getPageNumbers(): number[] {
    const pages: number[] = [];
    const maxVisiblePages = 5;
    let startPage = Math.max(1, this.currentPage - Math.floor(maxVisiblePages / 2));
    let endPage = Math.min(this.totalPages, startPage + maxVisiblePages - 1);
    if (endPage - startPage + 1 < maxVisiblePages) {
      startPage = Math.max(1, endPage - maxVisiblePages + 1);
    }
    for (let i = startPage; i <= endPage; i++) {
      pages.push(i);
    }
    return pages;
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages && page !== this.currentPage) {
      this.currentPage = page;
      this.rebuildRowData();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.rebuildRowData();
  }

  constructor(
    private reportsService: ReportsService,
    private masterService: MasterService,
    private exportService: ExportService
  ) {}

  ngOnInit(): void {
    const today = new Date().toISOString().split('T')[0];
    this.fromDate = today;
    this.toDate = today;
    this.setColumnDefs();
    this.loadBranches();
    this.loadCustomers();
    this.loadVendors();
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

  loadVendors(): void {
    this.masterService.getVendors().subscribe({
      next: (res) => this.vendors = res || [],
      error: (err) => console.error('Error loading vendors:', err)
    });
  }

  /** Sets column definitions based on the selected report type */
  setColumnDefs(): void {
    switch (this.selectedReportType) {
      case 'salesRegister':
      case 'purchaseRegister':
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) || 'N/A' },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 130, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Ref No', field: 'refNo', width: 120, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Party', field: 'party', flex: 1, minWidth: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'GSTIN', field: 'gstin', width: 160, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Narration', field: 'narration', width: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Taxable Amount', field: 'taxableAmount', width: 150, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Tax Amount', field: 'taxAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Total Amount', field: 'totalAmount', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${p.value?.toLocaleString('en-IN') || 0}</span>` }
        ];
        break;

      case 'salesTaxSplit':
      case 'purchaseTaxSplit':
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) || 'N/A' },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 130, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:500;">${p.value || 'N/A'}</span>` },
          { headerName: 'Party', field: 'party', flex: 1, minWidth: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Type', field: 'invoiceType', width: 100, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'MOP', field: 'mop', width: 120, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'GSTIN', field: 'gstin', width: 160, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Cash Disc', field: 'cashDiscount', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Round Off', field: 'roundOff', width: 100, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Total', field: 'total', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${p.value?.toLocaleString('en-IN') || 0}</span>` }
        ];
        break;

      case 'salesTaxSplitSummary':
        this.columnDefs = [
          { headerName: 'Tax Rate (%)', field: 'taxRate', width: 130, valueFormatter: (p: any) => p.value == null ? 'N/A' : `${p.value}%` },
          { headerName: 'Taxable Amount', field: 'taxableAmount', flex: 1, minWidth: 140, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'SGST', field: 'sgstAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'CGST', field: 'cgstAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'IGST', field: 'igstAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Total Tax', field: 'totalTax', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Total', field: 'total', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${p.value?.toLocaleString('en-IN') || 0}</span>` }
        ];
        break;

      case 'gstr1':
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) || 'N/A' },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 130, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:500;">${p.value || 'N/A'}</span>` },
          { headerName: 'Party', field: 'party', flex: 1, minWidth: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'GSTIN', field: 'gstin', width: 160, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Place of Supply', field: 'placeOfSupply', width: 140, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Type', field: 'invoiceType', width: 100, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Taxable Amt', field: 'taxableAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'IGST', field: 'igstAmount', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'CGST', field: 'cgstAmount', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'SGST', field: 'sgstAmount', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString('en-IN') || 0}` },
          { headerName: 'Total', field: 'totalAmount', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${p.value?.toLocaleString('en-IN') || 0}</span>` }
        ];
        break;
    }
  }

  /** Formats ISO date string to Indian locale (dd/mm/yyyy) */
  formatDate(dateString: string): string {
    if (!dateString) return '';
    const date = new Date(dateString);
    return date.toLocaleDateString('en-IN');
  }

  getReportTitle(): string {
    switch (this.selectedReportType) {
      case 'salesRegister': return 'Sales Register';
      case 'purchaseRegister': return 'Purchase Register';
      case 'salesTaxSplit': return 'Sales Tax Split Report';
      case 'purchaseTaxSplit': return 'Purchase Tax Split Report';
      case 'salesTaxSplitSummary': return 'Sales Tax Split Summary Report';
      case 'gstr1': return 'GSTR1 Report';
      default: return 'Tax Report';
    }
  }

  onGridReady(event: GridReadyEvent): void {
    this.gridApi = event.api;
  }

  /**
   * Toggles the inline detail row for tax-split reports.
   * Clicking the same row collapses it; clicking a different row
   * expands that one (only one detail open at a time).
   */
  onRowClicked(event: RowClickedEvent): void {
    if (this.selectedReportType !== 'salesTaxSplit' && this.selectedReportType !== 'purchaseTaxSplit') return;
    const row = event.data;
    if (row._isDetail) return; // ignore clicks on detail rows

    this.expandedNo = this.expandedNo === row.no ? null : row.no;
    this.rebuildRowData();
  }

  /**
   * Rebuilds rowData by iterating rawData and inserting a
   * synthetic `{ _isDetail, _parentRow }` object after the expanded row.
   * ag-grid's isFullWidthRow callback recognises these and renders
   * TaxDetailRendererComponent for them.
   */
  private rebuildRowData(): void {
    const startIndex = (this.currentPage - 1) * this.pageSize;
    const pageData = this.rawData.slice(startIndex, startIndex + this.pageSize);
    const result: any[] = [];
    for (const row of pageData) {
      result.push(row);
      if (this.expandedNo === row.no) {
        result.push({ _isDetail: true, _parentRow: row });
      }
    }
    this.rowData = result;
  }

  /** Counts how many of the 7 GST slab groups have non-zero values (used for row height calc) */
  private countNonZeroSlabs(row: any): number {
    const slabs = [
      { amount: row.amount0, sgst: row.sgst0, cgst: row.cgst0 },
      { amount: row.amount1, sgst: row.sgst1, cgst: row.cgst1 },
      { amount: row.amount3, sgst: row.sgst3, cgst: row.cgst3 },
      { amount: row.amount5, sgst: row.sgst5, cgst: row.cgst5 },
      { amount: row.amount12, sgst: row.sgst12, cgst: row.cgst12 },
      { amount: row.amount18, sgst: row.sgst18, cgst: row.cgst18 },
      { amount: row.amount40, sgst: row.sgst40, cgst: row.cgst40 }
    ];
    return slabs.filter(s => s.amount || s.sgst || s.cgst).length;
  }

  /** Sums SGST + CGST across all 7 slab groups from the totals response */
  private computeTaxSplitTotals(total: any): { totalTax: number; totalAmount: number } {
    const sgstTotal = (total?.sgst0 || 0) + (total?.sgst1 || 0) + (total?.sgst3 || 0) +
      (total?.sgst5 || 0) + (total?.sgst12 || 0) + (total?.sgst18 || 0) + (total?.sgst40 || 0);
    const cgstTotal = (total?.cgst0 || 0) + (total?.cgst1 || 0) + (total?.cgst3 || 0) +
      (total?.cgst5 || 0) + (total?.cgst12 || 0) + (total?.cgst18 || 0) + (total?.cgst40 || 0);
    return { totalTax: sgstTotal + cgstTotal, totalAmount: total?.total || 0 };
  }

  applyFilter(): void {
    if (!this.fromDate || !this.toDate) return;

    this.setColumnDefs();
    this.expandedNo = null;

    const base = { fromDate: this.fromDate, toDate: this.toDate };
    const branchId = this.selectedBranchId;
    const customerId = this.selectedCustomerId;
    const vendorId = this.selectedVendorId;

    switch (this.selectedReportType) {
      case 'salesRegister':
        this.reportsService.getSalesRegister({
          ...base,
          ...(branchId != null && { branchId }),
          ...(customerId != null && { customerId })
        }).subscribe({
          next: (res) => {
            this.rawData = res.details || [];
            this.currentPage = 1;
            this.rowData = [...this.rawData.slice(0, this.pageSize)];
            this.totalRecords = this.rawData.length;
            this.totalTaxableAmount = res.total?.totalTaxableAmount || 0;
            this.totalTaxAmount = res.total?.totalTaxAmount || 0;
            this.totalAmount = res.total?.totalAmount || 0;
          },
          error: (err) => console.error('Error fetching sales register:', err)
        });
        break;

      case 'purchaseRegister':
        this.reportsService.getPurchaseRegister({
          ...base,
          ...(branchId != null && { branchId }),
          ...(vendorId != null && { vendorId })
        }).subscribe({
          next: (res) => {
            this.rawData = res.details || [];
            this.currentPage = 1;
            this.rowData = [...this.rawData.slice(0, this.pageSize)];
            this.totalRecords = this.rawData.length;
            this.totalTaxableAmount = res.total?.totalTaxableAmount || 0;
            this.totalTaxAmount = res.total?.totalTaxAmount || 0;
            this.totalAmount = res.total?.totalAmount || 0;
          },
          error: (err) => console.error('Error fetching purchase register:', err)
        });
        break;

      case 'salesTaxSplit':
        this.reportsService.getSalesTaxSplit({
          ...base,
          ...(branchId != null && { branchId })
        }).subscribe({
          next: (res) => {
            this.rawData = res.details || [];
            this.currentPage = 1;
            this.rebuildRowData();
            this.totalRecords = this.rawData.length;
            const totals = this.computeTaxSplitTotals(res.total);
            this.totalTaxAmount = totals.totalTax;
            this.totalAmount = totals.totalAmount;
          },
          error: (err) => console.error('Error fetching sales tax split:', err)
        });
        break;

      case 'purchaseTaxSplit':
        this.reportsService.getPurchaseTaxSplit({
          ...base,
          ...(branchId != null && { branchId })
        }).subscribe({
          next: (res) => {
            this.rawData = res.details || [];
            this.currentPage = 1;
            this.rebuildRowData();
            this.totalRecords = this.rawData.length;
            const totals = this.computeTaxSplitTotals(res.total);
            this.totalTaxAmount = totals.totalTax;
            this.totalAmount = totals.totalAmount;
          },
          error: (err) => console.error('Error fetching purchase tax split:', err)
        });
        break;

      case 'salesTaxSplitSummary': {
        const params: CommonReportParams = { ...base, ...(branchId != null && { branchId }) };
        this.reportsService.getSalesTaxSplitSummary(params).subscribe({
          next: (res) => {
            this.rawData = res.details || [];
            this.currentPage = 1;
            this.rowData = [...this.rawData.slice(0, this.pageSize)];
            this.totalRecords = this.rawData.length;
            const t = res.total || {};
            this.totalTaxAmount = (t.totalTax ?? t.sgstAmount ?? 0) + (t.cgstAmount ?? 0) + (t.igstAmount ?? 0);
            this.totalAmount = t.total ?? t.totalAmount ?? 0;
          },
          error: (err) => console.error('Error fetching sales tax split summary:', err)
        });
        break;
      }

      case 'gstr1': {
        const params: CommonReportParams = { ...base, ...(branchId != null && { branchId }) };
        this.reportsService.getGstr1(params).subscribe({
          next: (res) => {
            this.rawData = res.details || [];
            this.currentPage = 1;
            this.rowData = [...this.rawData.slice(0, this.pageSize)];
            this.totalRecords = this.rawData.length;
            const t = res.total || {};
            this.totalTaxAmount = (t.totalTax ?? t.igstAmount ?? 0) + (t.cgstAmount ?? 0) + (t.sgstAmount ?? 0);
            this.totalAmount = t.totalAmount ?? t.total ?? 0;
          },
          error: (err) => console.error('Error fetching GSTR1:', err)
        });
        break;
      }
    }
  }

  exportToExcel(): void {
    // For tax-split reports, export rawData (excludes detail rows)
    const dataToExport = this.selectedReportType.includes('TaxSplit') ? this.rawData : this.rowData;
    
    if (!dataToExport || dataToExport.length === 0) {
      alert('No data to export');
      return;
    }

    // Filter out detail rows
    const filteredData = dataToExport.filter((row: any) => !row._isDetail);

    const columns: ExportColumn[] = this.columnDefs
      .filter(col => col.field)
      .map(col => ({
        header: col.headerName || col.field || '',
        field: col.field!,
        formatter: this.getExportFormatter(col.field!)
      }));

    const reportName = this.getExportReportName();
    this.exportService.exportToExcel(filteredData, {
      fileName: `${reportName}_${this.fromDate}_to_${this.toDate}`,
      sheetName: reportName.replace(/_/g, ' '),
      columns
    });
  }

  private getExportReportName(): string {
    switch (this.selectedReportType) {
      case 'salesRegister': return 'Sales_Register';
      case 'purchaseRegister': return 'Purchase_Register';
      case 'salesTaxSplit': return 'Sales_Tax_Split';
      case 'purchaseTaxSplit': return 'Purchase_Tax_Split';
      case 'salesTaxSplitSummary': return 'Sales_Tax_Split_Summary';
      case 'gstr1': return 'GSTR1';
      default: return 'Tax_Report';
    }
  }

  private getExportFormatter(field: string): ((value: any, row: any) => string | number) | undefined {
    const currencyFields = ['taxableAmount', 'taxAmount', 'totalAmount', 'cashDiscount', 'roundOff', 'total'];
    const dateFields = ['invoiceDate'];

    if (currencyFields.includes(field)) {
      return (value) => this.exportService.formatCurrency(value);
    }
    if (dateFields.includes(field)) {
      return (value) => this.exportService.formatDate(value);
    }
    return undefined;
  }
}
