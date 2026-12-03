import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  DistributorKeyService,
  ConsumptionTrackingResponse,
  ConsumptionSummary,
  DealerConsumptionBreakdown,
  CustomerConsumptionItem
} from '../../../services/distributor-key.service';
import { AuthService } from '../../../../auth/services/auth.service';
import { ExportService, ExportColumn } from '../../../../shared/services/export.service';

@Component({
  selector: 'app-consumption-tracking',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './consumption-tracking.component.html',
  styleUrls: ['./consumption-tracking.component.scss']
})
export class ConsumptionTrackingComponent implements OnInit {
  loading = false;
  errorMessage = '';
  distributorId: number;

  summary: ConsumptionSummary | null = null;
  dealerBreakdown: DealerConsumptionBreakdown[] = [];
  customerConsumption: CustomerConsumptionItem[] = [];
  filteredCustomerConsumption: CustomerConsumptionItem[] = [];

  searchTerm = '';
  filterKeyType = '';
  activeTab: 'dealers' | 'customers' = 'dealers';

  constructor(
    private keyService: DistributorKeyService,
    private authService: AuthService,
    private router: Router,
    private exportService: ExportService
  ) {
    this.distributorId = this.authService.getDistributorId() ?? 0;
  }

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.loading = true;
    this.errorMessage = '';

    this.keyService.getConsumptionTracking(this.distributorId).subscribe({
      next: (data) => {
        this.summary = data.summary;
        this.dealerBreakdown = data.dealerBreakdown;
        this.customerConsumption = data.customerConsumption;
        this.applyFilters();
        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading consumption data:', err);
        this.errorMessage = 'Failed to load consumption data.';
        this.loading = false;
      }
    });
  }

  applyFilters(): void {
    this.filteredCustomerConsumption = this.customerConsumption.filter(c => {
      const matchesSearch = !this.searchTerm ||
        c.customerName.toLowerCase().includes(this.searchTerm.toLowerCase()) ||
        c.dealerName.toLowerCase().includes(this.searchTerm.toLowerCase());
      const matchesType = !this.filterKeyType ||
        c.keyType === this.filterKeyType;
      return matchesSearch && matchesType;
    });
  }

  onSearch(): void {
    this.applyFilters();
  }

  goBack(): void {
    this.router.navigate(['/distributor/dashboard/key-management']);
  }

  getConsumptionRate(): number {
    if (!this.summary || this.summary.totalKeysIssued === 0) return 0;
    return Math.round((this.summary.totalConsumed / this.summary.totalKeysIssued) * 100);
  }

  exportToExcel(): void {
    if (this.activeTab === 'dealers') {
      const columns: ExportColumn[] = [
        { header: 'Dealer', field: 'dealerName' },
        { header: 'Total Issued', field: 'totalIssued' },
        { header: 'Commercial Issued', field: 'commercialIssued' },
        { header: 'Promotional Issued', field: 'promotionalIssued' },
        { header: 'Total Consumed', field: 'totalConsumed' },
        { header: 'Available', field: 'available' },
        { header: 'Billable Amount (₹)', field: 'billableAmount', formatter: (v: number) => `₹${(v ?? 0).toLocaleString()}` }
      ];
      this.exportService.exportToExcel(this.dealerBreakdown, {
        fileName: 'Consumption_Dealer_Breakdown',
        sheetName: 'Dealer Breakdown',
        columns
      });
    } else {
      const columns: ExportColumn[] = [
        { header: 'Customer', field: 'customerName' },
        { header: 'Dealer', field: 'dealerName' },
        { header: 'Key Code', field: 'keyCode' },
        { header: 'Key Type', field: 'keyType' },
        { header: 'Status', field: 'status' },
        { header: 'Amount', field: 'totalCost', formatter: (v: number) => `₹${(v ?? 0).toLocaleString()}` },
        { header: 'Billable', field: 'isBillable', formatter: (v: boolean) => v ? 'Yes' : 'No' },
        { header: 'Activated On', field: 'activatedAt', formatter: (v: string) => v ? new Date(v).toLocaleDateString() : '—' }
      ];
      this.exportService.exportToExcel(this.filteredCustomerConsumption, {
        fileName: 'Consumption_Customer_Details',
        sheetName: 'Customer Consumption',
        columns
      });
    }
  }
}
