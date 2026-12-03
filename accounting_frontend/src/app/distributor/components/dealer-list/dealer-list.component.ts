import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, ActivatedRoute } from '@angular/router';
import { HttpClientModule } from '@angular/common/http';
import { take } from 'rxjs';
import { DealerService, Dealer } from '../../services/dealer.service';
import { AuthService } from '../../../auth/services/auth.service';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-dealer-list',
  standalone: true,
  imports: [CommonModule, FormsModule, HttpClientModule],
  providers: [DealerService],
  templateUrl: './dealer-list.component.html',
  styleUrls: ['./dealer-list.component.scss']
})
export class DealerListComponent implements OnInit {
  showModal = false;
  isEditMode = false;
  currentDealer!: Dealer;
  searchTerm = '';
  filterStatus = '';
  filteredDealers: Dealer[] = [];
  openMenuId: string | null = null;
  dealers: Dealer[] = [];
  loading = false;
  selectAllChecked = false;

  private distributorId: number;

  constructor(
    private router: Router,
    private route: ActivatedRoute,
    private dealerService: DealerService,
    private authService: AuthService,
    private toastService: ToastService
  ) {
    this.currentDealer = this.getEmptyDealer();
    this.distributorId = this.authService.getDistributorId() ?? 0;
  }

  goToDealerDetail(dealerId: number | undefined): void {
    if (dealerId) {
      this.router.navigate(['/distributor/dashboard/impersonate', dealerId]);
    }
  }

  ngOnInit(): void {
    this.clearCorruptedTokens();
    this.loadDealersFromAPI();
    
    // Check if coming from quick action to add dealer
    this.route.queryParams.subscribe(params => {
      if (params['mode'] === 'add') {
        this.openAddDealerForm();
      }
    });
  }

  private openAddDealerForm(): void {
    this.isEditMode = false;
    this.currentDealer = this.getEmptyDealer();
    this.showModal = true;
  }

  private clearCorruptedTokens(): void {
    // Check both token locations used by auth service
    const token = localStorage.getItem('billing.auth.token') || 
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    
    console.log('🔍 Checking token on component init:', token ? 'Present' : 'Missing');
    
    // Only clear if token is actually corrupted, not just missing from wrong location
    if (token && (token === 'null' || token === 'undefined')) {
      console.log('🧹 Clearing corrupted localStorage...');
      localStorage.clear();
      sessionStorage.clear();
      window.location.href = '/auth/login';
      return;
    }
  }

  loadDealersFromAPI(): void {
    this.loading = true;
    const dealers$ = this.distributorId
      ? this.dealerService.getDealersByDistributor(this.distributorId)
      : this.dealerService.getAllDealers();
    dealers$.subscribe({
      next: (dealers) => {
        this.dealers = dealers.map(d => ({
          ...d,
          dealerId: d.dealerId || `DLR-${d.id}`,
          isSelected: false
        }));
        console.log('✅ Loaded dealers from API:', this.dealers.length);
        this.applyFilters();
        this.loading = false;
      },
      error: (error) => {
        console.error('❌ Error loading dealers from API:', error);
        // Fallback to localStorage if API fails
        this.loadDealersFromStorage();
        this.loading = false;
      }
    });
  }

  loadDealersFromStorage(): void {
    const storedDealers = localStorage.getItem('dealers');
    if (storedDealers) {
      try {
        this.dealers = JSON.parse(storedDealers).map((d: Dealer) => ({
          ...d,
          isSelected: false
        }));
        console.log('✅ Loaded dealers from localStorage:', this.dealers.length);
        this.applyFilters();
      } catch (error) {
        console.error('❌ Error loading dealers from storage:', error);
      }
    }
  }

  saveDealersToStorage(): void {
    try {
      localStorage.setItem('dealers', JSON.stringify(this.dealers));
      console.log('💾 Dealers saved to localStorage:', this.dealers.length);
    } catch (error) {
      console.error('❌ Error saving dealers to storage:', error);
    }
  }

