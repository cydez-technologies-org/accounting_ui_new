import { Component, inject, HostListener, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, NavigationEnd } from '@angular/router';
import { ThemeService, ThemeColor } from '../../services/theme.service';
import { Subscription } from 'rxjs';
import { filter } from 'rxjs/operators';

@Component({
  selector: 'app-theme-toggle',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './theme-toggle.component.html',
  styleUrls: ['./theme-toggle.component.scss']
})
export class ThemeToggleComponent implements OnInit, OnDestroy {
  readonly themeService = inject(ThemeService);
  private router = inject(Router);
  private routerSub!: Subscription;

  isOpen = false;
  isVisible = true;

  // Hide on auth pages (login, register, onboarding, etc.)
  private hiddenRoutes = ['/auth', '/login', '/register', '/onboarding'];

  ngOnInit() {
    this.checkRoute(this.router.url);
    this.routerSub = this.router.events.pipe(
      filter(e => e instanceof NavigationEnd)
    ).subscribe((e: any) => this.checkRoute(e.urlAfterRedirects || e.url));
  }

  ngOnDestroy() {
    this.routerSub?.unsubscribe();
  }

  private checkRoute(url: string) {
    this.isVisible = !this.hiddenRoutes.some(r => url.startsWith(r));
  }

  themes: { name: ThemeColor; label: string; colors: string[] }[] = [
    { name: 'blue', label: 'Black', colors: ['#000', '#1e293b', '#f0f4ff'] },
    { name: 'purple', label: 'Red', colors: ['#e7585b', '#1e1533', '#f5f0ff'] },
    { name: 'green', label: 'Green', colors: ['#44938e', '#0f2a1f', '#f0fdf4'] }
  ];

  toggle(): void {
    this.isOpen = !this.isOpen;
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    const target = event.target as HTMLElement;
    if (!target.closest('.theme-toggle-wrapper')) {
      this.isOpen = false;
    }
  }
}
