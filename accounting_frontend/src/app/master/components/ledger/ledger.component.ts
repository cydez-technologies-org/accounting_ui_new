import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { ColDef } from 'ag-grid-community';
import { finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { AccountGroupDto, CreateLedgerDto, LedgerDto, MasterService } from '../../services/master.service';

@Component({
  selector: 'app-ledger',
  standalone: false,
  templateUrl: './ledger.component.html',
  styleUrl: './ledger.component.scss'
})
export class LedgerComponent implements OnInit {
  @ViewChild('addLedgerDialog') addLedgerDialog!: TemplateRef<unknown>;
  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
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

  rowData: LedgerDto[] = [];
  ledgers: LedgerDto[] = [];
  isLoading = false;
  isSaving = false;
  listError = '';
  formError = '';
  searchTerm = '';
  accountGroups: AccountGroupDto[] = [];
  branches: any[] = [];
  selectedBranchId: number | null = null;

  // Pagination
  currentPage = 1;
  rowsPerPage = 10;

  get totalPages(): number {
    return Math.ceil(this.filteredLedgers.length / this.rowsPerPage) || 1;
  }

  get pageNumbers(): number[] {
    const pages: number[] = [];
    for (let i = 1; i <= this.totalPages; i++) pages.push(i);
    return pages;
  }

  get paginationStart(): number {
    return this.filteredLedgers.length === 0 ? 0 : (this.currentPage - 1) * this.rowsPerPage + 1;
  }

  get paginationEnd(): number {
    return Math.min(this.currentPage * this.rowsPerPage, this.filteredLedgers.length);
  }

  get filteredLedgers(): LedgerDto[] {
    if (!this.searchTerm.trim()) return this.ledgers;
    const term = this.searchTerm.toLowerCase();
    return this.ledgers.filter(l =>
      l.ledgerCode?.toLowerCase().includes(term) ||
      l.title?.toLowerCase().includes(term) ||
      l.accountGroupName?.toLowerCase().includes(term) ||
      l.storeName?.toLowerCase().includes(term) ||
      l.branchName?.toLowerCase().includes(term)
    );
  }

  readonly ledgerForm = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    accountGroupId: [0, Validators.required],
    branchId: [0 as number]
  });

  columnDefs: ColDef[] = [
    {
      headerName: "#",
      width: 60,
      valueGetter: 'node.rowIndex + 1',
      cellStyle: { justifyContent: "center" }
    },

    {
      headerName: "Ledger Code",
      field: "ledgerCode",
      width: 140,
      cellStyle: { paddingLeft: "6px" }
    },

    {
      headerName: "Title",
      field: "title",
      flex: 1.5,
      cellStyle: { paddingLeft: "6px" }
    },

    {
      headerName: "Account Group",
      field: "accountGroupName",
      flex: 1.4
    },

    {
      headerName: "Store",
      field: "storeName",
      flex: 1.2
    },

    {
      headerName: "Branch",
      field: "branchName",
      flex: 1.2,
      valueFormatter: params => params.value ?? '—'
    },

    {
      headerName: "Action",
      width: 100,
      cellRenderer: (params: any) => {
        const btn = document.createElement('button');
        btn.innerText = 'View';
        btn.className = 'btn-view';
        btn.addEventListener('click', () => this.router.navigate(['/app/master/ledger', params.data.id]));
        return btn;
      },
      cellStyle: { justifyContent: "center" }
    }
  ];

  ngOnInit(): void {
    this.loadAccountGroups();
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        this.selectedBranchId = this.branches.length > 0 ? this.branches[0].id : null;
        this.loadLedgers();
      },
      error: () => {
        this.loadLedgers();
      }
    });
  }

  onBranchChange(): void {
    this.searchTerm = '';
    this.currentPage = 1;
    this.loadLedgers();
  }

  onSearch(term: string): void {
    this.searchTerm = term;
    this.currentPage = 1;
    this.applyPagination();
  }

  clearSearch(): void {
    this.onSearch('');
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages) return;
    this.currentPage = page;
    this.applyPagination();
  }

  onRowsPerPageChange(value: number): void {
    this.rowsPerPage = value;
    this.currentPage = 1;
    this.applyPagination();
  }

  private applyPagination(): void {
    const start = (this.currentPage - 1) * this.rowsPerPage;
    this.rowData = this.filteredLedgers.slice(start, start + this.rowsPerPage);
  }

  openDialog(): void {
    this.formError = '';
    this.ledgerForm.reset({
      title: '',
      accountGroupId: 0,
      branchId: this.selectedBranchId ?? 0
    });
    this.dialog.open(this.addLedgerDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  submitLedger(): void {
    if (this.ledgerForm.invalid || this.ledgerForm.controls.accountGroupId.value === 0) {
      this.ledgerForm.markAllAsTouched();
      return;
    }

    this.isSaving = true;
    this.formError = '';
    const raw = this.ledgerForm.getRawValue();
    const payload: CreateLedgerDto = {
      title: raw.title,
      accountGroupId: raw.accountGroupId,
      branchId: raw.branchId || null
    };
    this.masterService
      .createLedger(payload)
      .pipe(finalize(() => (this.isSaving = false)))
      .subscribe({
        next: () => {
          this.closeDialog();
          this.loadLedgers();
          this.toast.success('Ledger created successfully');
        },
        error: (err: unknown) => {
          this.formError = getApiErrorMessage(err, 'Unable to add ledger.');
          this.toast.error(this.formError);
        }
      });
  }

  private loadAccountGroups(): void {
    this.masterService.getAccountGroups().subscribe({
      next: data => this.accountGroups = data,
      error: () => {} // silently fail, form dropdown just stays empty
    });
  }

  private loadLedgers(): void {
    this.isLoading = true;
    this.listError = '';

    const request$ = this.selectedBranchId
      ? this.masterService.filterLedgers(this.selectedBranchId, '')
      : this.masterService.getLedgers();

    request$
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: data => {
          this.ledgers = data;
          this.currentPage = 1;
          this.applyPagination();
        },
        error: (err: unknown) => {
          this.listError = getApiErrorMessage(err, 'Unable to load ledgers.');
          this.toast.error(this.listError);
        }
      });
  }
}
