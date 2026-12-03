import { Component, EventEmitter, Input, Output, inject } from '@angular/core';
import { AuthService } from '../../../auth/services/auth.service';
import { BrandingService } from '../../../shared/services/branding.service';
import { ModuleService } from '../../../shared/services/module.service';

@Component({
  selector: 'app-sidebar',
  standalone: false,
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss'
})
export class SidebarComponent {
  private readonly authService = inject(AuthService);
  readonly brandingService = inject(BrandingService);
  private readonly moduleService = inject(ModuleService);
  
  @Input() isOpen = false;
  @Input() isCollapsed = false;
  @Output() closeSidebar = new EventEmitter<void>();
  @Output() toggleCollapse = new EventEmitter<void>();

  openMenu: string | null = null;
  selectedSubmenu: string | null = null;

  toggleMenu(menu: string) {
    this.openMenu = this.openMenu === menu ? null : menu;
  }

  setActive(submenu: string) {
    this.selectedSubmenu = submenu;
  }

  get isSuperAdmin(): boolean {
    return this.authService.getUserRole() === 'SuperAdmin';
  }

  get isDistributor(): boolean {
    return this.authService.getUserRole() === 'Distributor';
  }

  get isKotModule(): boolean {
    return this.moduleService.isKotModule();
  }
}
