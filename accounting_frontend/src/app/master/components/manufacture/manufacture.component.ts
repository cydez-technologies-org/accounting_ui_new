import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { Observable, finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { CreateManufacturerDto, ManufacturerDto, MasterService, UpdateManufacturerDto } from '../../services/master.service';

@Component({
  selector: 'app-manufacture',
  standalone: false,
  templateUrl: './manufacture.component.html',
  styleUrl: './manufacture.component.scss'
})
export class ManufactureComponent implements OnInit {
  @ViewChild('addManufacturerDialog') addManufacturerDialog!: TemplateRef<unknown>;
  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: {
      display: "flex",
      alignItems: "center",
      fontSize: "14px",
      color: "#333"
    }
  };

  rowData: ManufacturerDto[] = [];
  manufacturers: ManufacturerDto[] = [];
  isLoading = false;
  isSaving = false;
  isDeleting = false;
  submitAttempted = false;
  listError = '';
  formError = '';
  private gridApi?: GridApi<ManufacturerDto>;
  editingManufacturerId: number | null = null;
  dialogTitle = 'Add Manufacturer';
  searchTerm = '';

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  readonly manufacturerForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.pattern(/^[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}$/)]],
    phone: ['', Validators.maxLength(20)]
  });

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
      headerName: "Code",
      field: "code",
      width: 130,
      cellStyle: { paddingLeft: "6px" }
    },

    {
      headerName: "Manufacturer",
      field: "name",
      flex: 1.8,
      cellStyle: { paddingLeft: "6px" }
    },

    {
      headerName: "Email ID",
      field: "email",
      flex: 1.8
    },

    {
      headerName: "Mobile Number",
      field: "phone",
      flex: 1.4
    },

    {
      headerName: 'Actions',
      field: 'id',
      width: 120,
      sortable: false,
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '14px' },
      cellRenderer: (params: any) => {
        const id = params.value;
        const container = document.createElement('div');
        container.classList.add('action-btns');

        const editBtn = document.createElement('button');
        editBtn.classList.add('action-icon-btn', 'edit-btn');
        editBtn.title = 'Edit';
        editBtn.innerHTML = '<i class="bi bi-pencil-square"></i>';
        editBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.editManufacturer(id);
        });

        const deleteBtn = document.createElement('button');
        deleteBtn.classList.add('action-icon-btn', 'delete-btn');
        deleteBtn.title = 'Delete';
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.deleteManufacturer(id);
        });

        container.appendChild(editBtn);
        container.appendChild(deleteBtn);
        return container;
      }
    }
  ];

  ngOnInit(): void {
    this.loadManufacturers();
  }

  onGridReady(params: { api: GridApi<ManufacturerDto> }): void {
    this.gridApi = params.api;
  }

  onSearchChange(): void {
    this.currentPage = 1;
    this.applyPaginationToGrid();
  }

  get filteredManufacturers(): ManufacturerDto[] {
    if (!this.searchTerm) return this.manufacturers;
    const term = this.searchTerm.toLowerCase();
    return this.manufacturers.filter(m =>
      m.name?.toLowerCase().includes(term) ||
      m.code?.toLowerCase().includes(term) ||
      m.email?.toLowerCase().includes(term) ||
      m.phone?.toLowerCase().includes(term)
    );
  }

  get filteredCount(): number {
    return this.filteredManufacturers.length;
  }

  get totalPages(): number {
    return Math.ceil(this.filteredCount / this.pageSize);
  }

  get startItem(): number {
    return this.filteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredCount);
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
      this.applyPaginationToGrid();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyPaginationToGrid();
  }

  private applyPaginationToGrid(): void {
    const filtered = this.filteredManufacturers;
    const startIndex = (this.currentPage - 1) * this.pageSize;
    const paginated = filtered.slice(startIndex, startIndex + this.pageSize);
    this.rowData = [...paginated];
    this.gridApi?.setGridOption('rowData', this.rowData);
  }

  openDialog(): void {
    this.editingManufacturerId = null;
    this.dialogTitle = 'Add Manufacturer';
    this.formError = '';
    this.submitAttempted = false;
    this.manufacturerForm.reset({
      name: '',
      email: '',
      phone: ''
    });
    this.dialog.open(this.addManufacturerDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  openEditDialog(): void {
    if (this.editingManufacturerId === null) return;

    const manufacturer = this.manufacturers.find(m => m.id === this.editingManufacturerId);
    if (!manufacturer) {
      this.listError = 'Unable to locate selected manufacturer.';
      return;
    }

    this.dialogTitle = 'Edit Manufacturer';
    this.formError = '';
    this.submitAttempted = false;
    this.manufacturerForm.reset({
      name: manufacturer.name,
      email: manufacturer.email ?? '',
      phone: manufacturer.phone ?? ''
    });
    this.dialog.open(this.addManufacturerDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  editManufacturer(id: number): void {
    this.editingManufacturerId = id;
    this.openEditDialog();
  }

  deleteManufacturer(id: number): void {
    const manufacturer = this.manufacturers.find(m => m.id === id);
    if (!manufacturer) {
      this.listError = 'Unable to locate manufacturer.';
      return;
    }

    const confirmed = confirm(`Delete manufacturer "${manufacturer.name}"?`);
    if (!confirmed) return;

    this.isDeleting = true;
    this.listError = '';
    this.masterService
      .deleteManufacturer(manufacturer.id)
      .pipe(finalize(() => (this.isDeleting = false)))
      .subscribe({
        next: () => {
          this.toast.success('Manufacturer deleted successfully');
          this.manufacturers = this.manufacturers.filter(m => m.id !== id);
          if (this.currentPage > this.totalPages && this.totalPages > 0) {
            this.currentPage = this.totalPages;
          }
          this.applyPaginationToGrid();
          this.loadManufacturers();
        },
        error: (err: unknown) => {
          const message = getApiErrorMessage(err, 'Unable to delete manufacturer.');
          this.toast.error(message);
          this.listError = message;
        }
      });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  submitManufacturer(): void {
    this.submitAttempted = true;
    if (this.manufacturerForm.invalid) {
      this.manufacturerForm.markAllAsTouched();
      this.toast.error('Please fill all required fields correctly.');
      return;
    }

    this.isSaving = true;
    this.formError = '';
    const rawValue = this.manufacturerForm.getRawValue();

    const request$: Observable<ManufacturerDto | void> = this.editingManufacturerId === null
      ? this.masterService.createManufacturer(rawValue as CreateManufacturerDto)
      : this.masterService.updateManufacturer(this.editingManufacturerId, {
          name: rawValue.name,
          email: rawValue.email,
          phone: rawValue.phone
        } as UpdateManufacturerDto);

    request$
      .pipe(finalize(() => (this.isSaving = false)))
      .subscribe({
        next: () => {
          const isEdit = !!this.editingManufacturerId;
          this.closeDialog();
          this.toast.success(isEdit ? 'Manufacturer updated successfully' : 'Manufacturer added successfully');
          this.loadManufacturers();
        },
        error: (err: unknown) => {
          let message = getApiErrorMessage(
            err,
            this.editingManufacturerId ? 'Unable to update manufacturer.' : 'Unable to add manufacturer.'
          );
          // Check for API validation error for Email field
          if (err && typeof err === 'object' && 'error' in err && err['error'] && typeof err['error'] === 'object') {
            const apiError = err['error'] as any;
            if (apiError.errors && apiError.errors.Email && Array.isArray(apiError.errors.Email) && apiError.errors.Email.length > 0) {
              message = apiError.errors.Email[0];
            }
          }
          this.closeDialog();
          this.toast.error(message);
        }
      });
  }

  private loadManufacturers(): void {
    this.isLoading = true;
    this.listError = '';
    this.masterService
      .getManufacturers()
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: data => {
          this.manufacturers = data;
          this.applyPaginationToGrid();
        },
        error: (err: unknown) => {
          this.listError = getApiErrorMessage(err, 'Unable to load manufacturers.');
          this.toast.error(this.listError);
        }
      });
  }
}
