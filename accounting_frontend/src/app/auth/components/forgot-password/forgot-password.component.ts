import { Component, DestroyRef, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { AuthService } from '../../services/auth.service';
import { BrandingService } from '../../../shared/services/branding.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-forgot-password',
  standalone: false,
  templateUrl: './forgot-password.component.html',
  styleUrl: './forgot-password.component.scss'
})
export class ForgotPasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  readonly brandingService = inject(BrandingService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly forgotForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]]
  });

  isSubmitting = false;
  apiError = '';
  apiSuccess = '';

  submit(): void {
    if (this.forgotForm.invalid) {
      this.forgotForm.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.apiError = '';
    this.apiSuccess = '';

    this.authService
      .forgotPassword(this.forgotForm.getRawValue())
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => (this.isSubmitting = false))
      )
      .subscribe({
        next: response => {
          this.apiSuccess = response.message ?? 'A new password will be sent to your registered email address if it exists in our system.';
          this.forgotForm.reset({ email: '' });
        },
        error: error => {
          this.apiError = getApiErrorMessage(error);
        }
      });
  }

  navigateToLogin(): void {
    this.router.navigate(['/auth/login']);
  }
}
