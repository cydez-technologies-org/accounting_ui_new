import { Component } from '@angular/core';

@Component({
  selector: 'app-dealer-layout',
  standalone: false,
  templateUrl: './dealer-layout.component.html',
  styleUrls: ['./dealer-layout.component.scss']
})
export class DealerLayoutComponent {
  isSidebarOpen = false;

  toggleSidebar(): void {
    this.isSidebarOpen = !this.isSidebarOpen;
  }

  closeSidebar(): void {
    this.isSidebarOpen = false;
  }
}
