import { Component } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { DistributorService } from '../../services/distributor.service';

@Component({
  selector: 'app-reset-password',
  standalone: false,
  templateUrl: './reset-password.component.html',
  styleUrls: ['./reset-password.component.scss']
})
export class ResetPasswordComponent {
  resetForm: FormGroup;
  loading = false;
  successMessage = '';
  errorMessage = '';
  showConfirmDialog = false;
  showNewPassword = false;
  showConfirmPassword = false;

  constructor(
    private fb: FormBuilder,
    private distributorService: DistributorService
  ) {
    this.resetForm = this.fb.group({
      newPassword: ['', [
        Validators.required,
        Validators.minLength(8),
        Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&#])[A-Za-z\d@$!%*?&#]{8,}$/)
      ]],
      confirmPassword: ['', Validators.required]
    }, { validators: this.passwordMatchValidator });
  }

  passwordMatchValidator(group: FormGroup): {[key: string]: boolean} | null {
    const newPassword = group.get('newPassword')?.value;
    const confirmPassword = group.get('confirmPassword')?.value;
    return newPassword === confirmPassword ? null : { passwordMismatch: true };
  }

  get newPassword() {
    return this.resetForm.get('newPassword');
  }

  get confirmPassword() {
    return this.resetForm.get('confirmPassword');
  }

  toggleNewPasswordVisibility(): void {
    this.showNewPassword = !this.showNewPassword;
  }

  toggleConfirmPasswordVisibility(): void {
    this.showConfirmPassword = !this.showConfirmPassword;
  }

  openConfirmDialog(): void {
    if (this.resetForm.valid) {
      this.showConfirmDialog = true;
      this.successMessage = '';
      this.errorMessage = '';
    } else {
      this.resetForm.markAllAsTouched();
    }
  }

  closeConfirmDialog(): void {
    this.showConfirmDialog = false;
  }

  confirmResetPassword(): void {
    if (!this.resetForm.valid) {
      return;
    }

    this.loading = true;
    this.errorMessage = '';
    this.successMessage = '';

    const payload = {
      newPassword: this.resetForm.value.newPassword,
      confirmPassword: this.resetForm.value.confirmPassword
    };

    this.distributorService.resetPassword(payload).subscribe({
      next: (response: any) => {
        this.loading = false;
        this.successMessage = response.message || 'Password reset successfully! Check your email for confirmation.';
        this.showConfirmDialog = false;
        this.resetForm.reset();
      },
      error: (error) => {
        this.loading = false;
        this.errorMessage = error.error?.message || error.error?.errors?.NewPassword?.[0] || 'Failed to reset password. Please try again.';
        this.showConfirmDialog = false;
      }
    });
  }
}
