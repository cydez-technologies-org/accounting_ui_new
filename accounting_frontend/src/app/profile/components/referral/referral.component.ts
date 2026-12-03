import { Component, OnInit, OnDestroy, inject } from '@angular/core';
import { Subject, takeUntil } from 'rxjs';
import { ProfileService, InviteCodeResponse } from '../../services/profile.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-referral',
  standalone: false,
  templateUrl: './referral.component.html',
  styleUrl: './referral.component.scss'
})
export class ReferralComponent implements OnInit, OnDestroy {
  private readonly profileService = inject(ProfileService);
  private readonly toast = inject(ToastService);
  private readonly destroy$ = new Subject<void>();

  data: InviteCodeResponse | null = null;
  loading = true;
  errorMessage = '';
  copied = false;

  ngOnInit(): void {
    this.loadInviteCode();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadInviteCode(): void {
    this.loading = true;
    this.profileService.getInviteCode().pipe(takeUntil(this.destroy$)).subscribe({
      next: (res) => {
        this.data = res;
        this.loading = false;
      },
      error: (err) => {
        this.errorMessage = getApiErrorMessage(err, 'Failed to load referral data');
        this.toast.error(this.errorMessage);
        this.loading = false;
      }
    });
  }

  copyCode(): void {
    if (!this.data?.inviteCode) return;
    navigator.clipboard.writeText(this.data.inviteCode).then(() => {
      this.copied = true;
      setTimeout(() => this.copied = false, 2000);
    });
  }

  shareCode(): void {
    if (!this.data?.inviteCode) return;

    const code = this.data.inviteCode;
    const registerUrl = `${window.location.origin}/auth/register?ref=${code}`;

    const text = `🎉 Join Interface 360° and simplify your billing!

Use my invite code: ${code}

🌐 Register here:
${registerUrl}`;

    if (navigator.share) {
      navigator.share({
        title: 'Interface 360 Invite',
        text: text
      }).catch(() => { });
    } else {
      navigator.clipboard.writeText(text).then(() => {
        this.copied = true;
        setTimeout(() => this.copied = false, 2000);
      });
    }
  }
  getInitials(name: string | null): string {
    if (!name) return '?';
    return name
      .split(' ')
      .map(n => n[0])
      .join('')
      .toUpperCase()
      .substring(0, 2);
  }
}
