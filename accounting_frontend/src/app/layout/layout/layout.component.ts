import { Component, OnInit, OnDestroy } from '@angular/core';
import { Subscription } from 'rxjs';
import { SidebarService } from '../../shared/services/sidebar.service';

@Component({
  selector: 'app-layout',
  standalone: false,
  templateUrl: './layout.component.html',
  styleUrl: './layout.component.scss'
})
export class LayoutComponent implements OnInit, OnDestroy {
  isSidebarOpen = false;
  isSidebarCollapsed = false;
  private sidebarSub!: Subscription;
  private userCollapsed = false; // tracks user's manual choice

  constructor(private sidebarService: SidebarService) {}

  ngOnInit() {
    this.sidebarSub = this.sidebarService.forceCollapsed.subscribe(force => {
      if (force) {
        this.userCollapsed = this.isSidebarCollapsed; // remember state
        this.isSidebarCollapsed = true;
      } else {
        this.isSidebarCollapsed = this.userCollapsed; // restore state
      }
    });
  }

  ngOnDestroy() {
    this.sidebarSub?.unsubscribe();
  }

  toggleSidebar() {
    this.isSidebarOpen = !this.isSidebarOpen;
  }

  closeSidebar() {
    this.isSidebarOpen = false;
  }

  toggleSidebarCollapse() {
    this.isSidebarCollapsed = !this.isSidebarCollapsed;
    this.userCollapsed = this.isSidebarCollapsed;
  }
}
