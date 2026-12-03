import { Component, EventEmitter, Input, Output, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { take } from 'rxjs';
import { AuthService } from '../../../auth/services/auth.service';
import { BrandingService } from '../../../shared/services/branding.service';
import { ToastService } from '../../../shared/services/toast.service';

interface MenuItem {
  title: string;
  icon: string;
  route?: string;
  expandable?: boolean;
  expanded?: boolean;
  subItems?: { title: string; icon: string; route: string }[];
}

interface MenuSection {
  title: string;
  children: MenuItem[];
}

@Component({
  selector: 'app-superadmin-sidebar',
  standalone: false,
  templateUrl: './superadmin-sidebar.component.html',
  styleUrls: ['./superadmin-sidebar.component.scss']
})
export class SuperadminSidebarComponent implements OnInit {
  @Input() isOpen = false;
  @Output() closeSidebar = new EventEmitter<void>();

  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  readonly brandingService = inject(BrandingService);
  private readonly toastService = inject(ToastService);

  currentUser: string | null = null;

  menuItems: MenuSection[] = [
    {
      title: 'OVERVIEW',
      children: [
        {
          title: 'Dashboard',
          icon: 'fas fa-chart-pie',
          route: '/superadmin/dashboard'
        }
      ]
    },
    {
      title: 'MANAGEMENT',
      children: [
        {
          title: 'Distributors',
          icon: 'fas fa-sitemap',
          route: '/superadmin/distributors'
        },
        {
          title: 'Customers',
          icon: 'fas fa-users',
          route: '/superadmin/customers'
        },
        {
          title: 'Issued Keys',
          icon: 'fas fa-key',
          route: '/superadmin/issued-keys'
        }
      ]
    },
    {
      title: 'INSIGHTS',
      children: [
        {
          title: 'Analytics',
          icon: 'fas fa-chart-line',
          route: '/superadmin/analytics'
        }
      ]
    },
    {
      title: 'TOOLS',
      children: [
        {
          title: 'Version Control',
          icon: 'fas fa-code-branch',
          route: '/superadmin/version-control'
        }
      ]
    }
  ];

  ngOnInit(): void {
    this.currentUser = this.authService.currentUserEmail;
  }

  navigateTo(route: string): void {
    if (route) {
      this.router.navigate([route]);
      this.closeSidebar.emit();
    }
  }

  toggleExpand(item: MenuItem): void {
    item.expanded = !item.expanded;
  }

  isSubItemActive(item: MenuItem): boolean {
    if (!item.subItems) return false;
    return item.subItems.some(sub => this.router.url.startsWith(sub.route));
  }

  logout(): void {
    this.toastService.confirm('Are you sure you want to logout?', () => {
      this.authService.logout().pipe(take(1)).subscribe({
        next: () => this.router.navigate(['/auth/login']),
        error: () => this.router.navigate(['/auth/login'])
      });
    });
  }
}
