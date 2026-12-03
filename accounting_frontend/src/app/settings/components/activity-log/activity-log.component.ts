import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

interface ActivityLog {
  id: number;
  userId: string;
  userName: string;
  userEmail: string;
  role: string;
  action: string;
  description: string;
  entityType: string;
  entityId: string;
  ipAddress: string;
  branchId: number | null;
  timestamp: string;
}

interface StoreUser {
  userId: string;
  fullName: string;
  email: string;
}

@Component({
  selector: 'app-activity-log',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './activity-log.component.html',
  styleUrls: ['./activity-log.component.scss']
})
export class ActivityLogComponent implements OnInit {
  logs: ActivityLog[] = [];
  users: StoreUser[] = [];
  actionTypes: string[] = [];
  totalCount = 0;
  page = 1;
  pageSize = 25;
  loading = false;

  // Filters
  selectedUserId = '';
  selectedAction = '';
  fromDate = '';
  toDate = '';
  searchTerm = '';

  constructor(private http: HttpClient, private toast: ToastService) {}

  ngOnInit(): void {
    this.setDefaultDates();
    this.loadLogs();
    this.loadUsers();
    this.loadActionTypes();
  }

  setDefaultDates(): void {
    const today = new Date();
    const lastMonth = new Date();
    lastMonth.setMonth(lastMonth.getMonth() - 1);
    this.toDate = today.toISOString().split('T')[0];
    this.fromDate = lastMonth.toISOString().split('T')[0];
  }

  loadLogs(): void {
    this.loading = true;
    const params: any = {
      page: this.page,
      pageSize: this.pageSize
    };
    if (this.selectedUserId) params.userId = this.selectedUserId;
    if (this.selectedAction) params.action = this.selectedAction;
    if (this.fromDate) params.fromDate = this.fromDate;
    if (this.toDate) params.toDate = this.toDate;
    if (this.searchTerm) params.search = this.searchTerm;

    this.http.get<any>(`${API_BASE_URL}/ActivityLog`, { params }).subscribe({
      next: (res) => {
        this.logs = res.logs || [];
        this.totalCount = res.totalCount || 0;
        this.loading = false;
      },
      error: (err) => {
        this.loading = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to load activity logs.'));
      }
    });
  }

  loadUsers(): void {
    this.http.get<StoreUser[]>(`${API_BASE_URL}/ActivityLog/users`).subscribe({
      next: (users) => this.users = users || [],
      error: () => {}
    });
  }

  loadActionTypes(): void {
    this.http.get<string[]>(`${API_BASE_URL}/ActivityLog/actions`).subscribe({
      next: (actions) => this.actionTypes = actions || [],
      error: () => {}
    });
  }

  applyFilters(): void {
    this.page = 1;
    this.loadLogs();
  }

  clearFilters(): void {
    this.selectedUserId = '';
    this.selectedAction = '';
    this.searchTerm = '';
    this.setDefaultDates();
    this.page = 1;
    this.loadLogs();
  }

  get totalPages(): number {
    return Math.ceil(this.totalCount / this.pageSize);
  }

  goToPage(p: number): void {
    if (p < 1 || p > this.totalPages) return;
    this.page = p;
    this.loadLogs();
  }

  formatDate(dateStr: string): string {
    if (!dateStr) return '-';
    const d = new Date(dateStr);
    return d.toLocaleDateString('en-IN', {
      day: '2-digit', month: 'short', year: 'numeric',
      hour: '2-digit', minute: '2-digit', hour12: true
    });
  }

  formatAction(action: string): string {
    if (!action) return '-';
    return action.replace(/([A-Z])/g, ' $1').trim();
  }

  getActionColor(action: string): string {
    if (action === 'Login') return '#1DB954';
    if (action === 'Logout') return '#6B7280';
    if (action === 'FailedLogin') return '#EF4444';
    if (action.startsWith('Delete')) return '#EF4444';
    if (action.startsWith('Create')) return '#3B82F6';
    if (action.startsWith('Update')) return '#F59E0B';
    return '#6B7280';
  }
}
