import { Component, OnInit, HostListener, ElementRef, inject } from '@angular/core';
import { ColDef } from 'ag-grid-community';
import { MasterService, VendorDto, CategoryDto, ItemDto, ManufacturerDto, VariantType } from '../../../master/services/master.service';
import { PurchaseReportService } from '../../services/purchase-report.service';
import { ExportService, ExportColumn } from '../../../shared/services/export.service';

export type ReportType = 'dayBook' | 'itemDetails' | 'categoryDetails' | 'manufacturerDetails' | 'purchaseReturnDetail';

export interface ProductDropdownItem {
  itemId: number;
  variantId?: number;
  itemName: string;
  variantName?: string;
}

export interface BranchDto {
  id: number;
  branchName: string;
}

@Component({
  selector: 'app-purchase-reports',
  standalone: false,
  templateUrl: './purchase-reports.component.html',
  styleUrl: './purchase-reports.component.scss'
})
export class PurchaseReportsComponent implements OnInit {
  private readonly elementRef = inject(ElementRef);

  // Report type selection
  selectedReportType: ReportType = 'dayBook';

  // Filter fields
  fromDate: string = '';
  toDate: string = '';
  branchId: number | null = null;
  vendorId: number | null = null;
  itemId: number | null = null;
  selectedVariantId?: number;
  categoryId: number | null = null;
  manufacturerId: number | null = null;

  // Product search dropdown
  productSearchTerm = '';
  productDropdownItems: ProductDropdownItem[] = [];
  showProductDropdown = false;
  private productSearchTimer: any;

  // Dropdown data
  branches: BranchDto[] = [];
  vendors: VendorDto[] = [];
  categories: CategoryDto[] = [];
  items: ItemDto[] = [];
  manufacturers: ManufacturerDto[] = [];

  constructor(
    private readonly masterService: MasterService,
    private readonly purchaseReportService: PurchaseReportService,
    private readonly exportService: ExportService
  ) { }

  ngOnInit(): void {
    const today = new Date().toISOString().split('T')[0];
    this.fromDate = today;
    this.toDate = today;
    this.loadDropdownData();
    this.setColumnDefs();
  }

  loadDropdownData(): void {
    this.masterService.getBranches().subscribe({
      next: (data) => {
        this.branches = data.branches || data;
        if (this.branches.length > 0 && this.branchId === null) {
          this.branchId = this.branches[0].id;
          this.loadItemsByBranch();
        }
      },
      error: (err) => console.error('Error loading branches', err)
    });

    this.masterService.getVendors().subscribe({
      next: (data) => this.vendors = data,
      error: (err) => console.error('Error loading vendors', err)
    });

    this.masterService.getCategories().subscribe({
      next: (data) => this.categories = data,
      error: (err) => console.error('Error loading categories', err)
    });

    this.masterService.getManufacturers().subscribe({
      next: (data) => this.manufacturers = data,
      error: (err) => console.error('Error loading manufacturers', err)
    });
  }

