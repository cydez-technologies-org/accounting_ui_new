import { Component, ElementRef, OnInit, TemplateRef, ViewChild, OnDestroy, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MatDialog, MatDialogModule, MatDialogContent } from '@angular/material/dialog';
import { Router, ActivatedRoute } from '@angular/router';
import { MasterService, ItemImportHistoryEntry } from '../../../master/services/master.service';
import { ImportDataWorkflowService, ImportProgressState } from './import-data-workflow.service';
import { Subscription } from 'rxjs';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

interface Branch {
  id: number;
  branchName: string;
  regionalLanguage?: string;
}

interface BranchHistorySummary {
  branchId: number;
  branchName: string;
  totalRecords: number;
  lastImportedAt: string | null;
}

@Component({
  selector: 'app-import-data',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule, MatDialogModule, MatDialogContent],
  templateUrl: './import-data.component.html',
  styleUrls: ['./import-data.component.scss']
})
export class ImportDataComponent implements OnInit, OnDestroy {
  @ViewChild('branchSelectorDialog') branchSelectorDialog!: TemplateRef<any>;
  @ViewChild('parsingDialog') parsingDialog!: TemplateRef<any>;
  @ViewChild('uploadingDialog') uploadingDialog!: TemplateRef<any>;
  @ViewChild('fileInput') fileInput!: ElementRef<HTMLInputElement>;
  
  importForm: FormGroup;
  selectedFile: File | null = null;
  isLoading = true;
  successMessage: string | null = null;
  errorMessage: string | null = null;
  importProgress = 0;
  progressState: ImportProgressState = { mode: 'idle', percent: 0 };
  
  branches: Branch[] = [];
  selectedBranchIds: number[] = [];
  tempSelectedBranchIds: number[] = [];
  tempAllBranches = false;
  importHistory: ItemImportHistoryEntry[] = [];
  branchHistorySummary: BranchHistorySummary[] = [];
  totalImportedRecords = 0;
  isHistoryLoading = false;
  branchNameMap = new Map<number, string>();
  private parsingDialogRef: any;
  private uploadingDialogRef: any;
  private subs: Subscription[] = [];
  showHistory = false;
  activeHistoryBranch: string = 'all';
  selectedHistory: ItemImportHistoryEntry | null = null;
  showHistoryDetail = false;
  private readonly toast: ToastService = inject(ToastService);

  constructor(
    private fb: FormBuilder,
    private masterService: MasterService,
    private dialog: MatDialog,
    private workflow: ImportDataWorkflowService,
    private router: Router,
    private route: ActivatedRoute
  ) {
    this.importForm = this.fb.group({
      dataType: ['', Validators.required],
      file: ['', Validators.required]
    });
  }

  ngOnInit(): void {
    this.loadBranches();
    this.subs.push(this.workflow.progress$.subscribe((p) => (this.progressState = p)));
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }
  
