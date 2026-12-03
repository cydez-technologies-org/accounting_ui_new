import { ChangeDetectorRef, Component, OnInit, TemplateRef, ViewChild } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { Router } from '@angular/router';
import { ColDef, GridApi } from 'ag-grid-community';
import { MatDialog } from '@angular/material/dialog';
import { QuotationService } from '../quotation.service';
import { PosService } from '../../../../services/pos.service';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';

@Component({
  selector: 'app-quotation-list',
  standalone: false,
  templateUrl: './quotation-list.component.html',
  styleUrl: './quotation-list.component.scss'
})
export class QuotationListComponent implements OnInit {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;
  private gridApi!: GridApi;

  isLoading = false;
  listError = '';
  searchTerm = '';

  // Filter
  filterForm!: FormGroup;
  filterDialogRef: { close: () => void } | null = null;
  customers: any[] = [];
  filterCustomerId: number | null = null;
  filterQuotationDate: string | null = null;
  filterValidUntil: string | null = null;
  filterStatus: string | null = null;

  allData: any[] = [];
  filteredData: any[] = [];
  rowData: any[] = [];

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [10, 25, 50, 100];

  defaultColDef: ColDef = {
    sortable: true,
    resizable: true,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px'
    }
  };

  columnDefs: ColDef[] = [
    {
      headerName: '#',
      valueGetter: (params: any) => params.node?.rowIndex != null ? params.node.rowIndex + 1 : '',
      width: 70,
      sortable: false,
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '14px' }
    },
    {
      headerName: 'Quotation No',
      field: 'quotationNo',
      flex: 1,
      minWidth: 130,
      cellRenderer: (params: any) =>
        `<span style="font-weight:500;">${params.value || '-'}</span>`
    },
    {
      headerName: 'Date',
      field: 'quotationDate',
      width: 140,
      cellRenderer: (params: any) => {
        if (!params.value) return '-';
        const d = new Date(params.value);
        return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
      }
    },
    {
      headerName: 'Customer',
      field: 'customerName',
      minWidth: 130,
      flex: 1,
      cellRenderer: (params: any) =>
        params.value ? params.value : '<span style="color:#999;font-style:italic;">—</span>'
    },
    {
      headerName: 'Branch',
      field: 'branchName',
      width: 100
    },
    {
      headerName: 'Grand Total',
      field: 'grandTotal',
      width: 150,
      headerClass: 'ag-header-right',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'flex-end', fontSize: '14px' },
      cellRenderer: (params: any) =>
        `<span style="color:#007BFF;font-weight:600;">₹${(params.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Items',
      field: 'items',
      width: 90,
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '14px' },
      cellRenderer: (params: any) => (params.value ? params.value.length : 0),
      sortable: false
    },
    {
      headerName: 'Status',
      field: 'isConvertedToSale',
      width: 130,
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '14px' },
      cellRenderer: (params: any) => {
        if (params.value) {
          return '<span style="color:#28a745;font-weight:500;">Converted</span>';
        }
        return '<span style="color:#ff9800;font-weight:500;">Open</span>';
      }
    },
    {
      headerName: 'Actions',
      field: 'quotationId',
      width: 260,
      sortable: false,
      cellRenderer: (params: any) => {
        const isConverted = params.data?.isConvertedToSale;
        const id = params.value;

        const container = document.createElement('div');
        container.classList.add('action-btns');

        const viewBtn = document.createElement('button');
        viewBtn.classList.add('action-icon-btn', 'view-btn');
        viewBtn.title = 'View';
        viewBtn.innerHTML = '<i class="bi bi-eye"></i>';
        viewBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.viewQuotation(id);
        });

        const convertBtn = document.createElement('button');
        convertBtn.classList.add('convert-btn');
        convertBtn.title = 'Convert to Sale';
        convertBtn.textContent = 'Convert to Sale';
        convertBtn.disabled = isConverted;
        if (!isConverted) {
          convertBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            this.convertToSale(id);
          });
        }

        const editBtn = document.createElement('button');
        editBtn.classList.add('action-icon-btn', 'edit-btn');
        editBtn.title = 'Edit';
        editBtn.innerHTML = '<i class="bi bi-pencil-square"></i>';
        editBtn.disabled = isConverted;
        if (!isConverted) {
          editBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            this.editQuotation(id);
          });
        }

        const deleteBtn = document.createElement('button');
        deleteBtn.classList.add('action-icon-btn', 'delete-btn');
        deleteBtn.title = 'Delete';
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.disabled = isConverted;
        if (!isConverted) {
          deleteBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            this.deleteQuotation(id);
          });
        }

        container.appendChild(viewBtn);
        container.appendChild(convertBtn);
        container.appendChild(editBtn);
        container.appendChild(deleteBtn);
        return container;
      },
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '14px' }
    }
  ];

  constructor(
    private quotationService: QuotationService,
    private posService: PosService,
    private router: Router,
    private dialog: MatDialog,
    private fb: FormBuilder,
    private cdr: ChangeDetectorRef,
    private toast: ToastService
  ) {
    this.filterForm = this.fb.group({
      customerId: [null],
      quotationDate: [null],
      validUntil: [null],
      status: [null]
    });
  }

  viewQuotation(quotationId: number): void {
    this.router.navigate(['/app/sales/quotation/view', quotationId]);
  }

  convertToSale(quotationId: number): void {
    const row = this.allData.find(r => r.quotationId === quotationId);
    const label = row?.quotationNo || `#${quotationId}`;
    if (!confirm(`Convert quotation ${label} to sale? This will open it in POS.`)) return;
    this.router.navigate(['/app/sales/pos-sales'], { queryParams: { quotation: quotationId } });
  }

  editQuotation(quotationId: number): void {
    this.router.navigate(['/app/sales/quotation/add'], { queryParams: { edit: quotationId } });
  }

  deleteQuotation(quotationId: number): void {
    const row = this.allData.find(r => r.quotationId === quotationId);
    const label = row?.quotationNo || `#${quotationId}`;
    if (!confirm(`Delete quotation ${label}? This action cannot be undone.`)) return;
    this.quotationService.deleteQuotation(quotationId).subscribe({
      next: () => {
        this.toast.success(`Quotation ${label} deleted successfully.`);
        this.loadQuotations();
      },
      error: (err) => {
        console.error('Failed to delete quotation:', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to delete quotation. Please try again.'));
      }
    });
  }

  ngOnInit(): void {
    this.loadQuotations();
    this.loadCustomers();
  }

  loadCustomers(): void {
    this.posService.getPosCustomers().subscribe(customers => {
      this.customers = customers;
    });
  }

  loadQuotations(): void {
    this.isLoading = true;
    this.listError = '';
    this.updateNoRowsOverlay();
    this.quotationService.getQuotations().subscribe({
      next: (data) => {
        this.allData = data || [];
        this.applyFilterToData();
        this.isLoading = false;
        this.cdr.detectChanges();
        this.updateNoRowsOverlay();
      },
      error: (err) => {
        console.error('Failed to load quotations:', err);
        this.listError = getApiErrorMessage(err, 'Failed to load quotations. Please try again.');
        this.toast.error(this.listError);
        this.isLoading = false;
        this.rowData = [];
        this.cdr.detectChanges();
        this.updateNoRowsOverlay();
      }
    });
  }

  onGridReady(params: any): void {
    this.gridApi = params.api;
    this.updateNoRowsOverlay();
  }

  private updateNoRowsOverlay(): void {
    if (!this.gridApi) return;
    if (!this.rowData || this.rowData.length === 0) {
      this.gridApi.showNoRowsOverlay();
    } else {
      this.gridApi.hideOverlay();
    }
  }

  navigateToAdd(): void {
    this.router.navigate(['/app/sales/quotation/add']);
  }

  // Search & filter
  onSearchChange(): void {
    this.currentPage = 1;
    this.applyFilterToData();
  }

  applyFilterToData(): void {
    let data = this.allData;

    // Text search
    if (this.searchTerm && this.searchTerm.trim()) {
      const term = this.searchTerm.toLowerCase().trim();
      data = data.filter(item =>
        (item.quotationNo && item.quotationNo.toLowerCase().includes(term)) ||
        (item.customerName && item.customerName.toLowerCase().includes(term)) ||
        (item.branchName && item.branchName.toLowerCase().includes(term))
      );
    }

    // Advanced filters
    if (this.filterCustomerId) {
      data = data.filter(item => item.customerId === this.filterCustomerId);
    }

    if (this.filterQuotationDate) {
      const filterDate = new Date(this.filterQuotationDate).toDateString();
      data = data.filter(item => item.quotationDate && new Date(item.quotationDate).toDateString() === filterDate);
    }

    if (this.filterValidUntil) {
      const validDate = new Date(this.filterValidUntil).toDateString();
      data = data.filter(item => item.validUntil && new Date(item.validUntil).toDateString() === validDate);
    }

    if (this.filterStatus === 'open') {
      data = data.filter(item => !item.isConvertedToSale);
    } else if (this.filterStatus === 'converted') {
      data = data.filter(item => item.isConvertedToSale);
    }

    this.filteredData = data;

    // Paginate
    const start = (this.currentPage - 1) * this.pageSize;
    this.rowData = this.filteredData.slice(start, start + this.pageSize);
  }

  // Filter dialog
  openFilterDialog(): void {
    this.filterForm.reset({
      customerId: this.filterCustomerId,
      quotationDate: this.filterQuotationDate,
      validUntil: this.filterValidUntil,
      status: this.filterStatus
    });
    this.filterDialogRef = this.dialog.open(this.filterDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  closeFilterDialog(): void {
    this.filterDialogRef?.close();
    this.filterDialogRef = null;
  }

  applyFilter(): void {
    const { customerId, quotationDate, validUntil, status } = this.filterForm.getRawValue();
    this.filterCustomerId = customerId;
    this.filterQuotationDate = quotationDate;
    this.filterValidUntil = validUntil;
    this.filterStatus = status;
    this.currentPage = 1;
    this.closeFilterDialog();
    this.applyFilterToData();
  }

  resetFilter(): void {
    this.filterForm.reset({ customerId: null, quotationDate: null, validUntil: null, status: null });
    this.filterCustomerId = null;
    this.filterQuotationDate = null;
    this.filterValidUntil = null;
    this.filterStatus = null;
    this.searchTerm = '';
    this.currentPage = 1;
    this.closeFilterDialog();
    this.applyFilterToData();
  }

  get filteredCount(): number {
    return this.filteredData.length;
  }

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.filteredCount / this.pageSize));
  }

  get startItem(): number {
    return this.filteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredCount);
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages) return;
    this.currentPage = page;
    this.applyFilterToData();
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyFilterToData();
  }

  getPageNumbers(): number[] {
    const pages: number[] = [];
    const total = this.totalPages;
    const current = this.currentPage;
    const maxVisible = 5;

    let start = Math.max(1, current - Math.floor(maxVisible / 2));
    let end = Math.min(total, start + maxVisible - 1);
    start = Math.max(1, end - maxVisible + 1);

    for (let i = start; i <= end; i++) {
      pages.push(i);
    }
    return pages;
  }
}