  applyFilters(): void {
    this.filteredDealers = this.dealers.filter(dealer => {
      const dealerIdStr = dealer.dealerId || dealer.id?.toString() || '';
      const matchesSearch = !this.searchTerm || 
        dealer.dealerCompanyName.toLowerCase().includes(this.searchTerm.toLowerCase()) ||
        dealerIdStr.toLowerCase().includes(this.searchTerm.toLowerCase()) ||
        dealer.region.toLowerCase().includes(this.searchTerm.toLowerCase()) ||
        (dealer.email && dealer.email.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (dealer.phoneNumber && dealer.phoneNumber.toLowerCase().includes(this.searchTerm.toLowerCase()));
      
      const matchesStatus = !this.filterStatus || dealer.status.toLowerCase() === this.filterStatus.toLowerCase();
      
      return matchesSearch && matchesStatus;
    });
  }

  onSearch(): void {
    this.applyFilters();
    // Reset select all when search changes
    this.selectAllChecked = false;
  }

  toggleDealer(dealerId: number | string | undefined): void {
    const dealer = this.dealers.find(d => (d.id === dealerId || d.dealerId === dealerId));
    if (dealer) {
      dealer.isSelected = !dealer.isSelected;
    }
    this.updateSelectAllState();
  }

  toggleSelectAll(): void {
    this.selectAllChecked = !this.selectAllChecked;
    this.filteredDealers.forEach(dealer => {
      dealer.isSelected = this.selectAllChecked;
    });
  }

  private updateSelectAllState(): void {
    if (this.filteredDealers.length === 0) {
      this.selectAllChecked = false;
      return;
    }
    this.selectAllChecked = this.filteredDealers.every(d => d.isSelected);
  }

  get selectedDealerCount(): number {
    return this.dealers.filter(d => d.isSelected).length;
  }

  get hasSelectedDealers(): boolean {
    return this.selectedDealerCount > 0;
  }

  exportDealers(): void {
    // Get selected dealers from all dealers (not just filtered)
    const selectedDealers = this.dealers.filter(d => d.isSelected);
    const dealersToExport = selectedDealers.length > 0 ? selectedDealers : this.filteredDealers;

    if (dealersToExport.length === 0) {
      alert('No dealers to export');
      return;
    }

    // Prepare CSV headers
    const headers = ['Dealer ID', 'Company Name', 'Email', 'Phone', 'Address', 'Region', 'Status', 'Billex Licenses'];
    
    // Prepare CSV rows
    const rows = dealersToExport.map(dealer => [
      dealer.dealerId || dealer.id || '',
      dealer.dealerCompanyName || '',
      dealer.email || '',
      dealer.phoneNumber || '',
      dealer.dealerAddress || '',
      dealer.region || '',
      dealer.status || '',
      dealer.billexLicenses || 0
    ]);

    // Create CSV content
    const csvContent = [
      headers.join(','),
      ...rows.map(row => row.map(cell => `"${String(cell).replace(/"/g, '""')}"`).join(','))
    ].join('\n');

    // Create blob and download
    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const link = document.createElement('a');
    const url = URL.createObjectURL(blob);
    
    link.setAttribute('href', url);
    link.setAttribute('download', `dealers-export-${new Date().toISOString().split('T')[0]}.csv`);
    link.style.visibility = 'hidden';
    
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    
    console.log('✅ Exported', dealersToExport.length, 'dealers to CSV');
  }

  getEmptyDealer(): Dealer {
    return {
      dealerCompanyName: '',
      dealerAddress: '',
      email: '',
      phoneNumber: '',
      region: '',
      status: 'Active',
      billexLicenses: 1,
      distributorId: this.authService.getDistributorId() ?? undefined
    };
  }

  addNewDealer(): void {
    this.isEditMode = false;
    this.currentDealer = this.getEmptyDealer();
    this.showModal = true;
  }

  editDealer(id: string | number | undefined): void {
    if (!id) {
      console.error('❌ No ID provided for editing');
      return;
    }
    
    console.log('📝 Edit dealer clicked with ID:', id, 'Type:', typeof id);
    
    // Ensure we have a numeric ID
    const numericId = typeof id === 'number' ? id : parseInt(id.toString());
    
    if (isNaN(numericId)) {
      console.error('❌ Invalid ID:', id);
      alert('Invalid dealer ID');
      return;
    }
    
    // Find dealer in local array
    const dealer = this.dealers.find(d => d.id === numericId);
    
    if (dealer) {
      console.log('✅ Dealer found in cache:', dealer);
      this.isEditMode = true;
      this.currentDealer = { ...dealer };
      this.showModal = true;
    } else {
      console.log('⚠️ Dealer not in cache, fetching from API...');
      this.dealerService.getDealerById(numericId).subscribe({
        next: (dealer) => {
          console.log('✅ Dealer fetched from API:', dealer);
          this.isEditMode = true;
          this.currentDealer = { ...dealer };
          this.showModal = true;
        },
        error: (error) => {
          console.error('❌ Error fetching dealer:', error);
          console.error('❌ Status:', error.status);
          console.error('❌ Error message:', error.message);
          alert(`Failed to load dealer details: ${error.message}`);
        }
      });
    }
  }

  deleteDealer(id: string | number | undefined): void {
    if (!id) {
      console.error('❌ No ID provided for deletion');
      return;
    }
    
    console.log('🗑️ Delete dealer clicked with ID:', id, 'Type:', typeof id);
    
    // Ensure we have a numeric ID
    const numericId = typeof id === 'number' ? id : parseInt(id.toString());
    
    if (isNaN(numericId)) {
      console.error('❌ Invalid ID:', id);
      alert('Invalid dealer ID');
      return;
    }
    
    if (confirm('Are you sure you want to delete this dealer? This action cannot be undone.')) {
      console.log('🗑️ Deleting dealer with ID:', numericId);
      
      this.dealerService.deleteDealer(numericId).subscribe({
        next: () => {
          console.log('✅ Dealer deleted successfully via API');
          alert('Dealer deleted successfully!');
          this.loadDealersFromAPI();
        },
        error: (error) => {
          console.error('❌ Error deleting dealer:', error);
          console.error('❌ Status:', error.status);
          console.error('❌ Error message:', error.message);
          console.error('❌ Full error:', error.error);
          
          let errorMsg = 'Failed to delete dealer.';
          if (error.status === 401) {
            errorMsg = 'Authentication failed. Please login again.';
            setTimeout(() => {
              this.router.navigate(['/auth/login']);
            }, 2000);
          } else if (error.status === 404) {
            errorMsg = 'Dealer not found.';
          } else if (error.error?.message) {
            errorMsg = error.error.message;
          }
          
          alert(errorMsg);
        }
      });
    }
  }

  toggleMenu(dealerId: string | number | undefined, event: Event): void {
    event.stopPropagation();
    const id = dealerId?.toString() || '';
    console.log('Toggle menu clicked for dealer:', id);
    this.openMenuId = this.openMenuId === id ? null : id;
    console.log('Menu open for:', this.openMenuId);
  }

  isMenuOpen(dealerId: string | number | undefined): boolean {
    const id = dealerId?.toString() || '';
    return this.openMenuId === id;
  }

  closeMenu(): void {
    this.openMenuId = null;
  }

  saveDealer(): void {
    console.log('💾 Save dealer called. Mode:', this.isEditMode ? 'Edit' : 'Create');
    console.log('💾 Current dealer data:', this.currentDealer);
    
    if (this.isEditMode) {
      if (!this.currentDealer.id) {
        alert('Dealer ID is missing. Cannot update.');
        return;
      }
      
      console.log('📝 Updating dealer ID:', this.currentDealer.id);
      this.dealerService.updateDealer(this.currentDealer.id, this.currentDealer).subscribe({
        next: (response) => {
          console.log('✅ Dealer updated successfully:', response);
          alert('Dealer updated successfully!');
          this.loadDealersFromAPI();
          this.closeModal();
        },
        error: (error) => {
          console.error('❌ Error updating dealer:', error);
          console.error('❌ Status:', error.status);
          console.error('❌ Error body:', error.error);
          
          let errorMsg = 'Failed to update dealer.';
          if (error.status === 401) {
            errorMsg = 'Session expired. Please login again.';
          } else if (error.status === 400) {
            errorMsg = error.error?.message || 'Invalid dealer data.';
          } else if (error.status === 404) {
            errorMsg = 'Dealer not found.';
          } else if (error.error?.message) {
            errorMsg = error.error.message;
          }
          
          alert(errorMsg);
        }
      });
    } else {
      console.log('🚀 Creating new dealer via API...');
      console.log('📦 Dealer data being sent:', this.currentDealer);
      
      this.dealerService.createDealer(this.currentDealer).subscribe({
        next: (created) => {
          console.log('✅ Dealer created successfully:', created);
          alert(`Dealer created successfully!\n\nDealer ID: ${created.dealerId || created.id}\n\nCheck your email for login credentials.`);
          this.loadDealersFromAPI();
          this.closeModal();
        },
        error: (error) => {
          console.error('❌ Error creating dealer:', error);
          console.error('❌ HTTP Status:', error.status);
          console.error('❌ Error details:', error.error);
          
          let errorMessage = 'Failed to create dealer.';
          if (error.error && error.error.message) {
            errorMessage = error.error.message;
          } else if (error.status === 401) {
            errorMessage = 'Session expired. Redirecting to login...';
            localStorage.removeItem('billing.auth.token');
            localStorage.removeItem('token');
            sessionStorage.clear();
            setTimeout(() => {
              this.router.navigate(['/auth/login']);
            }, 1000);
          } else if (error.status === 400) {
            errorMessage = 'Invalid data. Please check all fields. ' + (error.error?.message || '');
          } else if (error.status === 0) {
            errorMessage = 'Cannot connect to server. Please check if the backend is running.';
          }
          
          alert(errorMessage);
        }
      });
    }
  }

  closeModal(): void {
    this.showModal = false;
    this.currentDealer = this.getEmptyDealer();
  }

  logout(): void {
    this.toastService.confirm('Are you sure you want to logout?', () => {
      this.authService.logout().pipe(take(1)).subscribe({
        next: () => this.router.navigate(['/auth/login']),
        error: () => this.router.navigate(['/auth/login'])
      });
    });
  }

  // --- UI helpers ---
  private avatarColors = [
    '#3b82f6','#8b5cf6','#ec4899','#f59e0b','#10b981','#06b6d4',
    '#6366f1','#ef4444','#14b8a6','#f97316','#84cc16','#a855f7',
    '#0ea5e9','#e11d48','#22c55e','#eab308'
  ];

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'active': return 'status-active';
      case 'suspended': return 'status-suspended';
      case 'inactive': return 'status-inactive';
      default: return 'status-default';
    }
  }
}
