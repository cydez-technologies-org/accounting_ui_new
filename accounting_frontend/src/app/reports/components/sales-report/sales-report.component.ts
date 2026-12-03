import { Component, OnInit, HostListener, ElementRef } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ColDef, GridReadyEvent } from 'ag-grid-community';
import { ReportsService, DayBookResponse, SalesByItemsResponse, SalesCategoryWiseProfitResponse, InvoiceWiseProfitResponse, SalesProfitAnalysisDetailResponse } from '../../services/reports.service';
import { MasterService, ItemDto, VariantType } from '../../../master/services/master.service';
import { ExportService, ExportColumn } from '../../../shared/services/export.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

export interface ProductDropdownItem {
  itemId: number;
  variantId?: number;
  itemName: string;
  variantName?: string;
}

@Component({
  selector: 'app-sales-report',
  standalone: false,
  templateUrl: './sales-report.component.html',
  styleUrl: './sales-report.component.scss'
})
export class SalesReportComponent implements OnInit {
  selectedReportType = 'dayBook';
  fromDate = '';
  toDate = '';
  selectedBranchId?: number;
  selectedCustomerId?: number;
  selectedInvoiceType = '';
  selectedItemId?: number;
  selectedVariantId?: number;
  branches: any[] = [];
  customers: any[] = [];
  items: ItemDto[] = [];

  // Invoice type filters for report types
  selectedSalesItemInvoiceType = '';   // '' | 'sale' | 'localsale'
  selectedSalesReturnInvoiceType = ''; // '' | 'sale' | 'localsale'

  // Area Wise filters (client-side)
  selectedAreaInvoiceType = '';  // '' | 'sale' | 'localsale'
  selectedAreaCustomer = '';     // text search, client-side
  selectedAreaName = '';         // text search, client-side
  areaWiseAreas: string[] = [];  // unique area names from loaded data
  rawAreaWiseData: any[] = [];   // full unfiltered flat rows
  rawAreaWiseSummaryData: any[] = []; // full unfiltered flat rows for summary

  // Product search dropdown
  productSearchTerm = '';
  productDropdownItems: ProductDropdownItem[] = [];
  showProductDropdown = false;
  private productSearchTimer: any;
  
  // Summary card values
  grossSales = 0;
  netSales = 0;
  totalTransactions = 0;
  taxCollected = 0;

  // Sales Profit Analysis totals
  totalQuantity = 0;
  totalCostValue = 0;
  totalSaleValue = 0;
  totalProfit = 0;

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
  gridApi: any;
  rowData: any[] = [];
  allData: any[] = [];
  columnDefs: ColDef[] = [];

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  get totalFilteredCount(): number {
    return this.allData.length;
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
      this.applyPagination();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyPagination();
  }

  private applyPagination(): void {
    const startIndex = (this.currentPage - 1) * this.pageSize;
    this.rowData = this.allData.slice(startIndex, startIndex + this.pageSize);
  }

  constructor(
    private reportsService: ReportsService,
    private masterService: MasterService,
    private exportService: ExportService,
    private http: HttpClient,
    private elementRef: ElementRef
  ) { }

  ngOnInit(): void {
    // Set default dates (today)
    const today = new Date();
    this.toDate = today.toISOString().split('T')[0];
    this.fromDate = today.toISOString().split('T')[0];
    this.setColumnDefs();
    this.loadBranches();
    this.loadCustomers();
  }

  loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        if (this.branches.length > 0 && !this.selectedBranchId) {
          this.selectedBranchId = this.branches[0].id;
          this.loadItemsByBranch();
        }
      },
      error: (err) => console.error('Error loading branches:', err)
    });
  }

  loadItemsByBranch(search?: string): void {
    if (!this.selectedBranchId) return;
    this.masterService.getItemsByBranch(this.selectedBranchId, 1, 100, search).subscribe({
      next: (response: any) => {
        this.items = response.data || [];
        this.productDropdownItems = this.flattenItemsForDropdown(this.items);
      },
      error: (err) => console.error('Error loading items by branch:', err)
    });
  }

  private flattenItemsForDropdown(items: ItemDto[]): ProductDropdownItem[] {
    const result: ProductDropdownItem[] = [];
    for (const item of items) {
      if (item.hasVariants && Number(item.variantType) === VariantType.Feature && item.variants?.length) {
        for (const variant of item.variants) {
          result.push({ itemId: item.id, variantId: variant.id, itemName: item.itemName, variantName: variant.name });
        }
      } else {
        result.push({ itemId: item.id, itemName: item.itemName });
      }
    }
    return result;
  }

  loadCustomers(): void {
    this.masterService.getCustomers().subscribe({
      next: (response) => {
        this.customers = response || [];
      },
      error: (err) => console.error('Error loading customers:', err)
    });
  }

  onProductSearch(term: string): void {
    this.productSearchTerm = term;
    this.selectedItemId = undefined;
    this.selectedVariantId = undefined;
    this.showProductDropdown = true;
    clearTimeout(this.productSearchTimer);
    this.productSearchTimer = setTimeout(() => {
      if (term.trim()) {
        this.masterService.getItemsByBranch(this.selectedBranchId!, 1, 100, term).subscribe({
          next: (response: any) => {
            this.productDropdownItems = this.flattenItemsForDropdown(response.data || []);
          },
          error: () => this.productDropdownItems = []
        });
      } else {
        this.productDropdownItems = this.flattenItemsForDropdown(this.items);
      }
    }, 300);
  }

  selectProduct(dropdownItem: ProductDropdownItem): void {
    this.selectedItemId = dropdownItem.itemId;
    this.selectedVariantId = dropdownItem.variantId;
    this.productSearchTerm = dropdownItem.variantName
      ? `${dropdownItem.itemName} (${dropdownItem.variantName})`
      : dropdownItem.itemName;
    this.showProductDropdown = false;
  }

  clearProduct(): void {
    this.selectedItemId = undefined;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    this.productDropdownItems = this.flattenItemsForDropdown(this.items);
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: Event): void {
    if (!this.elementRef.nativeElement.querySelector('.product-search-wrapper')?.contains(event.target)) {
      this.showProductDropdown = false;
    }
  }

  getReportTitle(): string {
    switch (this.selectedReportType) {
      case 'dayBook': return 'Day Book';
      case 'salesByItems': return 'Sales Item Wise Profit';
      case 'salesByCategory': return 'Sales by Category';
      case 'invoiceWiseProfit': return 'Invoice Wise Profit';
      case 'salesProfitAnalysis': return 'Sales Profit Analysis';
      case 'areaWise': return 'Area Wise Details';
      case 'areaWiseSummary': return 'Area Wise Summary';
      case 'salesItemSummary': return 'Sales Item Summary';
      case 'salesReturnDetail': return 'Sales Return Details';
      default: return 'Sales Report';
    }
  }

  onBranchChange(branchId: number): void {
    this.selectedItemId = undefined;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    this.items = [];
    this.productDropdownItems = [];
    if (branchId) {
      this.loadItemsByBranch();
    }
  }

  setColumnDefs(): void {
    switch (this.selectedReportType) {
      case 'dayBook':
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Type', field: 'invoiceType', width: 100 },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 120 },
          { headerName: 'MOP', field: 'mop', width: 100 },
          { headerName: 'Party', field: 'party', width: 150 },
          { headerName: 'GSTIN', field: 'gstin', width: 150 },
          { headerName: 'Tax Type', field: 'taxType', width: 100 },
          { headerName: 'Contact No', field: 'contactNo', width: 120 },
          { headerName: 'Gross Amount', field: 'grossAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Discount', field: 'discount', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Taxable Amount', field: 'taxableAmount', width: 140, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Exempted', field: 'exempted', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Tax Amount', field: 'taxAmount', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Round Off', field: 'roundOff', width: 100, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Cash Discount', field: 'cashDiscount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Cash Amount', field: 'cashAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Card Amount', field: 'cardAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'UPI Amount', field: 'upiAmount', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Credit Amount', field: 'creditAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Bill Amount', field: 'billAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` }
        ];
        break;
      case 'salesByItems':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Item Code', field: 'itemCode', width: 150 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 200, valueGetter: (params: any) => {
            const name = params.data?.itemName || '';
            const variant = params.data?.variantName;
            return variant ? `${name} (${variant})` : name;
          } },
          { headerName: 'Quantity', field: 'quantity', width: 120 },
          { headerName: 'Cost Value', field: 'costValue', width: 150, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Sale Value', field: 'saleValue', width: 150, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Profit', field: 'profit', width: 150, cellRenderer: (p: any) => `<span style="color:${p.value >= 0 ? '#1DB954' : '#FF0000'}">₹${p.value?.toLocaleString() || 0}</span>` },
          { headerName: 'Profit %', field: 'profitMargin', width: 120, cellRenderer: (p: any) => `${p.value?.toFixed(2) || 0}%` }
        ];
        break;
      case 'salesByCategory':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Category Code', field: 'categoryCode', width: 155 },
          { headerName: 'Category', field: 'subCategory', flex: 1, minWidth: 180 },
          { headerName: 'Quantity', field: 'quantity', width: 120 },
          { headerName: 'Cost Value', field: 'costValue', width: 150, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Sale Value', field: 'saleValue', width: 150, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Profit', field: 'profit', width: 150, cellRenderer: (p: any) => `<span style="color:${p.value >= 0 ? '#1DB954' : '#FF0000'}">₹${p.value?.toLocaleString() || 0}</span>` },
          { headerName: 'Profit %', field: 'profitMargin', width: 120, cellRenderer: (p: any) => `${p.value?.toFixed(2) || 0}%` }
        ];
        break;
      case 'invoiceWiseProfit':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Type', field: 'invoiceType', width: 100 },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 120 },
          { headerName: 'Customer', field: 'customer', flex: 1, minWidth: 150 },
          { headerName: 'Gross Amount', field: 'grossAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Discount', field: 'discount', width: 100, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Taxable Amount', field: 'taxableAmount', width: 130, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Tax Amount', field: 'taxAmount', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Round Off', field: 'roundOff', width: 100, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Cash Discount', field: 'cashDiscount', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Bill Amount', field: 'billAmount', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Cost Value', field: 'costValue', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Sale Value', field: 'saleValue', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Profit', field: 'billProfit', width: 120, cellRenderer: (p: any) => `<span style="color:${p.value >= 0 ? '#1DB954' : '#FF0000'}">₹${p.value?.toLocaleString() || 0}</span>` }
        ];
        break;
      case 'salesProfitAnalysis':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Type', field: 'invoiceType', width: 100 },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 120 },
          { headerName: 'Item Code', field: 'itemCode', width: 100 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 150, valueGetter: (params: any) => {
            const name = params.data?.itemName || '';
            const variant = params.data?.variantName;
            return variant ? `${name} (${variant})` : name;
          } },
          { headerName: 'Qty', field: 'quantity', width: 80 },
          { headerName: 'Price', field: 'price', width: 100, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Taxable', field: 'taxable', width: 100, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Tax Amount', field: 'taxAmount', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Net Amount', field: 'netAmount', width: 120, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Cost Value', field: 'costValue', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Sale Value', field: 'saleValue', width: 110, cellRenderer: (p: any) => `₹${p.value?.toLocaleString() || 0}` },
          { headerName: 'Profit', field: 'profit', width: 110, cellRenderer: (p: any) => `<span style="color:${p.value >= 0 ? '#1DB954' : '#FF0000'}">₹${p.value?.toLocaleString() || 0}</span>` }
        ];
        break;

      case 'areaWise':
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 60 },
          { headerName: 'Area', field: 'area', width: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Customer', field: 'customerName', flex: 1, minWidth: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Mobile', field: 'mobileNumber', width: 140, valueFormatter: (p: any) => p.value || '-' },
          { headerName: 'Invoice No(s)', field: 'invoiceNo', width: 180, valueFormatter: (p: any) => p.value || '-' },
          { headerName: 'Qty', field: 'totalQty', width: 90 },
          { headerName: 'Amount', field: 'totalAmount', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${(p.value || 0).toLocaleString('en-IN')}</span>` }
        ];
        break;

      case 'areaWiseSummary':
        this.columnDefs = [
          { headerName: 'No', field: 'no', width: 60 },
          { headerName: 'Area', field: 'area', width: 150, valueFormatter: (p: any) => p.value || 'N/A' },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 160 },
          { headerName: 'HSN Code', field: 'hsnCode', width: 130, valueFormatter: (p: any) => p.value || '-' },
          { headerName: 'Variant', field: 'variantName', width: 120, valueFormatter: (p: any) => p.value || '-' },
          { headerName: 'Qty', field: 'qty', width: 90 }
        ];
        break;

      case 'salesItemSummary':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Item Code', field: 'itemCode', width: 130 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 160,
            valueGetter: (p: any) => p.data?.variantName ? `${p.data.itemName} (${p.data.variantName})` : p.data?.itemName || '' },
          { headerName: 'Category', field: 'category', width: 130 },
          { headerName: 'Manufacturer', field: 'manufacturer', width: 140 },
          { headerName: 'Price', field: 'price', width: 110, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Quantity', field: 'quantity', width: 110 },
          { headerName: 'Total Amount', field: 'totalAmount', width: 140, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${(p.value || 0).toLocaleString('en-IN')}</span>` }
        ];
        break;

      case 'salesReturnDetail':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Return No', field: 'invoiceNo', width: 130, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:500;">${p.value || ''}</span>` },
          { headerName: 'Customer', field: 'customer', flex: 1, minWidth: 140 },
          { headerName: 'MOP', field: 'mop', width: 100 },
          { headerName: 'Product Code', field: 'productCode', width: 120 },
          { headerName: 'Product Name', field: 'productName', width: 160,
            valueGetter: (p: any) => p.data?.variantName ? `${p.data.productName} (${p.data.variantName})` : p.data?.productName || '' },
          { headerName: 'Qty', field: 'quantity', width: 80 },
          { headerName: 'Price', field: 'price', width: 100, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'GST %', field: 'gstPercent', width: 90 },
          { headerName: 'Taxable', field: 'taxable', width: 110, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Tax', field: 'tax', width: 100, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Net Amount', field: 'netAmount', width: 130, cellRenderer: (p: any) => `<span style="color:#2563EB;font-weight:600;">₹${(p.value || 0).toLocaleString('en-IN')}</span>` },
          { headerName: 'Gross Amount', field: 'grossAmount', width: 130, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Discount', field: 'discount', width: 100, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` },
          { headerName: 'Bill Amount', field: 'billAmount', width: 120, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN')}` }
        ];
        break;
    }

    // Auto-set headerTooltip so truncated headers show full name on hover
    this.columnDefs = this.columnDefs.map(col => ({
      ...col,
      headerTooltip: col.headerTooltip || col.headerName
    }));
  }

  formatDate(dateString: string): string {
    if (!dateString) return '';
    const date = new Date(dateString);
    return date.toLocaleDateString('en-IN');
  }

  applyFilter(): void {
    if (!this.fromDate || !this.toDate) {
      return;
    }

    const fromDateISO = new Date(this.fromDate).toISOString();
    const toDateISO = new Date(this.toDate).toISOString();

    this.setColumnDefs();

    switch (this.selectedReportType) {
      case 'dayBook':
        this.loadDayBook(fromDateISO, toDateISO);
        break;
      case 'salesByItems':
        this.loadSalesByItems(fromDateISO, toDateISO);
        break;
      case 'salesByCategory':
        this.loadSalesByCategory(fromDateISO, toDateISO);
        break;
      case 'invoiceWiseProfit':
        this.loadInvoiceWiseProfit(fromDateISO, toDateISO);
        break;
      case 'salesProfitAnalysis':
        this.loadSalesProfitAnalysis(fromDateISO, toDateISO);
        break;
      case 'areaWise':
        this.loadAreaWise(fromDateISO, toDateISO);
        break;
      case 'areaWiseSummary':
        this.loadAreaWiseSummary(fromDateISO, toDateISO);
        break;
      case 'salesItemSummary':
        this.loadSalesItemSummary(fromDateISO, toDateISO);
        break;
      case 'salesReturnDetail':
        this.loadSalesReturnDetail(fromDateISO, toDateISO);
        break;
    }
  }

  loadDayBook(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate, branchId: this.selectedBranchId };
    if (this.selectedCustomerId) { params.customerId = this.selectedCustomerId; }
    this.reportsService.getDayBook(params).subscribe({
      next: (response: DayBookResponse) => {
        const filtered = this.selectedInvoiceType
          ? response.transactions.filter(t => t.invoiceType === this.selectedInvoiceType)
          : response.transactions;
        this.allData = filtered;
        this.currentPage = 1;
        this.applyPagination();
        this.grossSales = response.summary.totalGrossAmount;
        this.netSales = response.summary.totalBillAmount;
        this.totalTransactions = response.summary.totalTransactions;
        this.taxCollected = response.summary.totalTaxAmount;
      },
      error: (err) => console.error('Error loading Day Book:', err)
    });
  }

  loadSalesByItems(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate, branchId: this.selectedBranchId };
    this.reportsService.getSalesByItems(params).subscribe({
      next: (response: SalesByItemsResponse) => {
        this.allData = response.items;
        this.currentPage = 1;
        this.applyPagination();
        this.totalQuantity = response.total.totalQuantity;
        this.totalCostValue = response.total.totalCostValue;
        this.totalSaleValue = response.total.totalSaleValue;
        this.totalProfit = response.total.totalProfit;
      },
      error: (err) => console.error('Error loading Sales By Items:', err)
    });
  }

  loadSalesByCategory(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate, branchId: this.selectedBranchId };
    this.reportsService.getSalesCategoryWiseProfit(params).subscribe({
      next: (response: SalesCategoryWiseProfitResponse) => {
        this.allData = response.categories;
        this.currentPage = 1;
        this.applyPagination();
        this.totalQuantity = response.total.totalQuantity;
        this.totalCostValue = response.total.totalCostValue;
        this.totalSaleValue = response.total.totalSaleValue;
        this.totalProfit = response.total.totalProfit;
      },
      error: (err) => console.error('Error loading Sales By Category:', err)
    });
  }

  loadInvoiceWiseProfit(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate, branchId: this.selectedBranchId };
    if (this.selectedCustomerId) { params.customerId = this.selectedCustomerId; }
    this.reportsService.getInvoiceWiseProfit(params).subscribe({
      next: (response: InvoiceWiseProfitResponse) => {
        this.allData = response.invoices;
        this.currentPage = 1;
        this.applyPagination();
        this.grossSales = response.total.totalGrossAmount;
        this.netSales = response.total.totalBillAmount;
        this.totalCostValue = response.total.totalCostValue;
        this.totalProfit = response.total.totalBillProfit;
      },
      error: (err) => console.error('Error loading Invoice Wise Profit:', err)
    });
  }

  loadSalesProfitAnalysis(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate, branchId: this.selectedBranchId };
    if (this.selectedCustomerId) { params.customerId = this.selectedCustomerId; }
    if (this.selectedItemId) { params.itemId = this.selectedItemId; }
    if (this.selectedVariantId) { params.variantId = this.selectedVariantId; }
    this.reportsService.getSalesProfitAnalysisDetail(params).subscribe({
      next: (response: SalesProfitAnalysisDetailResponse) => {
        this.allData = response.details;
        this.currentPage = 1;
        this.applyPagination();
        this.totalQuantity = response.total.totalQuantity;
        this.totalCostValue = response.total.totalCostValue;
        this.totalSaleValue = response.total.totalSaleValue;
        this.totalProfit = response.total.totalProfit;
      },
      error: (err) => console.error('Error loading Sales Profit Analysis:', err)
    });
  }

  loadAreaWise(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate };
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedAreaInvoiceType) params.saleType = this.selectedAreaInvoiceType;
    this.reportsService.getAreaWise(params).subscribe({
      next: (res: any) => {
        const areas: any[] = res.areas || [];
        // Extract unique area names for the dropdown
        this.areaWiseAreas = [...new Set(areas.map((a: any) => a.areaName).filter(Boolean))].sort((a, b) => a.localeCompare(b));
        // Flatten nested structure into grid rows
        const flat: any[] = [];
        for (const areaGroup of areas) {
          for (const customer of (areaGroup.customers || [])) {
            flat.push({
              area: areaGroup.areaName,
              customerName: customer.customerName,
              mobileNumber: customer.mobileNumber,
              invoiceNo: (customer.items || []).map((i: any) => i.invoiceNo).filter(Boolean).join(', '),
              totalQty: customer.totalQty,
              totalAmount: customer.totalAmount
            });
          }
        }
        this.rawAreaWiseData = flat;
        this.applyAreaWiseFilters();
        this.grossSales = res.grandTotalAmount ?? 0;
        this.netSales = res.grandTotalAmount ?? 0;
        this.totalTransactions = this.allData.length;
      },
      error: (err) => console.error('Error loading Area Wise:', err)
    });
  }

  applyAreaWiseFilters(): void {
    let filtered = [...this.rawAreaWiseData];
    if (this.selectedAreaName.trim()) {
      const term = this.selectedAreaName.trim().toLowerCase();
      filtered = filtered.filter(r => r.area?.toLowerCase().includes(term));
    }
    if (this.selectedAreaCustomer.trim()) {
      const term = this.selectedAreaCustomer.trim().toLowerCase();
      filtered = filtered.filter(r => r.customerName?.toLowerCase().includes(term));
    }
    filtered = filtered.map((r, i) => ({ ...r, no: i + 1 }));
    this.allData = filtered;
    this.totalTransactions = filtered.length;
    this.currentPage = 1;
    this.applyPagination();
  }

  loadAreaWiseSummary(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate };
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedAreaInvoiceType) params.saleType = this.selectedAreaInvoiceType;
    this.reportsService.getAreaWiseSummary(params).subscribe({
      next: (res: any) => {
        const areas: any[] = res.areas || [];
        // Extract unique area names (shared dropdown with areaWise)
        this.areaWiseAreas = [...new Set(areas.map((a: any) => a.areaName).filter(Boolean))].sort((a, b) => a.localeCompare(b));
        // Flatten: one row per item per area
        const flat: any[] = [];
        for (const areaGroup of areas) {
          for (const item of (areaGroup.items || [])) {
            flat.push({
              area: areaGroup.areaName,
              itemName: item.itemName,
              hsnCode: item.hsnCode,
              variantName: item.variantName,
              qty: item.qty
            });
          }
        }
        this.rawAreaWiseSummaryData = flat;
        this.applyAreaWiseSummaryFilters();
        this.totalQuantity = res.grandTotalQty ?? 0;
        this.totalTransactions = this.allData.length;
      },
      error: (err) => console.error('Error loading Area Wise Summary:', err)
    });
  }

  applyAreaWiseSummaryFilters(): void {
    let filtered = [...this.rawAreaWiseSummaryData];
    if (this.selectedAreaName.trim()) {
      const term = this.selectedAreaName.trim().toLowerCase();
      filtered = filtered.filter(r => r.area?.toLowerCase().includes(term));
    }
    filtered = filtered.map((r, i) => ({ ...r, no: i + 1 }));
    this.allData = filtered;
    this.totalTransactions = filtered.length;
    this.currentPage = 1;
    this.applyPagination();
  }

  onAreaFilterChange(): void {
    if (this.selectedReportType === 'areaWise' && this.rawAreaWiseData.length) {
      this.applyAreaWiseFilters();
    } else if (this.selectedReportType === 'areaWiseSummary' && this.rawAreaWiseSummaryData.length) {
      this.applyAreaWiseSummaryFilters();
    }
  }

  loadSalesItemSummary(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate };
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedSalesItemInvoiceType) params.saleType = this.selectedSalesItemInvoiceType;
    this.http.get<any>(`${API_BASE_URL}/Reports/SalesItemSummary`, { params }).subscribe({
      next: (res: any) => {
        this.allData = res.items || [];
        this.currentPage = 1;
        this.applyPagination();
        this.totalQuantity = res.total?.totalQuantity ?? 0;
        this.netSales = res.total?.totalAmount ?? 0;
        this.grossSales = 0;
        this.taxCollected = 0;
        this.totalTransactions = this.allData.length;
      },
      error: (err) => console.error('Error loading Sales Item Summary:', err)
    });
  }

  loadSalesReturnDetail(fromDate: string, toDate: string): void {
    const params: any = { fromDate, toDate };
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedSalesReturnInvoiceType) params.saleType = this.selectedSalesReturnInvoiceType;
    this.http.get<any>(`${API_BASE_URL}/Reports/SalesReturnDetail`, { params }).subscribe({
      next: (res: any) => {
        this.allData = res.rows || [];
        this.currentPage = 1;
        this.applyPagination();
        this.grossSales = res.total?.grossAmount ?? 0;
        this.netSales = res.total?.totalAmount ?? 0;
        this.taxCollected = res.total?.totalTax ?? 0;
        this.totalTransactions = this.allData.length;
      },
      error: (err) => console.error('Error loading Sales Return Detail:', err)
    });
  }

  onGridReady(event: GridReadyEvent) {
    this.gridApi = event.api;
  }

  exportToExcel(): void {
    if (!this.allData || this.allData.length === 0) {
      alert('No data to export');
      return;
    }

    const columns: ExportColumn[] = this.columnDefs
      .filter(col => col.field)
      .map(col => ({
        header: col.headerName || col.field || '',
        field: col.field!,
        formatter: this.getExportFormatter(col.field!)
      }));

    const reportName = this.getReportName();
    this.exportService.exportToExcel(this.allData, {
      fileName: `${reportName}_${this.fromDate}_to_${this.toDate}`,
      sheetName: reportName,
      columns
    });
  }

  private getReportName(): string {
    switch (this.selectedReportType) {
      case 'dayBook': return 'Sales_Day_Book';
      case 'salesByItems': return 'Sales_By_Items';
      case 'salesByCategory': return 'Sales_By_Category';
      case 'invoiceWiseProfit': return 'Invoice_Wise_Profit';
      case 'salesProfitAnalysis': return 'Sales_Profit_Analysis';
      case 'areaWise': return 'Area_Wise_Details';
      case 'areaWiseSummary': return 'Area_Wise_Summary';
      case 'salesItemSummary': return 'Sales_Item_Summary';
      case 'salesReturnDetail': return 'Sales_Return_Details';
      default: return 'Sales_Report';
    }
  }

  private getExportFormatter(field: string): ((value: any, row: any) => string | number) | undefined {
    const currencyFields = ['grossAmount', 'discount', 'taxableAmount', 'exempted', 'taxAmount', 'roundOff',
      'cashDiscount', 'cashAmount', 'cardAmount', 'upiAmount', 'creditAmount', 'billAmount',
      'costValue', 'saleValue', 'profit', 'billProfit', 'price', 'taxable', 'netAmount'];
    const dateFields = ['invoiceDate'];
    const percentFields = ['profitMargin'];

    if (currencyFields.includes(field)) {
      return (value) => this.exportService.formatCurrency(value);
    }
    if (dateFields.includes(field)) {
      return (value) => this.exportService.formatDate(value);
    }
    if (percentFields.includes(field)) {
      return (value) => value != null ? `${value.toFixed(2)}%` : '0%';
    }
    return undefined;
  }
}
