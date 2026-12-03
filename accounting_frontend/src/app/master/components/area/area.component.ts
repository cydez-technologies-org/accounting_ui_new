import { Component, NgZone, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { HttpClient } from '@angular/common/http';
import { ToastService } from '../../../shared/services/toast.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

export interface AreaDto {
  id: number;
  areaName: string;
}

@Component({
  selector: 'app-area',
  standalone: false,
  templateUrl: './area.component.html',
  styleUrl: './area.component.scss'
})
export class AreaComponent implements OnInit {
  @ViewChild('addAreaDialog') addAreaDialog!: TemplateRef<unknown>;
  private readonly dialog = inject(MatDialog);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);
  private readonly http = inject(HttpClient);
  private readonly ngZone = inject(NgZone);

  private readonly apiUrl = `${API_BASE_URL}/CustomerArea`;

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

  allAreas: AreaDto[] = [];
  rowData: AreaDto[] = [];
  isLoading = false;
  isSaving = false;
  isDeleting = false;
  submitAttempted = false;
  listError = '';
  formError = '';
  private gridApi?: GridApi<AreaDto>;
  editingAreaId: number | null = null;
  dialogTitle = 'Add Area';
  searchTerm = '';

  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  readonly areaForm = this.fb.nonNullable.group({
    areaName: ['', [Validators.required, Validators.maxLength(200)]]
  });

  columnDefs: ColDef[] = [
    {
      headerName: '#',
      valueGetter: (params: any) => {
        const idx = params.node?.rowIndex;
        return idx != null ? idx + 1 : '';
      },
      width: 70,
      sortable: false,
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '14px' }
    },
    {
      headerName: 'Area Name',
      field: 'areaName',
      flex: 2,
      cellStyle: { paddingLeft: '6px' }
    },
    {
      headerName: 'Actions',
      field: 'id',
      width: 120,
      sortable: false,
      headerClass: 'ag-header-center',
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' },
      cellRenderer: (params: any) => {
        const container = document.createElement('div');
        container.classList.add('action-btns');

        const editBtn = document.createElement('button');
        editBtn.classList.add('action-icon-btn', 'edit-btn');
        editBtn.title = 'Edit';
        editBtn.innerHTML = '<i class="bi bi-pencil-square"></i>';
        editBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.ngZone.run(() => this.openEditDialog(params.data));
        });

        const deleteBtn = document.createElement('button');
        deleteBtn.classList.add('action-icon-btn', 'delete-btn');
        deleteBtn.title = 'Delete';
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.ngZone.run(() => this.deleteArea(params.data.id));
        });

        container.appendChild(editBtn);
        container.appendChild(deleteBtn);
        return container;
      }
    }
  ];

  ngOnInit(): void {
    this.loadAreas();
  }

  loadAreas(): void {
    this.isLoading = true;
    this.listError = '';
    this.http.get<AreaDto[]>(this.apiUrl).subscribe({
      next: (data) => {
        this.allAreas = data;
        this.applyFilter();
        this.isLoading = false;
      },
      error: () => {
        this.listError = 'Failed to load areas.';
        this.isLoading = false;
      }
    });
  }

  private applyFilter(): void {
    const term = this.searchTerm.toLowerCase().trim();
    const filtered = term
      ? this.allAreas.filter(a => a.areaName.toLowerCase().includes(term))
      : [...this.allAreas];
    const start = (this.currentPage - 1) * this.pageSize;
    this.rowData = filtered.slice(start, start + this.pageSize);
    this.gridApi?.setGridOption('rowData', this.rowData);
  }

  get filteredCount(): number {
    const term = this.searchTerm.toLowerCase().trim();
    return term
      ? this.allAreas.filter(a => a.areaName.toLowerCase().includes(term)).length
      : this.allAreas.length;
  }

  get totalPages(): number { return Math.max(1, Math.ceil(this.filteredCount / this.pageSize)); }
  get startItem(): number { return this.filteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1; }
  get endItem(): number { return Math.min(this.currentPage * this.pageSize, this.filteredCount); }

  onGridReady(params: any): void {
    this.gridApi = params.api;
    this.applyFilter();
  }

  onSearchChange(): void {
    this.currentPage = 1;
    this.applyFilter();
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages && page !== this.currentPage) {
      this.currentPage = page;
      this.applyFilter();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyFilter();
  }

  getPageNumbers(): number[] {
    return Array.from({ length: this.totalPages }, (_, i) => i + 1);
  }

  openDialog(): void {
    this.editingAreaId = null;
    this.dialogTitle = 'Add Area';
    this.areaForm.reset();
    this.submitAttempted = false;
    this.formError = '';
    this.dialog.open(this.addAreaDialog, { width: '480px', disableClose: true });
  }

  openEditDialog(area: AreaDto): void {
    this.editingAreaId = area.id;
    this.dialogTitle = 'Edit Area';
    this.areaForm.patchValue({ areaName: area.areaName });
    this.submitAttempted = false;
    this.formError = '';
    this.dialog.open(this.addAreaDialog, { width: '480px', disableClose: true });
  }

  closeDialog(): void {
    this.dialog.closeAll();
    this.areaForm.reset();
    this.formError = '';
  }

  submitArea(): void {
    this.submitAttempted = true;
    if (this.areaForm.invalid) return;

    const payload = { areaName: this.areaForm.value.areaName };
    this.isSaving = true;
    this.formError = '';

    const request$ = this.editingAreaId
      ? this.http.put(`${this.apiUrl}/${this.editingAreaId}`, payload)
      : this.http.post(this.apiUrl, payload);

    request$.subscribe({
      next: () => {
        this.toast.success(this.editingAreaId ? 'Area updated successfully.' : 'Area added successfully.');
        this.isSaving = false;
        this.closeDialog();
        this.loadAreas();
      },
      error: (err) => {
        this.formError = err?.error?.error || 'Failed to save area.';
        this.isSaving = false;
      }
    });
  }

  deleteArea(id: number): void {
    if (!confirm('Are you sure you want to delete this area?')) return;
    this.http.delete(`${this.apiUrl}/${id}`).subscribe({
      next: () => {
        this.toast.success('Area deleted successfully.');
        this.loadAreas();
      },
      error: () => {
        this.toast.error('Failed to delete area.');
      }
    });
  }
}

