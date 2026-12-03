import { Component, EventEmitter, OnInit, Output, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { map, take } from 'rxjs';
import { AuthService } from '../../../auth/services/auth.service';
import { ToastService } from '../../../shared/services/toast.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

@Component({
  selector: 'app-dealer-navbar',
  standalone: false,
  templateUrl: './dealer-navbar.component.html',
  styleUrl: './dealer-navbar.component.scss'
})
export class DealerNavbarComponent implements OnInit {
  @Output() menuToggle = new EventEmitter<void>();

  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly http = inject(HttpClient);
  private readonly toastService = inject(ToastService);

  dealerCode: string | null = null;
  dealerCompanyName: string | null = null;
  referralCode: string | null = null;
  codeCopied = false;
  profileDropdownOpen = false;

  readonly isAuthenticated$ = this.authService.isAuthenticated$;
  readonly currentUserEmail$ = this.authService.currentUserEmail$;
  readonly displayName$ = this.currentUserEmail$.pipe(
    map(email => this.extractName(email))
  );
  readonly userInitials$ = this.currentUserEmail$.pipe(
    map(email => this.extractInitials(this.extractName(email)))
  );

  ngOnInit(): void {
    this.referralCode = this.authService.getInviteCode() ?? null;
    const dealerId = this.authService.getDealerId();
    if (dealerId) {
      this.http.get<{ dealerId?: string; dealerCompanyName?: string }>(`${API_BASE_URL}/Dealer/${dealerId}`)
        .pipe(take(1))
        .subscribe({
          next: (dealer) => {
            this.dealerCode = dealer.dealerId ?? null;
            this.dealerCompanyName = dealer.dealerCompanyName ?? null;
          },
          error: () => { this.dealerCode = null; this.dealerCompanyName = null; }
        });
    }
  }

  shareCode(): void {
    if (!this.referralCode) return;

    const code = this.referralCode;
    const text = `🎉 Join Interface 360° and simplify your billing!\n\nUse my invite code: *${code}*\n\n📲 Download now:\n▶ Android: https://play.google.com/store/apps/details?id=com.cydez.interface360&referrer=${code}\n🍎 iOS: https://apps.apple.com/app/interface-360/id0000000000?referrer=${code}`;

    if (navigator.share) {
      navigator.share({ title: 'Interface 360 Invite', text }).catch(() => {});
    } else {
      navigator.clipboard.writeText(text).then(() => {
        this.codeCopied = true;
        this.toastService.success('Share message copied!');
        setTimeout(() => this.codeCopied = false, 2000);
      });
    }
  }

  logout(): void {
    this.toastService.confirm('Are you sure you want to logout?', () => {
      this.authService.logout().pipe(take(1)).subscribe({
        next: () => this.router.navigate(['/auth/login']),
        error: () => this.router.navigate(['/auth/login'])
      });
    });
  }

  toggleProfileDropdown(): void {
    this.profileDropdownOpen = !this.profileDropdownOpen;
  }

  private extractName(email?: string | null): string {
    if (!email) {
      return 'Dealer Partner';
    }
    const localPart = email.split('@')[0] ?? '';
    if (!localPart) {
      return 'Dealer Partner';
    }
    const cleaned = localPart.replace(/[._]/g, ' ').trim();
    return cleaned
      .split(' ')
      .filter(Boolean)
      .map(part => part.charAt(0).toUpperCase() + part.slice(1))
      .join(' ');
  }

  private extractInitials(name: string): string {
    if (!name) {
      return 'DP';
    }
    const initials = name
      .split(' ')
      .filter(Boolean)
      .map(part => part.charAt(0))
      .slice(0, 2)
      .join('');
    return initials ? initials.toUpperCase() : 'DP';
  }
}
