import { Component, OnInit, inject } from '@angular/core';
import { forkJoin } from 'rxjs';
import { ExecutiveService, ExecutiveDto } from '../../services/executive.service';
import { DealerUserAssignmentService, DealerAssignedUser } from '../../services/dealer-user-assignment.service';
import { AuthService } from '../../../auth/services/auth.service';

@Component({
  selector: 'app-dealer-executives',
  standalone: false,
  templateUrl: './dealer-executives.component.html',
  styleUrls: ['./dealer-executives.component.scss']
})
export class DealerExecutivesComponent implements OnInit {
  private executiveService = inject(ExecutiveService);
  private assignmentService = inject(DealerUserAssignmentService);
  private authService = inject(AuthService);

  openMenuRowIndex: number | null = null;
  menuOpenUpward = false;
  showModal = false;
  selectedExecutiveId?: number;
  isLoading = false;
  searchText = '';
  statusFilter = '';

  private avatarColors: { bg: string; color: string }[] = [
    { bg: '#dbeafe', color: '#2563eb' },
    { bg: '#ede9fe', color: '#7c3aed' },
    { bg: '#ccfbf1', color: '#0d9488' },
    { bg: '#fce7f3', color: '#db2777' },
    { bg: '#e0e7ff', color: '#4f46e5' },
    { bg: '#fef3c7', color: '#d97706' },
    { bg: '#fee2e2', color: '#dc2626' },
    { bg: '#cffafe', color: '#0891b2' },
  ];

  execRowData: any[] = [];
  filteredRowData: any[] = [];

  ngOnInit() {
    this.loadExecutives();
  }

  applyFilters() {
    let data = [...this.execRowData];
    if (this.searchText?.trim()) {
      const term = this.searchText.trim().toLowerCase();
      data = data.filter(e =>
        (e.name || '').toLowerCase().includes(term) ||
        (e.id || '').toLowerCase().includes(term) ||
        (e.city || '').toLowerCase().includes(term)
      );
    }
    if (this.statusFilter) {
      data = data.filter(e => (e.status || '').toLowerCase() === this.statusFilter.toLowerCase());
    }
    this.filteredRowData = data;
  }

  formatCurrency(value: number | null | undefined): string {
    if (value == null) return '';
    return `\u20B9${Number(value).toLocaleString('en-IN')}`;
  }

  getAvatarBg(initials: string): string {
    const idx = this.hashInitials(initials);
    return this.avatarColors[idx].bg;
  }

  getAvatarColor(initials: string): string {
    const idx = this.hashInitials(initials);
    return this.avatarColors[idx].color;
  }

  private hashInitials(initials: string): number {
    let hash = 0;
    for (let i = 0; i < (initials || '').length; i++) {
      hash = initials.charCodeAt(i) + ((hash << 5) - hash);
    }
    return Math.abs(hash) % this.avatarColors.length;
  }

  toggleMenu(rowIndex: number, event: Event) {
    event.stopPropagation();
    if (this.openMenuRowIndex === rowIndex) {
      this.openMenuRowIndex = null;
      return;
    }
    this.openMenuRowIndex = rowIndex;
    const totalRows = this.filteredRowData.length;
    this.menuOpenUpward = totalRows - rowIndex <= 2;
  }

  loadExecutives() {
    this.isLoading = true;
    const dealerId = this.authService.getDealerId() ?? 1;

    forkJoin({
      executives: this.executiveService.getAll(),
      customers: this.assignmentService.getDealerUsers(dealerId)
    }).subscribe({
      next: ({ executives, customers }) => {
        // Build a map of executiveId -> customer stats
        const statsMap = new Map<number, { total: number; active: number; trial: number }>();
        for (const cust of (customers ?? [])) {
          if (cust.executiveId) {
            const existing = statsMap.get(cust.executiveId) || { total: 0, active: 0, trial: 0 };
            existing.total++;
            const status = this.computeCustomerStatus(cust);
            if (status === 'Active') existing.active++;
            if (status === 'Trial') existing.trial++;
            statsMap.set(cust.executiveId, existing);
          }
        }

        this.execRowData = executives.map(exec => {
          const stats = statsMap.get(exec.id) || { total: 0, active: 0, trial: 0 };
          return {
            id: exec.executiveCode || `EXE-${exec.id}`,
            name: exec.name,
            initials: this.getInitials(exec.name),
            city: exec.city || 'N/A',
            status: exec.status || 'Active',
            customers: stats.total,
            active: stats.active,
            trial: stats.trial,
            salesMtd: 0,
            lastMonth: 0,
            conversions: 0,
            lastActive: exec.lastActiveOn ? new Date(exec.lastActiveOn).toISOString().split('T')[0] : 'N/A',
            rawId: exec.id
          };
        });
        this.applyFilters();
        this.isLoading = false;
      },
      error: (error) => {
        console.error('Error loading executives:', error);
        this.isLoading = false;
        this.execRowData = [];
      }
    });
  }

  private computeCustomerStatus(cust: DealerAssignedUser): string {
    let status = cust.subscriptionStatus || 'Trial';
    if (status === 'Trial' && cust.trialEndDate) {
      if (new Date(cust.trialEndDate) < new Date()) status = 'Expired';
    } else if (status === 'Active' && cust.subscriptionEndDate) {
      if (new Date(cust.subscriptionEndDate) < new Date()) status = 'Expired';
    }
    return status;
  }

  getInitials(name: string): string {
    if (!name) return 'NA';
    const parts = name.trim().split(' ');
    if (parts.length >= 2) {
      return parts[0][0].toUpperCase() + parts[1][0].toUpperCase();
    }
    return name.substring(0, 2).toUpperCase();
  }

  openAddExecutiveModal() {
    this.selectedExecutiveId = undefined;
    this.showModal = true;
  }

  openEditExecutiveModal(executiveId: number) {
    console.log('Opening edit modal for executive ID:', executiveId);
    this.selectedExecutiveId = executiveId;
    this.showModal = true;
    console.log('Modal state - showModal:', this.showModal, 'selectedExecutiveId:', this.selectedExecutiveId);
  }

  closeModal() {
    this.showModal = false;
    this.selectedExecutiveId = undefined;
  }

  onFormSave() {
    this.loadExecutives();
  }

  closeMenu() {
    this.openMenuRowIndex = null;
    this.menuOpenUpward = false;
  }

  onView(executive: any) {
    console.log('View executive:', executive);
    // TODO: Navigate to executive detail view
    this.closeMenu();
  }

  onEdit(executive: any) {
    console.log('Edit executive:', executive);
    console.log('Executive rawId:', executive.rawId);
    if (executive && executive.rawId) {
      this.openEditExecutiveModal(executive.rawId);
    } else {
      console.error('No rawId found for executive:', executive);
      alert('Unable to edit: Executive ID not found');
    }
    this.closeMenu();
  }

  onAssignCustomers(executive: any) {
    console.log('Assign customers to:', executive);
    // TODO: Open assign customers modal
    this.closeMenu();
  }

  onDeactivate(executive: any) {
    console.log('Deactivate executive:', executive);
    // TODO: Show confirmation dialog and deactivate
    this.closeMenu();
  }

  exportExecutives(): void {
    this.executiveService.exportExecutives().subscribe({
      next: (blob) => {
        const url = globalThis.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = 'dealer_executives.xlsx';
        a.click();
        globalThis.URL.revokeObjectURL(url);
      },
      error: (err) => {
        console.error('Failed to export executives:', err);
      }
    });
  }
}