  loadBranches(): void {
    this.isLoading = true;
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response?.branches || response?.branch || [];
        this.branchNameMap.clear();
        this.branches.forEach(b => this.branchNameMap.set(b.id, b.branchName));
        // Auto-select single branch
        if (this.branches.length === 1) {
          this.selectedBranchIds = [this.branches[0].id];
        }
        this.tempSelectedBranchIds = [...this.selectedBranchIds];
        this.tempAllBranches = this.selectedBranchIds.length === this.branches.length && this.branches.length > 0;
        this.loadImportHistory();
      },
      error: (err) => {
        this.errorMessage = getApiErrorMessage(err, 'Unable to load branches. Please try again.');
        this.toast.error(this.errorMessage);
        this.isLoading = false;
      }
    });
  }

  loadImportHistory(): void {
    this.isHistoryLoading = true;
    this.masterService.getItemImportHistory().subscribe({
      next: (history) => {
        this.importHistory = history || [];
        this.totalImportedRecords = this.importHistory.reduce((sum, h) => sum + (h.imported || 0), 0);
        this.branchHistorySummary = this.buildBranchHistorySummary(this.importHistory);
        this.isHistoryLoading = false;
        this.isLoading = false;
        this.triggerPendingUploadIfAny();
      },
      error: (err) => {
        this.errorMessage = getApiErrorMessage(err, 'Unable to load import history.');
        this.toast.error(this.errorMessage);
        this.isHistoryLoading = false;
        this.isLoading = false;
      }
    });
  }
  
  openBranchSelector(): void {
    this.tempSelectedBranchIds = [...this.selectedBranchIds];
    this.tempAllBranches = this.selectedBranchIds.length === this.branches.length;
    this.dialog.open(this.branchSelectorDialog, {
      width: '400px',
      panelClass: 'custom-dialog'
    });
  }
  
  closeBranchSelector(): void {
    this.dialog.closeAll();
  }
  
  toggleAllBranches(): void {
    this.tempAllBranches = !this.tempAllBranches;
    if (this.tempAllBranches) {
      this.tempSelectedBranchIds = this.branches.map(b => b.id);
    } else {
      this.tempSelectedBranchIds = [];
    }
  }
  
  toggleBranch(branchId: number): void {
    const index = this.tempSelectedBranchIds.indexOf(branchId);
    if (index > -1) {
      this.tempSelectedBranchIds.splice(index, 1);
    } else {
      this.tempSelectedBranchIds.push(branchId);
    }
    this.tempAllBranches = this.tempSelectedBranchIds.length === this.branches.length;
  }
  
  isBranchTempSelected(branchId: number): boolean {
    return this.tempSelectedBranchIds.includes(branchId);
  }
  
  confirmBranchSelection(): void {
    this.selectedBranchIds = [...this.tempSelectedBranchIds];
    this.closeBranchSelector();
    // Trigger file selection once branches chosen
    if (this.fileInput?.nativeElement) {
      this.fileInput.nativeElement.value = '';
      this.fileInput.nativeElement.click();
    }
  }

  onFileSelected(event: any): void {
    const file: File = event.target.files[0];
    if (file) {
      this.selectedFile = file;
      this.importForm.patchValue({ file: file.name });
      this.beginParsing(file);
    }
  }

  private beginParsing(file: File): void {
    if (this.selectedBranchIds.length === 0 && this.branches.length > 0) {
      this.errorMessage = 'Please select at least one branch';
      return;
    }

    this.errorMessage = null;
    this.parsingDialogRef = this.dialog.open(this.parsingDialog, {
      disableClose: true,
      panelClass: 'progress-dialog'
    });

    this.subs.push(this.workflow.progress$.subscribe((p) => (this.progressState = p)));

    this.workflow.startParsing(file, this.selectedBranchIds).subscribe({
      next: () => {
        this.parsingDialogRef?.close();
        this.router.navigate(['mapping'], { relativeTo: this.route });
      },
      error: (err) => {
        this.parsingDialogRef?.close();
        this.errorMessage = getApiErrorMessage(err, 'Failed to parse file');
        this.toast.error(this.errorMessage);
      }
    });
  }

  // Helpers for template
  getBranchNames(branchIds?: string | number[]): string {
    if (!branchIds) return 'All Branches';
    const idsArray = Array.isArray(branchIds)
      ? branchIds
      : String(branchIds)
          .split(',')
          .map(id => Number(id.trim()))
          .filter(id => !isNaN(id));
    const names = idsArray
      .map(id => this.branchNameMap.get(id) || `Branch ${id}`)
      .filter(Boolean);
    return names.length ? names.join(', ') : 'All Branches';
  }

  get filteredHistory(): ItemImportHistoryEntry[] {
    if (this.activeHistoryBranch === 'all') return this.importHistory;
    const branchId = Number(this.activeHistoryBranch);
    return this.importHistory.filter((h) =>
      String(h.branchIds || '')
        .split(',')
        .map(id => Number(id.trim()))
        .includes(branchId)
    );
  }

  get historyBranches(): { id: string; label: string }[] {
    const list = this.branches.map(b => ({ id: String(b.id), label: b.branchName }));
    return [{ id: 'all', label: 'All' }, ...list];
  }

  toggleHistory(): void {
    this.showHistory = !this.showHistory;
  }

  openHistoryDetail(record: ItemImportHistoryEntry): void {
    this.selectedHistory = record;
    this.showHistoryDetail = true;
  }

  closeHistoryDetail(): void {
    this.showHistoryDetail = false;
    this.selectedHistory = null;
  }

  private buildBranchHistorySummary(history: ItemImportHistoryEntry[]): BranchHistorySummary[] {
    const summaryMap = new Map<number, BranchHistorySummary>();

    history.forEach((record) => {
      const idsArray = String(record.branchIds || '')
        .split(',')
        .map(id => Number(id.trim()))
        .filter(id => !isNaN(id));

      idsArray.forEach((id) => {
        const existing = summaryMap.get(id) || {
          branchId: id,
          branchName: this.branchNameMap.get(id) || `Branch ${id}`,
          totalRecords: 0,
          lastImportedAt: null
        };

        existing.totalRecords += record.imported || 0;

        if (record.importedAt) {
          const recordDate = new Date(record.importedAt);
          if (!existing.lastImportedAt || recordDate > new Date(existing.lastImportedAt)) {
            existing.lastImportedAt = record.importedAt;
          }
        }

        summaryMap.set(id, existing);
      });
    });

    return Array.from(summaryMap.values()).sort((a, b) => a.branchName.localeCompare(b.branchName));
  }

  private triggerPendingUploadIfAny(): void {
    const pending = this.workflow.consumePendingUpload();
    if (!pending) return;

    this.uploadingDialogRef = this.dialog.open(this.uploadingDialog, {
      disableClose: true,
      panelClass: 'progress-dialog'
    });

    this.workflow.uploadMapped(pending).subscribe({
      next: () => {
        this.uploadingDialogRef?.close();
        this.workflow.clear();
        this.toast.success('Import completed successfully');
        this.loadImportHistory();
      },
      error: (err) => {
        this.uploadingDialogRef?.close();
        this.errorMessage = getApiErrorMessage(err, 'Upload failed');
        this.toast.error(this.errorMessage ?? 'Upload failed');
      }
    });
  }
}
