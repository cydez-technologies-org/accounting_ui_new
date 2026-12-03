import { Component, OnInit, OnDestroy, inject } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { ProfileService, UserProfile } from '../../services/profile.service';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-profile',
  standalone: false,
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss'
})
export class ProfileComponent implements OnInit, OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly profileService = inject(ProfileService);
  private readonly toast = inject(ToastService);
  private readonly destroy$ = new Subject<void>();

  profile: UserProfile | null = null;
  loading = true;
  isEditing = false;
  saving = false;

  editForm!: FormGroup;
  passwordForm!: FormGroup;
  showPasswordModal = false;
  passwordSaving = false;
  showCurrentPw = false;
  showNewPw = false;
  showConfirmPw = false;
  passwordError = '';

  ngOnInit(): void {
    this.editForm = this.fb.group({
      fullName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(100)]],
      phone: ['']
    });

    this.passwordForm = this.fb.group({
      currentPassword: ['', Validators.required],
      newPassword: ['', [Validators.required, Validators.minLength(6)]],
      confirmPassword: ['', Validators.required]
    });

    this.loadProfile();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadProfile(): void {
    this.loading = true;
    this.profileService.getProfile().pipe(takeUntil(this.destroy$)).subscribe({
      next: (data) => {
        this.profile = data;
        this.editForm.patchValue({
          fullName: data.fullName,
          phone: data.phone || ''
        });
        this.loading = false;
      },
      error: (err) => {
        this.toast.error(getApiErrorMessage(err, 'Failed to load profile'));
        this.loading = false;
      }
    });
  }

  get initials(): string {
    if (!this.profile?.fullName) return '?';
    return this.profile.fullName
      .split(' ')
      .map(n => n[0])
      .join('')
      .toUpperCase()
      .substring(0, 2);
  }

  get branchNames(): string {
    if (!this.profile?.branches || this.profile.branches.length === 0) return '—';
    return this.profile.branches.map(b => b.name).join(', ');
  }

  toggleEdit(): void {
    if (!this.isEditing && this.profile) {
      this.editForm.patchValue({
        fullName: this.profile.fullName,
        phone: this.profile.phone || ''
      });
    }
    this.isEditing = !this.isEditing;
  }

  saveProfile(): void {
    if (this.editForm.invalid) return;
    this.saving = true;

    const dto = {
      fullName: this.editForm.value.fullName.trim(),
      phone: this.editForm.value.phone?.trim() || null
    };

    this.profileService.updateProfile(dto).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.toast.success('Profile updated successfully');
        this.saving = false;
        this.isEditing = false;
        this.loadProfile();
      },
      error: (err) => {
        this.toast.error(getApiErrorMessage(err, 'Failed to update profile'));
        this.saving = false;
      }
    });
  }

  openPasswordModal(): void {
    this.passwordForm.reset();
    this.showCurrentPw = false;
    this.showNewPw = false;
    this.showConfirmPw = false;
    this.passwordError = '';
    this.showPasswordModal = true;
  }

  closePasswordModal(): void {
    this.showPasswordModal = false;
    this.passwordError = '';
    this.passwordForm.reset();
  }

  changePassword(): void {
    if (this.passwordForm.invalid) return;

    const { newPassword, confirmPassword } = this.passwordForm.value;
    if (newPassword !== confirmPassword) {
      this.passwordError = 'New password and confirmation do not match';
      this.toast.error('New password and confirmation do not match');
      return;
    }

    this.passwordSaving = true;
    this.passwordError = '';

    this.profileService.changePassword(this.passwordForm.value).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.toast.success('Password changed successfully');
        this.passwordSaving = false;
        this.closePasswordModal();
      },
      error: (err) => {
        this.passwordError = getApiErrorMessage(err, 'Failed to change password');
        this.toast.error(this.passwordError);
        this.passwordSaving = false;
      }
    });
  }

  goToPlans(): void {
    this.router.navigate(['/app/profile/plans']);
  }

  goToReferral(): void {
    this.router.navigate(['/app/profile/referral']);
  }
}
