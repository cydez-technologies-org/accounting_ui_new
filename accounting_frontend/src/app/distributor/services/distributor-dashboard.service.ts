import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, forkJoin, of } from 'rxjs';
import { map, catchError } from 'rxjs/operators';
import { API_BASE_URL } from '../../shared/constants/api.constants';
import { AuthService } from '../../auth/services/auth.service';

interface DistributorDashboardStats {
  activeDealers: number;
  totalKeys: number;
  activeSubscriptions: number;
  monthlyRevenue: number;
  recentActions: RecentAction[];
  activeAlerts: Alert[];
  salesData: { labels: string[]; sales: number[]; revenue: number[] };
  licenseData: { labels: string[]; data: number[] };
}

interface RecentAction {
  title: string;
  description: string;
  time: string;
  type: 'success' | 'warning' | 'info';
}

interface Alert {
  title: string;
  description: string;
  time: string;
  type: 'critical' | 'warning';
}

@Injectable({
  providedIn: 'root'
})
export class DistributorDashboardService {
  private readonly http = inject(HttpClient);
  private readonly authService = inject(AuthService);

  getDashboardStats(): Observable<DistributorDashboardStats> {
    const distributorId = this.authService.getDistributorId();
    return forkJoin([
      this.getDealers(),
      this.getKeyTransactions(distributorId),
      this.getSubscriptions()
    ]).pipe(
      map(([dealers, keyTransactions, subscriptions]) => {
        const subs = subscriptions?.subscriptions || [];
        return {
          activeDealers: this.countActiveDealers(dealers),
          totalKeys: this.calculateTotalKeys(keyTransactions),
          activeSubscriptions: (subscriptions?.activeSubscriptions || 0) + (subscriptions?.activeTrials || 0),
          monthlyRevenue: subscriptions?.monthlyRevenue || 0,
          recentActions: this.generateRecentActions(dealers, subs),
          activeAlerts: this.generateAlerts(dealers, subs),
          salesData: this.generateSalesData(keyTransactions),
          licenseData: this.generateLicenseData(subs)
        };
      }),
      catchError(error => {
        console.error('Error fetching distributor dashboard stats:', error);
        return of(this.getEmptyStats());
      })
    );
  }

  private getDealers(): Observable<any[]> {
    const distributorId = this.authService.getDistributorId();
    const url = distributorId
      ? `${API_BASE_URL}/dealer/distributor/${distributorId}`
      : `${API_BASE_URL}/dealer`;
    return this.http.get<any[]>(url)
      .pipe(catchError(() => of([])));
  }

  private getKeyTransactions(distributorId: number | null): Observable<any[]> {
    if (!distributorId) return of([]);
    return this.http.get<any[]>(`${API_BASE_URL}/KeyManagement/distributor/${distributorId}`)
      .pipe(catchError(() => of([])));
  }

  private getSubscriptions(): Observable<any> {
    return this.http.get<any>(`${API_BASE_URL}/DealerUserAssignment/distributor-subscriptions`)
      .pipe(catchError(() => of({ activeSubscriptions: 0, activeTrials: 0, pastDue: 0, monthlyRevenue: 0, subscriptions: [] })));
  }

  private countActiveDealers(dealers: any[]): number {
    return dealers.filter(d => d.status === 'Active' || d.status === 'active').length;
  }

  private calculateTotalKeys(transactions: any[]): number {
    return transactions.reduce((sum, tx) => sum + (tx.keysPurchased || 0), 0);
  }

  private generateRecentActions(dealers: any[], subscriptions: any[]): RecentAction[] {
    const actions: RecentAction[] = [];

    // Recent dealer additions (sorted by created date)
    const sortedDealers = [...dealers].sort((a, b) =>
      new Date(b.createdAt || b.createdDate || 0).getTime() - new Date(a.createdAt || a.createdDate || 0).getTime()
    );
    sortedDealers.slice(0, 2).forEach(dealer => {
      actions.push({
        title: 'Onboarded new dealer',
        description: `${dealer.dealerCompanyName || 'New Dealer'} • ${this.getTimeAgo(dealer.createdAt || dealer.createdDate)}`,
        time: this.getTimeAgo(dealer.createdAt || dealer.createdDate),
        type: 'success'
      });
    });

    // Recent subscriptions
    const sortedSubs = [...subscriptions].sort((a, b) =>
      new Date(b.createdAt || 0).getTime() - new Date(a.createdAt || 0).getTime()
    );
    sortedSubs.slice(0, 2).forEach(sub => {
      actions.push({
        title: `${sub.status === 'Trial' ? 'Trial started' : 'Subscription activated'}`,
        description: `${sub.customerName || 'Customer'} via ${sub.dealerName || 'Dealer'} • ${this.getTimeAgo(sub.createdAt)}`,
        time: this.getTimeAgo(sub.createdAt),
        type: sub.status === 'Trial' ? 'info' : 'success'
      });
    });

    return actions.slice(0, 5);
  }

