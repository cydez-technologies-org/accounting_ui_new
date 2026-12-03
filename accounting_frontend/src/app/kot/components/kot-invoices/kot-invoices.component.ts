import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Router } from '@angular/router';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { PosService } from '../../../services/pos.service';

interface KotInvoice {
  id: number;
  invoiceNumber: string;
  date: string;
  totalAmount: number;
  customerName?: string;
  paymentMethod?: string;
  branchId?: number;
  kotId?: number;
}

@Component({
  selector: 'app-kot-invoices',
  standalone: false,
  templateUrl: './kot-invoices.component.html',
  styleUrl: './kot-invoices.component.scss'
})
export class KotInvoicesComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly posService = inject(PosService);

  invoices: KotInvoice[] = [];
  isLoading = false;
  listError = '';
  searchTerm = '';

  // Branch filter
  branches: any[] = [];
  selectedBranchId: number | null = null;
  filterBranchId: number | null = null;
  showFilterPopup = false;

  // Date filter
  fromDate: string = new Date().toLocaleDateString('en-CA');
  toDate: string = new Date().toLocaleDateString('en-CA');
  filterFromDate: string = new Date().toLocaleDateString('en-CA');
  filterToDate: string = new Date().toLocaleDateString('en-CA');

  get today(): string { return new Date().toLocaleDateString('en-CA'); }

  // Invoice detail
  selectedBillNo: string | null = null;
  invoiceDetail: any = null;
  detailLoading = false;

  get filteredInvoices(): KotInvoice[] {
    if (!this.searchTerm.trim()) return this.invoices;
    const term = this.searchTerm.toLowerCase();
    return this.invoices.filter(inv =>
      inv.invoiceNumber?.toLowerCase().includes(term)
    );
  }

  get totalInvoices(): number {
    return this.invoices.length;
  }

  get totalAmount(): number {
    return this.invoices.reduce((sum, inv) => sum + (inv.totalAmount ?? 0), 0);
  }

  ngOnInit(): void {
    this.loadBranches();
  }

  loadBranches(): void {
    this.posService.getBranches().subscribe({
      next: (response: any) => {
        this.branches = response.branches || response.branch || [];
        if (this.branches.length > 0 && !this.selectedBranchId) {
          this.selectedBranchId = this.branches[0].id;
          this.filterBranchId = this.branches[0].id;
        }
        this.loadInvoices();
      },
      error: () => this.loadInvoices()
    });
  }

  loadInvoices(): void {
    this.isLoading = true;
    this.listError = '';
    let params = new HttpParams();
    if (this.selectedBranchId) {
      params = params.set('branchId', this.selectedBranchId.toString());
    }
    if (this.fromDate) params = params.set('fromDate', this.fromDate);
    if (this.toDate)   params = params.set('toDate', this.toDate);
    this.http.get<KotInvoice[]>(`${API_BASE_URL}/Invoice`, { params }).subscribe({
      next: (data) => {
        this.invoices = data;
        this.isLoading = false;
      },
      error: () => {
        this.listError = 'Failed to load invoices.';
        this.isLoading = false;
      }
    });
  }

  onBranchChange(branchId: number | null): void {
    this.selectedBranchId = branchId;
    this.loadInvoices();
  }

  toggleFilterPopup(): void {
    this.showFilterPopup = !this.showFilterPopup;
    if (this.showFilterPopup) {
      this.filterBranchId = this.selectedBranchId;
    }
  }

  applyFilter(): void {
    this.selectedBranchId = this.filterBranchId;
    this.showFilterPopup = false;
    this.loadInvoices();
  }

  resetFilter(): void {
    const today = new Date().toISOString().slice(0, 10);
    this.filterBranchId = null;
    this.filterFromDate = today;
    this.filterToDate = today;
    this.selectedBranchId = null;
    this.showFilterPopup = false;
    this.loadInvoices();
  }

  onDateRangeChange(): void {
    if (this.fromDate && this.toDate && this.fromDate <= this.toDate) {
      this.loadInvoices();
    }
  }

  editInvoice(inv: KotInvoice): void {
    this.router.navigate(['/app/kot/generate-bill'], {
      queryParams: { billNo: inv.invoiceNumber, branchId: inv.branchId, edit: true }
    });
  }

  openInvoice(invoice: KotInvoice): void {
    this.selectedBillNo = invoice.invoiceNumber;
    this.detailLoading = true;
    this.invoiceDetail = null;
    this.posService.getSaleByBillNo(invoice.invoiceNumber).subscribe({
      next: (data: any) => {
        this.invoiceDetail = data;
        this.detailLoading = false;
      },
      error: () => {
        this.detailLoading = false;
        this.selectedBillNo = null;
      }
    });
  }

  closeDetail(): void {
    this.selectedBillNo = null;
    this.invoiceDetail = null;
  }

  formatDate(dateStr: string): string {
    if (!dateStr) return '';
    const date = new Date(dateStr);
    return date.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  formatTime(dateStr: string): string {
    if (!dateStr) return '';
    const date = new Date(dateStr);
    return date.toLocaleTimeString('en-IN', { hour: '2-digit', minute: '2-digit' });
  }

  goBack(): void {
    this.router.navigate(['/app/kot/tables']);
  }
}
