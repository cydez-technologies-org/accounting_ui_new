import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ModuleService, ModuleDto } from '../../../shared/services/module.service';
import { BrandingService } from '../../../shared/services/branding.service';
import { AuthService } from '../../services/auth.service';

@Component({
  selector: 'app-module-select',
  standalone: false,
  templateUrl: './module-select.component.html',
  styleUrl: './module-select.component.scss'
})
export class ModuleSelectComponent implements OnInit {
  private readonly moduleService = inject(ModuleService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly brandingService = inject(BrandingService);
  private readonly authService = inject(AuthService);

  modules: ModuleDto[] = [];
  selected: ModuleDto | null = null;
  isLoading = true;
  isSubmitting = false;
  loadError = '';

  ngOnInit(): void {
    this.moduleService.getModules()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: modules => {
          this.modules = modules.filter(m => m.isActive);
          this.isLoading = false;
        },
        error: () => {
          this.loadError = 'Failed to load modules. Please refresh and try again.';
          this.isLoading = false;
        }
      });
  }

  select(module: ModuleDto): void {
    this.selected = module;
  }

  proceed(): void {
    if (!this.selected || this.isSubmitting) return;

    this.isSubmitting = true;
    const target = this.getTargetRoute();
    this.moduleService.assignModule(this.selected.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => {
          this.moduleService.setModuleName(result.moduleName);
          this.router.navigate([target]);
        },
        error: () => {
          // If already assigned or other error, still cache locally and navigate
          this.moduleService.setModuleName(this.selected!.moduleName);
          this.router.navigate([target]);
        }
      });
  }

  private getTargetRoute(): string {
    const role = (this.authService.getUserRole() || '').toLowerCase();
    if (role === 'superadmin' || role === 'super admin' || role === 'super_admin') {
      return '/superadmin/dashboard';
    }
    return '/app';
  }

  getModuleIcon(moduleName: string): 'standard' | 'kot' | 'generic' {
    const lower = moduleName.toLowerCase();
    if (lower === 'kot' || lower === 'kitchen_order_ticket') return 'kot';
    if (lower === 'standard') return 'standard';
    return 'generic';
  }
}
