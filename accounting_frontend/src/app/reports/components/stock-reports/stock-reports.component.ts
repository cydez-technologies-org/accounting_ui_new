import { Component, OnInit, HostListener, ElementRef } from '@angular/core';
import { ColDef, GridReadyEvent } from 'ag-grid-community';
import {
  ReportsService,
  ClosingStockResponse,
  StockManufacturerResponse,
  StockHistoryResponse,
  StockCategoryResponse
} from '../../services/reports.service';
import { MasterService, CategoryDto, ManufacturerDto, ItemDto, VariantType } from '../../../master/services/master.service';
import { ExportService, ExportColumn } from '../../../shared/services/export.service';

export interface ProductDropdownItem {
  itemId: number;
  variantId?: number;
  itemName: string;
  variantName?: string;
}

@Component({
  selector: 'app-stock-reports',
  standalone: false,
  templateUrl: './stock-reports.component.html',
  styleUrl: './stock-reports.component.scss'
})
export class StockReportsComponent implements OnInit {
  selectedReportType = 'closingStock';
  toDate = '';
  fromDate = '';
  selectedBranchId?: number;
  selectedCategoryId?: number;
  selectedManufacturerId?: number;
  selectedProductId?: number;
  selectedVariantId?: number;
  includeZeroStock = true;

  branches: any[] = [];
  categories: CategoryDto[] = [];
  manufacturers: ManufacturerDto[] = [];
  items: ItemDto[] = [];
  filteredItems: ItemDto[] = [];

  // Product search dropdown
  productSearchTerm = '';
  productDropdownItems: ProductDropdownItem[] = [];
  showProductDropdown = false;
  private productSearchTimer: any;

  // Summary card values
  totalItems = 0;
  totalQuantity = 0;
  totalStockValue = 0;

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

  constructor(
    private reportsService: ReportsService,
    private masterService: MasterService,
    private exportService: ExportService,
    private elementRef: ElementRef
  ) {}

  ngOnInit(): void {
    const today = new Date();
    this.toDate = today.toISOString().split('T')[0];
    this.fromDate = today.toISOString().split('T')[0];
    this.setColumnDefs();
    this.loadBranches();
    this.loadCategories();
    this.loadManufacturers();
  }

  // ===================== LOADERS =====================

  loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        if (this.branches.length > 0) {
          this.selectedBranchId = this.branches[0].id;
          this.loadItemsByBranch();
        }
      },
      error: (err) => console.error('Error loading branches:', err)
    });
  }

  loadCategories(): void {
    this.masterService.getCategories().subscribe({
      next: (response) => {
        this.categories = response || [];
      },
      error: (err) => console.error('Error loading categories:', err)
    });
  }

  loadManufacturers(): void {
    this.masterService.getManufacturers().subscribe({
      next: (response) => {
        this.manufacturers = response || [];
      },
      error: (err) => console.error('Error loading manufacturers:', err)
    });
  }

  loadItemsByBranch(search?: string): void {
    if (!this.selectedBranchId) return;
    this.masterService.getItemsByBranch(this.selectedBranchId, 1, 100, search).subscribe({
      next: (response: any) => {
        this.items = response.data || [];
        this.filteredItems = [...this.items];
        this.productDropdownItems = this.flattenItemsForDropdown(this.items);
      },
      error: (err) => console.error('Error loading items:', err)
    });
  }

  private flattenItemsForDropdown(items: ItemDto[]): ProductDropdownItem[] {
    const result: ProductDropdownItem[] = [];
    for (const item of items) {
      if (item.hasVariants && Number(item.variantType) === VariantType.Feature && item.variants?.length) {
        for (const variant of item.variants) {
          result.push({
            itemId: item.id,
            variantId: variant.id,
            itemName: item.itemName,
            variantName: variant.name
          });
        }
      } else {
        result.push({ itemId: item.id, itemName: item.itemName });
      }
    }
    return result;
  }

  onCategoryChange(): void {
    this.selectedProductId = undefined;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    if (this.selectedCategoryId) {
      this.filteredItems = this.items.filter(item => item.categoryId === this.selectedCategoryId);
    } else {
      this.filteredItems = [...this.items];
    }
    this.productDropdownItems = this.flattenItemsForDropdown(this.filteredItems);
  }

  onBranchChange(): void {
    this.selectedProductId = undefined;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    this.items = [];
    this.filteredItems = [];
    this.productDropdownItems = [];
    this.loadItemsByBranch();
  }

  onProductSearch(term: string): void {
    this.productSearchTerm = term;
    this.selectedProductId = undefined;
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
        this.productDropdownItems = this.flattenItemsForDropdown(this.filteredItems);
      }
    }, 300);
  }

  selectProduct(dropdownItem: ProductDropdownItem): void {
    this.selectedProductId = dropdownItem.itemId;
    this.selectedVariantId = dropdownItem.variantId;
    this.productSearchTerm = dropdownItem.variantName
      ? `${dropdownItem.itemName} (${dropdownItem.variantName})`
      : dropdownItem.itemName;
    this.showProductDropdown = false;
  }

  clearProduct(): void {
    this.selectedProductId = undefined;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    this.productDropdownItems = this.flattenItemsForDropdown(this.filteredItems);
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: Event): void {
    if (!this.elementRef.nativeElement.querySelector('.product-search-wrapper')?.contains(event.target)) {
      this.showProductDropdown = false;
    }
  }

  // ===================== REPORT TYPE CHANGE =====================

  onReportTypeChange(): void {
    this.rowData = [];
    this.allData = [];
    this.resetSummary();
    this.setColumnDefs();
    this.selectedProductId = undefined;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
  }

  // ===================== APPLY FILTER =====================

  applyFilter(): void {
    switch (this.selectedReportType) {
      case 'closingStock':
        this.loadClosingStock();
        break;
      case 'stockManufacturer':
        this.loadStockManufacturer();
        break;
      case 'stockHistory':
        this.loadStockHistory();
        break;
      case 'stockCategory':
        this.loadStockCategory();
        break;
      case 'negativeStock':
        this.loadNegativeStock();
        break;
    }
  }

  // ===================== API CALLS =====================

  private loadClosingStock(): void {
    const params: any = {};
    if (this.toDate) params.toDate = this.toDate;
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedCategoryId) params.categoryId = this.selectedCategoryId;
    if (this.selectedManufacturerId) params.manufacturerId = this.selectedManufacturerId;
    if (this.selectedProductId) params.productId = this.selectedProductId;
    params.includeZeroStock = this.includeZeroStock;

    this.reportsService.getClosingStock(params).subscribe({
      next: (response: ClosingStockResponse) => {
        this.allData = response.details || [];
        this.totalItems = this.allData.length;
        this.totalQuantity = response.total?.totalQuantity || 0;
        this.totalStockValue = response.total?.totalStockValue || 0;
        this.currentPage = 1;
        this.applyPagination();
      },
      error: (err) => console.error('Error loading closing stock:', err)
    });
  }

  private loadStockManufacturer(): void {
    const params: any = {};
    if (this.toDate) params.toDate = this.toDate;
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedManufacturerId) params.manufacturerId = this.selectedManufacturerId;
    params.includeZeroStock = this.includeZeroStock;

    this.reportsService.getStockManufacturer(params).subscribe({
      next: (response: StockManufacturerResponse) => {
        this.allData = response.details || [];
        this.totalItems = this.allData.length;
        this.totalQuantity = response.total?.totalQuantity || 0;
        this.totalStockValue = response.total?.totalStockValue || 0;
        this.currentPage = 1;
        this.applyPagination();
      },
      error: (err) => console.error('Error loading stock manufacturer:', err)
    });
  }

  private loadStockHistory(): void {
    if (!this.selectedProductId) {
      alert('Please select a product for Stock History report.');
      return;
    }

    const params: any = { productId: this.selectedProductId };
    if (this.selectedVariantId) params.variantId = this.selectedVariantId;
    if (this.fromDate) params.fromDate = this.fromDate;
    if (this.toDate) params.toDate = this.toDate;
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;

    this.reportsService.getStockHistory(params).subscribe({
      next: (response: StockHistoryResponse) => {
        this.allData = response.details || [];
        this.totalItems = this.allData.length;
        this.totalQuantity = response.total?.totalQuantityIn || 0;
        this.totalStockValue = response.total?.totalQuantityOut || 0;
        this.currentPage = 1;
        this.applyPagination();
      },
      error: (err) => console.error('Error loading stock history:', err)
    });
  }

  private loadStockCategory(): void {
    const params: any = {};
    if (this.toDate) params.toDate = this.toDate;
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedCategoryId) params.categoryId = this.selectedCategoryId;
    params.includeZeroStock = this.includeZeroStock;

    this.reportsService.getStockCategory(params).subscribe({
      next: (response: StockCategoryResponse) => {
        this.allData = response.details || [];
        this.totalItems = this.allData.length;
        this.totalQuantity = response.total?.totalQuantity || 0;
        this.totalStockValue = response.total?.totalStockValue || 0;
        this.currentPage = 1;
        this.applyPagination();
      },
      error: (err) => console.error('Error loading stock category:', err)
    });
  }

  private loadNegativeStock(): void {
    const params: any = {};
    if (this.selectedBranchId) params.branchId = this.selectedBranchId;
    if (this.selectedCategoryId) params.categoryId = this.selectedCategoryId;

    this.reportsService.getNegativeStock(params).subscribe({
      next: (response: any) => {
        this.allData = response.details || response.data || response || [];
        this.totalItems = this.allData.length;
        this.totalQuantity = response.total?.totalQuantity ?? 0;
        this.totalStockValue = response.total?.totalStockValue ?? 0;
        this.currentPage = 1;
        this.applyPagination();
      },
      error: (err) => console.error('Error loading negative stock:', err)
    });
  }

  // ===================== COLUMN DEFINITIONS =====================

  setColumnDefs(): void {
    switch (this.selectedReportType) {
      case 'closingStock':
        this.columnDefs = [
          { headerName: 'Sl No', field: 'slNo', width: 80 },
          { headerName: 'Item Code', field: 'itemCode', width: 120 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 200 },
          { headerName: 'Unit', field: 'unit', width: 80 },
          { headerName: 'MRP', field: 'mrp', width: 100, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` },
          { headerName: 'Quantity', field: 'quantity', width: 100 },
          { headerName: 'P.Rate', field: 'pRate', width: 120, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` },
          { headerName: 'Stock Value', field: 'stockValue', width: 140, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` }
        ];
        break;

      case 'stockManufacturer':
        this.columnDefs = [
          { headerName: 'Sl No', field: 'slNo', width: 80 },
          { headerName: 'Item Code', field: 'itemCode', width: 120 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 200 },
          { headerName: 'Quantity', field: 'quantity', width: 100 },
          { headerName: 'Unit', field: 'unit', width: 80 },
          { headerName: 'P.Rate', field: 'pRate', width: 120, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` },
          { headerName: 'Stock Value', field: 'stockValue', width: 140, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` }
        ];
        break;

      case 'stockHistory':
        this.columnDefs = [
          { headerName: 'No', valueGetter: 'node.rowIndex + 1', width: 70 },
          { headerName: 'Invoice Date', field: 'invoiceDate', width: 130, valueFormatter: (p: any) => this.formatDate(p.value) },
          { headerName: 'Invoice Type', field: 'invoiceType', width: 120 },
          { headerName: 'Invoice No', field: 'invoiceNo', width: 130 },
          { headerName: 'Party', field: 'party', flex: 1, minWidth: 180 },
          { headerName: 'Qty In', field: 'quantityIn', width: 100, cellStyle: { color: '#1DB954', fontWeight: '500' } },
          { headerName: 'Qty Out', field: 'quantityOut', width: 100, cellStyle: { color: '#FF0000', fontWeight: '500' } }
        ];
        break;

      case 'stockCategory':
        this.columnDefs = [
          { headerName: 'Sl No', field: 'slNo', width: 80 },
          { headerName: 'Item Code', field: 'itemCode', width: 120 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 200 },
          { headerName: 'Quantity', field: 'quantity', width: 100 },
          { headerName: 'Unit', field: 'unit', width: 80 },
          { headerName: 'P.Rate', field: 'pRate', width: 120, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` },
          { headerName: 'Stock Value', field: 'stockValue', width: 140, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` }
        ];
        break;

      case 'negativeStock':
        this.columnDefs = [
          { headerName: 'Sl No', field: 'slNo', width: 80 },
          { headerName: 'Item Code', field: 'itemCode', width: 120 },
          { headerName: 'Item Name', field: 'itemName', flex: 1, minWidth: 200 },
          { headerName: 'Variant', field: 'variantName', width: 130, valueFormatter: (p: any) => p.value || '-' },
          { headerName: 'Unit', field: 'unit', width: 80 },
          { headerName: 'Quantity', field: 'quantity', width: 110, cellRenderer: (p: any) => `<span style="color:#EF4444;font-weight:600;">${p.value ?? 0}</span>` },
          { headerName: 'P.Rate', field: 'pRate', width: 120, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` },
          { headerName: 'Stock Value', field: 'stockValue', width: 140, cellRenderer: (p: any) => `₹${(p.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` }
        ];
        break;
    }
  }

  // ===================== HELPERS =====================

  onGridReady(event: GridReadyEvent): void {
    this.gridApi = event.api;
  }

  private resetSummary(): void {
    this.totalItems = 0;
    this.totalQuantity = 0;
    this.totalStockValue = 0;
  }

  private formatDate(dateStr: string): string {
    if (!dateStr) return '';
    const date = new Date(dateStr);
    return date.toLocaleDateString('en-IN', { day: '2-digit', month: '2-digit', year: 'numeric' });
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
      fileName: `${reportName}_${this.toDate}`,
      sheetName: reportName.replace(/_/g, ' '),
      columns
    });
  }

  private getReportName(): string {
    switch (this.selectedReportType) {
      case 'closingStock': return 'Closing_Stock';
      case 'stockManufacturer': return 'Stock_Manufacturer';
      case 'stockHistory': return 'Stock_History';
      case 'stockCategory': return 'Stock_Category';
      case 'negativeStock': return 'Negative_Stock';
      default: return 'Stock_Report';
    }
  }

  private getExportFormatter(field: string): ((value: any, row: any) => string | number) | undefined {
    const currencyFields = ['pRate', 'stockValue', 'saleRate', 'mrp'];
    const dateFields = ['transactionDate'];

    if (currencyFields.includes(field)) {
      return (value) => this.exportService.formatCurrency(value);
    }
    if (dateFields.includes(field)) {
      return (value) => this.exportService.formatDate(value);
    }
    return undefined;
  }
}
