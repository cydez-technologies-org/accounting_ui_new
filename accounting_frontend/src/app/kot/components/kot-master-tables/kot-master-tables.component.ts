import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface BranchTableDto {
  id: number;
  branchId: number;
  tableNo: string;
  tableName: string;
  tableType: string;
}

interface BranchTableListDto {
  branchId: number;
  branchName: string;
  tableCount: number;
  tables: BranchTableDto[];
}

interface BranchOption {
  id: number;
  branchName: string;
}

@Component({
  selector: 'app-kot-master-tables',
  standalone: false,
  templateUrl: './kot-master-tables.component.html',
  styleUrl: './kot-master-tables.component.scss'
})
export class KotMasterTablesComponent implements OnInit {
  branches: BranchOption[] = [];
  selectedBranchId: number | null = null;
  tables: BranchTableDto[] = [];
  filteredTables: BranchTableDto[] = [];
  searchTerm = '';
  isLoading = false;

  editingTableId: number | null = null;
  editTableName = '';
  editTableType = '';
  isSaving = false;
  successMessage = '';

  readonly tableTypes = ['Dine in', 'Dine in AC'];

  constructor(private http: HttpClient, private router: Router) {}

  ngOnInit(): void {
    this.loadBranches();
  }

  private loadBranches(): void {
    this.isLoading = true;
    this.http.get<any>(`${API_BASE_URL}/Branch`).subscribe({
      next: (res) => {
        this.branches = res.branches ?? res.branch ?? [];
        if (this.branches.length > 0) {
          this.selectedBranchId = this.branches[0].id;
          this.loadTables();
        } else {
          this.isLoading = false;
        }
      },
      error: () => {
        this.isLoading = false;
      }
    });
  }

  onBranchChange(): void {
    this.editingTableId = null;
    this.searchTerm = '';
    this.loadTables();
  }

  private loadTables(): void {
    if (!this.selectedBranchId) return;
    this.isLoading = true;
    this.http.get<BranchTableListDto>(`${API_BASE_URL}/BranchTable/${this.selectedBranchId}`).subscribe({
      next: (res) => {
        this.tables = res.tables ?? [];
        this.applyFilter();
        this.isLoading = false;
      },
      error: () => {
        this.tables = [];
        this.filteredTables = [];
        this.isLoading = false;
      }
    });
  }

  applyFilter(): void {
    const term = this.searchTerm.toLowerCase().trim();
    if (!term) {
      this.filteredTables = [...this.tables];
    } else {
      this.filteredTables = this.tables.filter(t =>
        t.tableName.toLowerCase().includes(term) ||
        t.tableNo.toLowerCase().includes(term) ||
        t.tableType.toLowerCase().includes(term)
      );
    }
  }

  startEdit(table: BranchTableDto): void {
    this.editingTableId = table.id;
    this.editTableName = table.tableName;
    this.editTableType = table.tableType;
  }

  cancelEdit(): void {
    this.editingTableId = null;
  }

  saveEditById(): void {
    const table = this.tables.find(t => t.id === this.editingTableId);
    if (table) this.saveEdit(table);
  }

  saveEdit(table: BranchTableDto): void {
    if (this.isSaving) return;
    this.isSaving = true;

    const newName = this.editTableName.trim() || table.tableNo;
    const nameChanged = newName !== table.tableName;
    const typeChanged = this.editTableType !== table.tableType;

    const dto = {
      tableName: newName,
      tableType: this.editTableType
    };

    this.http.patch<BranchTableDto>(`${API_BASE_URL}/BranchTable/${table.id}`, dto).subscribe({
      next: (updated) => {
        table.tableName = updated.tableName;
        table.tableType = updated.tableType;
        this.editingTableId = null;
        this.isSaving = false;

        let msg = '';
        if (nameChanged && typeChanged) {
          msg = 'Table name and order type updated successfully';
        } else if (nameChanged) {
          msg = 'Table name updated successfully';
        } else if (typeChanged) {
          msg = 'Order type updated successfully';
        } else {
          msg = 'No changes detected';
        }
        this.showSuccess(msg);
      },
      error: () => {
        this.isSaving = false;
      }
    });
  }

  goBack(): void {
    this.router.navigate(['/app/kot/tables']);
  }

  private showSuccess(msg: string): void {
    this.successMessage = msg;
    setTimeout(() => this.successMessage = '', 3000);
  }

  get selectedBranchName(): string {
    return this.branches.find(b => b.id === this.selectedBranchId)?.branchName ?? '';
  }
}
