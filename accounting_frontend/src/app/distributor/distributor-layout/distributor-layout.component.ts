import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { take } from 'rxjs';
import { AuthService } from '../../auth/services/auth.service';
import { BrandingService } from '../../shared/services/branding.service';
import { ToastService } from '../../shared/services/toast.service';

interface MenuItem {
  title: string;
  icon: string;
  route?: string;
  children?: MenuItem[];
  expandable?: boolean;
  expanded?: boolean;
  beta?: boolean;
  subItems?: { title: string; icon: string; route: string }[];
}

@Component({
  selector: 'app-distributor-layout',
  standalone: true,
  imports: [CommonModule, RouterModule],
  templateUrl: './distributor-layout.component.html',
  styleUrls: ['./distributor-layout.component.scss']
})
export class DistributorLayoutComponent implements OnInit {

  menuItems: MenuItem[] = [
    {
      title: 'OVERVIEW',
      icon: '',
      children: [
        {
          title: 'Dashboard',
          icon: 'fas fa-chart-pie',
          route: '/distributor/dashboard'
        }
      ]
    },
    {
      title: 'MANAGEMENT',
      icon: '',
      children: [
        {
          title: 'Dealers',
          icon: 'fas fa-users',
          route: '/distributor/dashboard/dealers'
        },
        {
          title: 'Customers',
          icon: 'fas fa-user-friends',
          route: '/distributor/dashboard/customers'
        },
        {
          title: 'Transactions',
          icon: 'fas fa-exchange-alt',
          route: '/distributor/transactions',
          beta: true
        },
        {
          title: 'Subscriptions',
          icon: 'fas fa-credit-card',
          route: '/distributor/dashboard/subscriptions'
        },
        {
          title: 'Plan & Pricing',
          icon: 'fas fa-tags',
          route: '/distributor/dashboard/plans'
        },
        {
          title: 'Impersonate',
          icon: 'fas fa-user-secret',
          route: '/distributor/dashboard/impersonate'
        },
        {
          title: 'Key Management',
          icon: 'fas fa-key',
          expandable: true,
          expanded: false,
          subItems: [
            { title: 'Overview', icon: 'fas fa-th-large', route: '/distributor/dashboard/key-management' },
            { title: 'Consumption Tracking', icon: 'fas fa-chart-bar', route: '/distributor/dashboard/key-management/consumption' },
            { title: 'Key Ledger', icon: 'fas fa-book', route: '/distributor/dashboard/key-management/ledger' }
          ]
        }
      ]
    },
    {
      title: 'OUTREACH',
      icon: '',
      children: [
        {
          title: 'Marketing',
          icon: 'fas fa-bullhorn',
          route: '/distributor/marketing',
          beta: true
        }
      ]
    },
    {
      title: 'SYSTEM',
      icon: '',
      children: [
        {
          title: 'Logs & Audit',
          icon: 'fas fa-file-alt',
          route: '/distributor/logs',
          beta: true
        },
        {
          title: 'Configuration',
          icon: 'fas fa-cogs',
          route: '/distributor/configuration'
        }
      ]
    }
  ];

  currentUser: any;

  private toastService: ToastService;

  constructor(
    private authService: AuthService,
    private router: Router,
    public brandingService: BrandingService,
    toastService: ToastService
  ) {
    this.toastService = toastService;
  }

  ngOnInit(): void {
    this.currentUser = this.authService.currentUserEmail;
  }

  logout(): void {
    this.toastService.confirm('Are you sure you want to logout?', () => {
      this.authService.logout().pipe(take(1)).subscribe({
        next: () => this.router.navigate(['/auth/login']),
        error: () => this.router.navigate(['/auth/login'])
      });
    });
  }

  navigateTo(route: string): void {
    if (route) {
      this.router.navigate([route]);
    }
  }

  toggleExpand(item: MenuItem): void {
    item.expanded = !item.expanded;
  }

  isSubItemActive(item: MenuItem): boolean {
    if (!item.subItems) return false;
    return item.subItems.some(sub => this.router.url.startsWith(sub.route));
  }
}