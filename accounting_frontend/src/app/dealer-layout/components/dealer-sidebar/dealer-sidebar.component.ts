import { Component, EventEmitter, Input, OnInit, Output, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { take } from 'rxjs';
import { BrandingService } from '../../../shared/services/branding.service';
import { AuthService } from '../../../auth/services/auth.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

@Component({
  selector: 'app-dealer-sidebar',
  standalone: false,
  templateUrl: './dealer-sidebar.component.html',
  styleUrls: ['./dealer-sidebar.component.scss']
})
export class DealerSidebarComponent implements OnInit {
  @Input() isOpen = false;
  @Output() closeSidebar = new EventEmitter<void>();

  keyManagementOpen = false;
  dealerCompanyName: string | null = null;

  private readonly http = inject(HttpClient);
  private readonly authService = inject(AuthService);

  constructor(public brandingService: BrandingService) {}

  ngOnInit(): void {
    const dealerId = this.authService.getDealerId();
    if (dealerId) {
      this.http.get<{ dealerCompanyName?: string }>(`${API_BASE_URL}/Dealer/${dealerId}`)
        .pipe(take(1))
        .subscribe({
          next: (d) => this.dealerCompanyName = d.dealerCompanyName ?? null,
          error: () => {}
        });
    }
  }

  toggleKeyManagement(): void {
    this.keyManagementOpen = !this.keyManagementOpen;
  }
}
