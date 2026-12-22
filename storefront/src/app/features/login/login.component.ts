import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { ShopContextService } from '../../core/shop/shop-context.service';

type Step = 'phone' | 'code';

/**
 * `/login?next=/cart`: sign in or create an account with a phone number and a WhatsApp code.
 * New shoppers also give their name on the code step.
 */
@Component({
  selector: 'app-login',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
})
export class LoginComponent {
  protected readonly auth = inject(AuthService);
  protected readonly context = inject(ShopContextService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly step = signal<Step>('phone');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly isNewUser = signal(false);
  /** Seconds until "Send again" works. */
  protected readonly wait = signal(0);

  protected phone = '';
  protected code = '';
  protected name = '';

  private readonly phoneInput = viewChild<ElementRef<HTMLInputElement>>('phoneInput');
  private readonly codeInput = viewChild<ElementRef<HTMLInputElement>>('codeInput');
  private timer: ReturnType<typeof setInterval> | null = null;

  /** Where to go after signing in: only paths on this site. */
  private readonly next = computed(() => {
    const n = this.route.snapshot.queryParamMap.get('next') ?? '/cart';
    return n.startsWith('/') && !n.startsWith('//') ? n : '/cart';
  });

  protected readonly shownPhone = computed(() => this.step() === 'code' ? '+91 ' + this.digits(this.phone).replace(/(\d{5})(\d{5})/, '$1 $2') : '');

  constructor() {
    afterNextRender(() => {
      // Already signed in (e.g. pressed Back): carry on.
      if (this.auth.signedIn()) {
        void this.router.navigateByUrl(this.next(), { replaceUrl: true });
        return;
      }
      this.phoneInput()?.nativeElement.focus();
    });
    inject(DestroyRef).onDestroy(() => this.stopTimer());
  }

  protected phoneValid(): boolean {
    return /^[6-9]\d{9}$/.test(this.digits(this.phone));
  }

  protected codeValid(): boolean {
    return /^\d{6}$/.test(this.code.trim()) && (!this.isNewUser() || this.name.trim().length >= 2);
  }

  protected sendCode(): void {
    if (!this.phoneValid() || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.auth.requestOtp(this.digits(this.phone)).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.isNewUser.set(r.isNewUser);
        this.code = '';
        this.step.set('code');
        this.startTimer(r.resendAfterSeconds || 30);
        setTimeout(() => this.codeInput()?.nativeElement.focus());
      },
      error: (e) => {
        this.busy.set(false);
        this.error.set(this.message(e));
        if (e instanceof HttpErrorResponse && e.status === 429 && e.error?.retryAfterSeconds && this.step() === 'code') {
          this.startTimer(e.error.retryAfterSeconds);
        }
      },
    });
  }

  protected verify(): void {
    if (!this.codeValid() || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.auth.verifyOtp(this.digits(this.phone), this.code.trim(), this.isNewUser() ? this.name : undefined).subscribe({
      next: () => {
        this.busy.set(false);
        void this.router.navigateByUrl(this.next(), { replaceUrl: true });
      },
      error: (e) => {
        this.busy.set(false);
        if (e instanceof HttpErrorResponse && e.error?.needsName) this.isNewUser.set(true);
        this.error.set(this.message(e));
      },
    });
  }

  protected changeNumber(): void {
    this.step.set('phone');
    this.error.set(null);
    this.stopTimer();
    this.wait.set(0);
    setTimeout(() => this.phoneInput()?.nativeElement.focus());
  }

  /** Keep only digits in the code box and submit when all six are in. */
  protected onCode(value: string): void {
    this.code = value.replace(/\D/g, '').slice(0, 6);
    if (this.code.length === 6 && !this.isNewUser()) this.verify();
  }

  private digits(s: string): string {
    let d = s.replace(/\D/g, '');
    if (d.length === 12 && d.startsWith('91')) d = d.slice(2);
    if (d.length === 11 && d.startsWith('0')) d = d.slice(1);
    return d;
  }

  private message(e: unknown): string {
    if (e instanceof HttpErrorResponse) {
      if (e.status === 0) return "Couldn't reach the shop. Check your internet and try again.";
      const m = e.error?.message ?? e.error?.Message;
      if (typeof m === 'string' && m) return m;
    }
    return 'Something went wrong. Please try again.';
  }

  private startTimer(seconds: number): void {
    this.stopTimer();
    this.wait.set(seconds);
    this.timer = setInterval(() => {
      const left = this.wait() - 1;
      this.wait.set(Math.max(0, left));
      if (left <= 0) this.stopTimer();
    }, 1000);
  }

  private stopTimer(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
  }
}
