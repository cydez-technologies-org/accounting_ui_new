import { Component, EventEmitter, Input, Output, ViewEncapsulation, inject } from '@angular/core';
import { Router } from '@angular/router';
import { take } from 'rxjs';
import { AuthService } from '../../../auth/services/auth.service';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-navbar',
  standalone: false,
  templateUrl: './navbar.component.html',
  styleUrls: ['./navbar.component.scss'],
  encapsulation: ViewEncapsulation.None
})
export class NavbarComponent {
  @Input() variant: 'default' | 'dealer' = 'default';
  @Input() isSidebarCollapsed = false;
  @Output() menuToggle = new EventEmitter<void>();
  @Output() expandSidebar = new EventEmitter<void>();

  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);

  readonly isAuthenticated$ = this.authService.isAuthenticated$;
  readonly currentUserEmail$ = this.authService.currentUserEmail$;

  profileDropdownOpen = false;

  get isDealer(): boolean {
    return this.variant === 'dealer';
  }

  get isAdminOrManager(): boolean {
    const role = this.authService.getUserRole();
    return role === 'Administrator' || role === 'Manager';
  }

  get displayName(): string {
    const fullName = this.authService.getFullName();
    if (fullName) return fullName;
    const email = this.authService.currentUserEmail;
    if (!email) return 'Admin';
    const name = email.split('@')[0];
    return name.charAt(0).toUpperCase() + name.slice(1);
  }

  toggleProfileDropdown(event: MouseEvent): void {
    event.stopPropagation();
    this.profileDropdownOpen = !this.profileDropdownOpen;
    console.log('Dropdown toggled:', this.profileDropdownOpen);
  }

  closeDropdown(): void {
    this.profileDropdownOpen = false;
  }

  logout(): void {
    this.closeDropdown();
    this.toastService.confirm('Are you sure you want to logout?', () => {
      this.authService.logout().pipe(take(1)).subscribe({
        next: () => this.router.navigate(['/auth/login']),
        error: () => this.router.navigate(['/auth/login'])
      });
    });
  }
}