  private generateAlerts(dealers: any[], subscriptions: any[]): Alert[] {
    const alerts: Alert[] = [];

    // Inactive dealers
    const inactiveDealers = dealers.filter(d => d.status !== 'Active' && d.status !== 'active');
    if (inactiveDealers.length > 0) {
      alerts.push({
        title: 'Inactive Dealers',
        description: `You have ${inactiveDealers.length} inactive dealer(s)`,
        time: 'Just now',
        type: 'warning'
      });
    }

    // Expired subscriptions
    const expired = subscriptions.filter(s => s.status === 'Expired');
    if (expired.length > 0) {
      alerts.push({
        title: 'Expired Subscriptions',
        description: `${expired.length} subscription(s) have expired`,
        time: 'Just now',
        type: 'critical'
      });
    }

    // Trials expiring soon (within 3 days)
    const now = new Date();
    const soon = new Date(now.getTime() + 3 * 24 * 60 * 60 * 1000);
    const expiringSoon = subscriptions.filter(s => {
      if (s.status !== 'Trial') return false;
      const end = new Date(s.trialEndDate);
      return end >= now && end <= soon;
    });
    if (expiringSoon.length > 0) {
      alerts.push({
        title: 'Trials Expiring Soon',
        description: `${expiringSoon.length} trial(s) expiring within 3 days`,
        time: 'Just now',
        type: 'warning'
      });
    }

    return alerts.slice(0, 4);
  }

  /** Sales chart: keys issued per day over last 7 days + revenue (amountPaid) */
  private generateSalesData(transactions: any[]): { labels: string[]; sales: number[]; revenue: number[] } {
    const dayLabels = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
    const today = new Date();
    const labels: string[] = [];
    const sales: number[] = [];
    const revenue: number[] = [];

    for (let i = 6; i >= 0; i--) {
      const date = new Date(today);
      date.setDate(date.getDate() - i);
      const dateStr = date.toDateString();
      labels.push(dayLabels[date.getDay() === 0 ? 6 : date.getDay() - 1]);

      const dayTx = transactions.filter(tx => {
        const txDate = new Date(tx.transactionDate || tx.createdAt);
        return txDate.toDateString() === dateStr;
      });

      sales.push(dayTx.reduce((sum, tx) => sum + (tx.keysPurchased || 0), 0));
      revenue.push(dayTx.reduce((sum, tx) => sum + (tx.amountPaid || 0), 0));
    }

    return { labels, sales, revenue };
  }

  /** License chart: real subscription statuses (Active, Trial, Expired, Pending) */
  private generateLicenseData(subscriptions: any[]): { labels: string[]; data: number[] } {
    const active = subscriptions.filter(s => s.status === 'Active').length;
    const trial = subscriptions.filter(s => s.status === 'Trial').length;
    const expired = subscriptions.filter(s => s.status === 'Expired').length;
    const pending = subscriptions.filter(s => s.status === 'Pending' || s.status === 'pending').length;

    return {
      labels: ['Active', 'Trial', 'Expired', 'Pending'],
      data: [active, trial, expired, pending]
    };
  }

  private getTimeAgo(dateString: string): string {
    if (!dateString) return 'Just now';

    const date = new Date(dateString);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffMins = Math.floor(diffMs / (1000 * 60));

    if (diffMins < 1) return 'Just now';
    if (diffMins < 60) return `${diffMins} min ago`;

    const diffHours = Math.floor(diffMins / 60);
    if (diffHours < 24) return `${diffHours} hr${diffHours > 1 ? 's' : ''} ago`;

    const diffDays = Math.floor(diffHours / 24);
    return `${diffDays} day${diffDays > 1 ? 's' : ''} ago`;
  }

  private getEmptyStats(): DistributorDashboardStats {
    return {
      activeDealers: 0,
      totalKeys: 0,
      activeSubscriptions: 0,
      monthlyRevenue: 0,
      recentActions: [],
      activeAlerts: [],
      salesData: { labels: [], sales: [], revenue: [] },
      licenseData: { labels: [], data: [] }
    };
  }
}
