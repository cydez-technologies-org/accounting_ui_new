import { Component, DestroyRef, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { AuthService } from '../../services/auth.service';
import { BrandingService } from '../../../shared/services/branding.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ModuleService } from '../../../shared/services/module.service';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-login',
  standalone: false,
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss'
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  readonly brandingService = inject(BrandingService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly moduleService = inject(ModuleService);
  private readonly toastService = inject(ToastService);

  readonly loginForm = this.fb.nonNullable.group({
    phoneNumber: ['', [Validators.required, Validators.pattern(/^[0-9]{10}$/)]],
    password: ['', [Validators.required, Validators.minLength(6)]],
    rememberMe: [false]
  });

  isSubmitting = false;
  showPassword = false;
  apiError = '';
  apiSuccess = '';

  submit(): void {
    if (this.loginForm.invalid) {
      this.loginForm.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.apiError = '';
    this.apiSuccess = '';

    this.authService
      .login(this.loginForm.getRawValue())
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => (this.isSubmitting = false))
      )
      .subscribe({
        next: response => {
          this.apiSuccess = response.message ?? 'Logged in successfully';
          
          // Store branding from login response
          this.brandingService.setBranding(response.companyName, response.logoUrl);
          
          const userRole = this.authService.getUserRole();
          const roleLower = (userRole || '').toLowerCase();
          console.log('🔑 User role from token:', userRole);

          if (roleLower === 'distributor') {
            this.router.navigate(['/distributor/dashboard']);
          } else if (roleLower === 'dealer') {
            this.router.navigate(['/dealer/dashboard']);
          } else if (roleLower === 'superadmin' || roleLower === 'super admin' || roleLower === 'super_admin') {
            this.router.navigate(['/superadmin/dashboard']);
          } else {
            // Check if the user already has a module assigned
            this.moduleService.getUserModules()
              .pipe(takeUntilDestroyed(this.destroyRef))
              .subscribe({
                next: userModules => {
                  if (userModules.length > 0) {
                    // Module already selected — cache it and go straight to app
                    this.moduleService.setModuleName(userModules[0].moduleName);
                    this.router.navigate(['/app']);
                  } else {
                    // No module selected yet — show selection screen
                    this.router.navigate(['/auth/module-select']);
                  }
                },
                error: () => {
                  // On API failure, fall back to module selection
                  this.router.navigate(['/auth/module-select']);
                }
              });
          }
        },
        error: error => {
          if (error?.status === 0) {
            if (!navigator.onLine) {
              this.toastService.error('No internet connection. Please check your network and try again.');
            } else {
              this.toastService.error('Unable to reach the server. Please try again later.');
            }
          } else {
            this.apiError = getApiErrorMessage(error, 'Unable to sign you in.');
          }
        }
      });
  }
}
