import { Component, DestroyRef, inject } from '@angular/core';
import { FormBuilder, ValidatorFn, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { AuthService } from '../../services/auth.service';
import { BrandingService } from '../../../shared/services/branding.service';

import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-register',
  standalone: false,
  templateUrl: './register.component.html',
  styleUrl: './register.component.scss'
})
export class RegisterComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  readonly brandingService = inject(BrandingService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  private readonly toastService = inject(ToastService);

  readonly registerForm = this.fb.nonNullable.group({
    fullName: ['', [Validators.required, Validators.minLength(2)]],
    phone: ['', [Validators.required, Validators.pattern(/^\d{10}$/)]],
    state: ['', [Validators.required]],
    email: ['', [Validators.required, Validators.email]],
    otp: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]],
    storeName: [''],
    storeLocation: ['', [Validators.required]],
    referralCode: [''],
    password: ['', [Validators.required, Validators.minLength(6)]],
    confirmPassword: ['', [Validators.required]]
  }, { validators: this.matchPasswordsValidator() });

  isSubmitting = false;
  isSendingOtp = false;
  otpSent = false;
  otpCountdown = 0;
  apiError = '';
  apiSuccess = '';
  otpMessage = '';
  showPassword = false;
  showConfirmPassword = false;

  private countdownInterval: ReturnType<typeof setInterval> | null = null;

  sendOtp(): void {
    const email = this.registerForm.controls.email.value;
    const phone = this.registerForm.controls.phone.value;
    const fullName = this.registerForm.controls.fullName.value;

    if (!email || this.registerForm.controls.email.invalid) {
      this.registerForm.controls.email.markAsTouched();
      return;
    }
    if (!phone || this.registerForm.controls.phone.invalid) {
      this.registerForm.controls.phone.markAsTouched();
      return;
    }

    this.isSendingOtp = true;
    this.otpMessage = '';
    this.apiError = '';

    this.authService.sendOtp(email, phone, fullName)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.isSendingOtp = false)
      )
      .subscribe({
        next: response => {
          this.otpSent = true;
          this.otpMessage = response.message ?? 'OTP sent successfully to your WhatsApp.';
          this.startCountdown();
        },
        error: error => {
          this.apiError = getApiErrorMessage(error, 'Failed to send OTP.');
        }
      });
  }

  private startCountdown(): void {
    this.otpCountdown = 60;
    if (this.countdownInterval) {
      clearInterval(this.countdownInterval);
    }
    this.countdownInterval = setInterval(() => {
      this.otpCountdown--;
      if (this.otpCountdown <= 0 && this.countdownInterval) {
        clearInterval(this.countdownInterval);
        this.countdownInterval = null;
      }
    }, 1000);
  }

  submit(): void {
    if (this.registerForm.invalid) {
      this.registerForm.markAllAsTouched();
      return;
    }

    if (!this.otpSent) {
      this.apiError = 'Please verify your phone with OTP first.';
      return;
    }

    this.isSubmitting = true;
    this.apiError = '';
    this.apiSuccess = '';

    const formValue = this.registerForm.getRawValue();

    // Build FormData for multipart/form-data submission
    const formData = new FormData();
    formData.append('FullName', formValue.fullName);
    formData.append('Phone', formValue.phone);
    formData.append('State', formValue.state);
    formData.append('Email', formValue.email);
    formData.append('Otp', formValue.otp);
    formData.append('Role', 'Administrator');
    formData.append('Password', formValue.password);
    formData.append('ConfirmPassword', formValue.confirmPassword);
    if (formValue.storeName) {
      formData.append('StoreName', formValue.storeName);
    }
    if (formValue.referralCode) {
      formData.append('ReferralCode', formValue.referralCode);
    }
    // Branch data - storeLocation is branch name, state goes to branch state
    formData.append('Branches[0].BranchName', formValue.storeLocation);
    formData.append('Branches[0].State', formValue.state);

    this.authService
      .createUserAndStore(formData)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => (this.isSubmitting = false))
      )
      .subscribe({
        next: response => {
          this.apiSuccess = response.message ?? 'Account created successfully.';
          this.registerForm.reset();
          this.otpSent = false;
          this.router.navigate(['/auth/login']);
        },
        error: error => {
          // Try to extract backend message
          const backendMsg = error?.error?.message || error?.message;
          if (backendMsg === 'This phone number is already registered.') {
            this.toastService.error(backendMsg);
          } else {
            this.apiError = getApiErrorMessage(error, 'Unable to create the account.');
          }
        }
      });
  }

  private matchPasswordsValidator(): ValidatorFn {
    return group => {
      const password = group.get('password');
      const confirm = group.get('confirmPassword');

      if (!password || !confirm) {
        return null;
      }

      if (confirm.value && password.value !== confirm.value) {
        confirm.setErrors({ ...(confirm.errors ?? {}), mismatch: true });
      } else {
        if (confirm.errors) {
          const { mismatch, ...rest } = confirm.errors;
          confirm.setErrors(Object.keys(rest).length ? rest : null);
        }
      }

      return null;
    };
  }

}