  loadItemsByBranch(search?: string): void {
    if (!this.branchId) return;
    this.masterService.getItemsByBranch(this.branchId, 1, 100, search).subscribe({
      next: (response: any) => {
        this.items = response.data || [];
        this.productDropdownItems = this.flattenItemsForDropdown(this.items);
      },
      error: (err) => console.error('Error loading items by branch', err)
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

  onBranchChange(): void {
    this.itemId = null;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    this.items = [];
    this.productDropdownItems = [];
    this.loadItemsByBranch();
  }

  onProductSearch(term: string): void {
    this.productSearchTerm = term;
    this.itemId = null;
    this.selectedVariantId = undefined;
    this.showProductDropdown = true;
    clearTimeout(this.productSearchTimer);
    this.productSearchTimer = setTimeout(() => {
      if (term.trim()) {
        this.masterService.getItemsByBranch(this.branchId!, 1, 100, term).subscribe({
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
    this.itemId = dropdownItem.itemId;
    this.selectedVariantId = dropdownItem.variantId;
    this.productSearchTerm = dropdownItem.variantName
      ? `${dropdownItem.itemName} (${dropdownItem.variantName})`
      : dropdownItem.itemName;
    this.showProductDropdown = false;
  }

  clearProduct(): void {
    this.itemId = null;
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

  // Helper methods to check which fields to show
  get showVendorField(): boolean {
    return this.selectedReportType === 'dayBook' || this.selectedReportType === 'itemDetails';
  }

  get showItemField(): boolean {
    return this.selectedReportType === 'itemDetails';
  }

  get showCategoryField(): boolean {
    return this.selectedReportType === 'categoryDetails';
  }

  get showManufacturerField(): boolean {
    return this.selectedReportType === 'manufacturerDetails';
  }

  getReportTitle(): string {
    switch (this.selectedReportType) {
      case 'dayBook': return 'Purchase Day Book';
      case 'itemDetails': return 'Purchase Item Details';
      case 'categoryDetails': return 'Purchase Category Details';
      case 'manufacturerDetails': return 'Purchase Manufacturer Details';
      case 'purchaseReturnDetail': return 'Purchase Return Details';
      default: return 'Purchase Report';
    }
  }

  onReportTypeChange(): void {
    // Reset specific filters when report type changes
    this.vendorId = null;
    this.itemId = null;
    this.selectedVariantId = undefined;
    this.productSearchTerm = '';
    this.categoryId = null;
    this.manufacturerId = null;
    // Update column definitions based on report type
    this.setColumnDefs();
    // Clear existing data
    this.rowData = [];
    this.allData = [];
    this.summary = null;
  }

  // Loading state
  isLoading: boolean = false;

  // Summary data for cards (using any to allow flexible property access in template)
  summary: any = null;

  // Apply filters and fetch report
  applyFilters(): void {
    if (!this.fromDate || !this.toDate) {
      alert('Please select From Date and To Date');
      return;
    }

    this.isLoading = true;

    switch (this.selectedReportType) {
      case 'dayBook':
        this.fetchDayBook();
        break;
      case 'itemDetails':
        this.fetchItemDetails();
        break;
      case 'categoryDetails':
        this.fetchCategoryDetails();
        break;
      case 'manufacturerDetails':
        this.fetchManufacturerDetails();
        break;
      case 'purchaseReturnDetail':
        this.fetchPurchaseReturnDetail();
        break;
    }
  }

  private fetchDayBook(): void {
    this.purchaseReportService.getDayBook({
      fromDate: this.fromDate,
      toDate: this.toDate,
      branchId: this.branchId ?? undefined,
      vendorId: this.vendorId ?? undefined
    }).subscribe({
      next: (response) => {
        this.allData = response.items;
        this.currentPage = 1;
        this.applyPagination();
        this.summary = response.summary;
        this.isLoading = false;
      },
      error: (err) => {
        console.error('Error fetching day book', err);
        this.isLoading = false;
      }
    });
  }

  private fetchItemDetails(): void {
    this.purchaseReportService.getItemDetails({
      fromDate: this.fromDate,
      toDate: this.toDate,
      branchId: this.branchId ?? undefined,
      vendorId: this.vendorId ?? undefined,
      itemId: this.itemId ?? undefined,
      variantId: this.selectedVariantId
    }).subscribe({
      next: (response) => {
        this.allData = response.items;
        this.currentPage = 1;
        this.applyPagination();
        this.summary = response.summary;
        this.isLoading = false;
      },
      error: (err) => {
        console.error('Error fetching item details', err);
        this.isLoading = false;
      }
    });
  }

  private fetchCategoryDetails(): void {
    this.purchaseReportService.getCategoryDetails({
      fromDate: this.fromDate,
      toDate: this.toDate,
      branchId: this.branchId ?? undefined,
      categoryId: this.categoryId ?? undefined
    }).subscribe({
      next: (response) => {
        this.allData = response.items;
        this.currentPage = 1;
        this.applyPagination();
        this.summary = response.summary;
        this.isLoading = false;
      },
      error: (err) => {
        console.error('Error fetching category details', err);
        this.isLoading = false;
      }
    });
  }

  private fetchPurchaseReturnDetail(): void {
    this.purchaseReportService.getPurchaseReturnDetail(this.fromDate, this.toDate, this.branchId).subscribe({
      next: (res) => {
        this.allData = res.rows;
        this.currentPage = 1;
        this.applyPagination();
        this.summary = {
          totalBillAmount: res.total.billAmount,
          totalTaxAmount: res.total.totalTax,
          totalRecords: res.rows.length
        };
        this.isLoading = false;
      },
      error: (err) => {
        console.error('Error fetching purchase return detail', err);
        this.isLoading = false;
      }
    });
  }

  private fetchManufacturerDetails(): void {
    this.purchaseReportService.getManufacturerDetails({
      fromDate: this.fromDate,
      toDate: this.toDate,
      branchId: this.branchId ?? undefined,
      manufacturerId: this.manufacturerId ?? undefined
    }).subscribe({
      next: (response) => {
        this.allData = response.items;
        this.currentPage = 1;
        this.applyPagination();
        this.summary = response.summary;
        this.isLoading = false;
      },
      error: (err) => {
        console.error('Error fetching manufacturer details', err);
        this.isLoading = false;
      }
    });
  }

  // Set column definitions based on report type
  setColumnDefs(): void {
    switch (this.selectedReportType) {
      case 'dayBook':
        this.columnDefs = this.dayBookColumnDefs;
        break;
      case 'itemDetails':
        this.columnDefs = this.itemDetailsColumnDefs;
        break;
      case 'categoryDetails':
        this.columnDefs = this.categoryDetailsColumnDefs;
        break;
      case 'manufacturerDetails':
        this.columnDefs = this.manufacturerDetailsColumnDefs;
        break;
      case 'purchaseReturnDetail':
        this.columnDefs = this.purchaseReturnDetailColumnDefs;
        break;
    }
  }

  defaultColDef: ColDef = {
    sortable: true,
    resizable: true,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px',
      color: '#333'
    }
  };

  // Grid data - initially empty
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

  // Currency formatter helper — shows ₹0 for null/undefined values
  private currencyRenderer = (p: { value: number }) => `₹${p.value?.toLocaleString() || 0}`;

  // Column definitions for Day Book report
  dayBookColumnDefs: ColDef[] = [
    { headerName: 'No', valueGetter: (p) => p.node ? (this.currentPage - 1) * this.pageSize + p.node.rowIndex! + 1 : '', width: 70 },
    { headerName: 'Date', field: 'invoiceDate', width: 120, valueFormatter: (p) => p.value ? new Date(p.value).toLocaleDateString() : 'N/A' },
    { headerName: 'Invoice Type', field: 'invoiceType', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Invoice No', field: 'invoiceNo', width: 120, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
     { headerName: 'Party', field: 'vendorName', width: 150, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    // { headerName: 'Ref No', field: 'refNo', width: 100, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'MOP', field: 'mop', width: 100, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'GSTIN', field: 'gstin', width: 110, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Tax Type', field: 'taxType', width: 100, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Contact No', field: 'contactNo', width: 140, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Gross Amount', field: 'grossAmount', width: 150, cellRenderer: this.currencyRenderer },
    { headerName: 'Discount', field: 'discount', width: 120, cellRenderer: this.currencyRenderer },
    { headerName: 'Taxable Amount', field: 'taxableAmount', width: 160, cellRenderer: this.currencyRenderer },
    { headerName: 'Tax Amount', field: 'taxAmount', width: 140, cellRenderer: this.currencyRenderer },
    { headerName: 'Bill Amount', field: 'billAmount', width: 150, cellRenderer: this.currencyRenderer, cellStyle: { color: '#2563EB', fontWeight: '600' } }
  ];

  // Column definitions for Item Details report
  itemDetailsColumnDefs: ColDef[] = [
    { headerName: 'No', valueGetter: (p) => p.node ? (this.currentPage - 1) * this.pageSize + p.node.rowIndex! + 1 : '', width: 70 },
    { headerName: 'Date', field: 'invDate', width: 120, valueFormatter: (p) => p.value ? new Date(p.value).toLocaleDateString() : 'N/A' },
    { headerName: 'Invoice No', field: 'invNo', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Vendor Code', field: 'vendorCode', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Vendor Name', field: 'vendorName', flex: 1, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Item Code', field: 'itemCode', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Item Name', field: 'itemName', flex: 1, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Price', field: 'price', width: 120, cellRenderer: this.currencyRenderer },
    { headerName: 'Quantity', field: 'quantity', width: 100 },
    { headerName: 'Total Amount', field: 'totalAmount', width: 140, cellRenderer: this.currencyRenderer, cellStyle: { color: '#2563EB', fontWeight: '600' } }
  ];

  // Column definitions for Category Details report
  categoryDetailsColumnDefs: ColDef[] = [
    { headerName: 'No', valueGetter: (p) => p.node ? (this.currentPage - 1) * this.pageSize + p.node.rowIndex! + 1 : '', width: 70 },
    { headerName: 'Item Code', field: 'itemCode', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Item Name', field: 'itemName', flex: 1, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Category', field: 'category', width: 150, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Manufacturer', field: 'manufacturer', width: 150, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Price', field: 'price', width: 120, cellRenderer: this.currencyRenderer },
    { headerName: 'Quantity', field: 'quantity', width: 100 },
    { headerName: 'Total Amount', field: 'totalAmount', width: 140, cellRenderer: this.currencyRenderer, cellStyle: { color: '#2563EB', fontWeight: '600' } }
  ];

  // Column definitions for Manufacturer Details report
  manufacturerDetailsColumnDefs: ColDef[] = [
    { headerName: 'No', valueGetter: (p) => p.node ? (this.currentPage - 1) * this.pageSize + p.node.rowIndex! + 1 : '', width: 70 },
    { headerName: 'Item Code', field: 'itemCode', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Item Name', field: 'itemName', flex: 1, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Category', field: 'category', width: 150, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Manufacturer', field: 'manufacturer', width: 150, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Price', field: 'price', width: 120, cellRenderer: this.currencyRenderer },
    { headerName: 'Quantity', field: 'quantity', width: 100 },
    { headerName: 'Total Amount', field: 'totalAmount', width: 140, cellRenderer: this.currencyRenderer, cellStyle: { color: '#2563EB', fontWeight: '600' } }
  ];

  // Column definitions for Purchase Return Detail report
  purchaseReturnDetailColumnDefs: ColDef[] = [
    { headerName: 'No', valueGetter: (p) => p.node ? (this.currentPage - 1) * this.pageSize + p.node.rowIndex! + 1 : '', width: 60 },
    { headerName: 'Date', field: 'invoiceDate', width: 110, valueFormatter: (p) => p.value ? new Date(p.value).toLocaleDateString() : 'N/A' },
    { headerName: 'Return No', field: 'invoiceNo', width: 140, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Orig. Invoice', field: 'purchaseInvoiceNo', width: 140, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Vendor', field: 'vendor', flex: 1, minWidth: 130, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'MOP', field: 'mop', width: 100, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Tax Type', field: 'taxType', width: 100, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Product Code', field: 'productCode', width: 120, valueFormatter: (p) => p.value || 'N/A' },
    { headerName: 'Product Name', field: 'productName', flex: 1, minWidth: 140, valueFormatter: (p) => p.value || 'N/A', tooltipValueGetter: (p: any) => p.value },
    { headerName: 'Variant', field: 'variantName', width: 110, valueFormatter: (p) => p.value || '-' },
    { headerName: 'Qty', field: 'quantity', width: 80 },
    { headerName: 'Unit', field: 'unit', width: 80, valueFormatter: (p) => p.value || '-' },
    { headerName: 'Price', field: 'price', width: 110, cellRenderer: this.currencyRenderer },
    { headerName: 'Gross Amt', field: 'grossAmount', width: 120, cellRenderer: this.currencyRenderer },
    { headerName: 'Discount', field: 'discount', width: 110, cellRenderer: this.currencyRenderer },
    { headerName: 'Taxable', field: 'taxable', width: 110, cellRenderer: this.currencyRenderer },
    { headerName: 'Tax', field: 'tax', width: 100, cellRenderer: this.currencyRenderer },
    { headerName: 'Net Amount', field: 'netAmount', width: 130, cellRenderer: this.currencyRenderer, cellStyle: { color: '#2563EB', fontWeight: '600' } }
  ];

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
      sheetName: reportName.replace(/_/g, ' '),
      columns
    });
  }

  private getReportName(): string {
    switch (this.selectedReportType) {
      case 'dayBook': return 'Purchase_Day_Book';
      case 'itemDetails': return 'Purchase_Item_Details';
      case 'categoryDetails': return 'Purchase_Category_Details';
      case 'manufacturerDetails': return 'Purchase_Manufacturer_Details';
      case 'purchaseReturnDetail': return 'Purchase_Return_Detail';
      default: return 'Purchase_Report';
    }
  }

  private getExportFormatter(field: string): ((value: any, row: any) => string | number) | undefined {
    const currencyFields = ['grossAmount', 'discount', 'taxableAmount', 'taxAmount', 'billAmount', 'price', 'totalAmount',
      'amount', 'itemDiscount', 'taxable', 'tax', 'netAmount'];
    const dateFields = ['invoiceDate', 'invDate'];

    if (currencyFields.includes(field)) {
      return (value) => this.exportService.formatCurrency(value);
    }
    if (dateFields.includes(field)) {
      return (value) => this.exportService.formatDate(value);
    }
    return undefined;
  }
}
