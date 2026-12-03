import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable, forkJoin, of } from 'rxjs';
import { map, catchError } from 'rxjs/operators';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const API_BASE = API_BASE_URL;

interface DashboardStats {
  todaysSales: number;
  yesterdaysSales: number;
  totalOrders: number;
  totalInvoices: number;
  availableStockItems: number;
  recentTransactions: Transaction[];
  topSellingItems: TopItem[];
}

interface Transaction {
  id?: number | string;
  name: string;
  type: string;
  amount: number;
  isPositive: boolean;
  timeAgo: string;
}

interface TopItem {
  name: string;
  quantity: number;
  amount: number;
}

@Injectable({
  providedIn: 'root'
})
export class DashboardService {
  private readonly http = inject(HttpClient);

  getDashboardStats(branchId?: number | null): Observable<DashboardStats> {
    return forkJoin([
      this.getInvoices(branchId),
      this.getCustomers(),
      this.getPurchases()
    ]).pipe(
      map(([invoices, customers, purchases]) => {
        return {
          todaysSales: this.calculateTodaysSales(invoices),
          yesterdaysSales: this.calculateYesterdaysSales(invoices),
          totalOrders: invoices.length,
          totalInvoices: invoices.length,
          availableStockItems: 0,
          recentTransactions: this.getRecentTransactions(invoices, purchases),
          topSellingItems: this.getTopSellingItems(invoices)
        };
      }),
      catchError(error => {
        console.error('Error fetching dashboard stats:', error);
        return of(this.getEmptyStats());
      })
    );
  }

  private getInvoices(branchId?: number | null): Observable<any[]> {
    const params: string[] = [];
    if (branchId != null) {
      params.push(`branchId=${branchId}`);
    }
    const query = params.length ? `?${params.join('&')}` : '';
    return this.http.get<any[]>(`${API_BASE}/Invoice${query}`)
      .pipe(
        catchError(() => of([]))
      );
  }

  private getCustomers(): Observable<any[]> {
    return this.http.get<any[]>(`${API_BASE}/customer`)
      .pipe(
        catchError(() => of([]))
      );
  }

  private getPurchases(): Observable<any[]> {
    return this.http.get<any>(`${API_BASE}/purchase`)
      .pipe(
        map((res: any) => res?.data ?? (Array.isArray(res) ? res : [])),
        catchError(() => of([]))
      );
  }

  private calculateTodaysSales(invoices: any[]): number {
    const now = new Date();
    const todayStr = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    return invoices
      .filter(inv => {
        const dateStr = inv.date || inv.invoiceDate || '';
        return dateStr.substring(0, 10) === todayStr;
      })
      .reduce((sum, inv) => sum + (inv.totalAmount || inv.grandTotal || 0), 0);
  }

  private calculateYesterdaysSales(invoices: any[]): number {
    const yesterday = new Date();
    yesterday.setDate(yesterday.getDate() - 1);
    const yStr = `${yesterday.getFullYear()}-${String(yesterday.getMonth() + 1).padStart(2, '0')}-${String(yesterday.getDate()).padStart(2, '0')}`;
    return invoices
      .filter(inv => {
        const dateStr = inv.date || inv.invoiceDate || '';
        return dateStr.substring(0, 10) === yStr;
      })
      .reduce((sum, inv) => sum + (inv.totalAmount || inv.grandTotal || 0), 0);
  }

  private getRecentTransactions(invoices: any[], purchases: any[]): Transaction[] {
    const combined: { date: Date; tx: Transaction }[] = [];

    invoices.forEach(inv => {
      const sortDate = inv.createdAt || inv.date || inv.invoiceDate;
      const displayDate = inv.date || inv.invoiceDate || inv.createdAt;
      combined.push({
        date: sortDate ? new Date(sortDate) : new Date(0),
        tx: {
          id: inv.invoiceNumber || inv.invoiceNo || inv.id,
          name: inv.customerName || 'Customer',
          type: inv.invoiceType || 'Sale',
          amount: inv.totalAmount || inv.grandTotal || 0,
          isPositive: true,
          timeAgo: this.getTimeAgo(displayDate)
        }
      });
    });

    purchases.forEach(pur => {
      const sortDate = pur.createdDate || pur.invoiceDate || pur.purchaseDate;
      const displayDate = pur.invoiceDate || pur.purchaseDate || pur.createdDate;
      combined.push({
        date: sortDate ? new Date(sortDate) : new Date(0),
        tx: {
          id: pur.purchaseNo || pur.invoiceNumber || pur.id,
          name: pur.vendorName || 'Vendor',
          type: 'Purchase',
          amount: pur.grandTotal || pur.finalGrandTotal || pur.totalAmount || 0,
          isPositive: false,
          timeAgo: this.getTimeAgo(displayDate)
        }
      });
    });

    combined.sort((a, b) => b.date.getTime() - a.date.getTime());
    return combined.slice(0, 5).map(c => c.tx);
  }

  private getTopSellingItems(invoices: any[]): TopItem[] {
    const itemMap = new Map<string, { quantity: number; amount: number }>();

    invoices.forEach(inv => {
      if (inv.items && Array.isArray(inv.items)) {
        inv.items.forEach((item: any) => {
          const key = item.itemName || item.name;
          const existing = itemMap.get(key) || { quantity: 0, amount: 0 };
          existing.quantity += item.quantity || 0;
          existing.amount += item.totalAmount || (item.quantity * item.rate) || 0;
          itemMap.set(key, existing);
        });
      }
    });

    return Array.from(itemMap.entries())
      .map(([name, data]) => ({
        name,
        quantity: data.quantity,
        amount: Math.round(data.amount)
      }))
      .sort((a, b) => b.amount - a.amount)
      .slice(0, 4);
  }

  private getTimeAgo(dateString: string): string {
    if (!dateString) return '0 min ago';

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

  private getEmptyStats(): DashboardStats {
    return {
      todaysSales: 0,
      yesterdaysSales: 0,
      totalOrders: 0,
      totalInvoices: 0,
      availableStockItems: 0,
      recentTransactions: [],
      topSellingItems: []
    };
  }
}
