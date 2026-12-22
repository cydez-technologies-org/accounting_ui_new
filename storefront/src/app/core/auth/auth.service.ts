import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, PLATFORM_ID, afterNextRender, computed, inject, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { Observable, catchError, finalize, map, shareReplay, switchMap, tap, throwError } from 'rxjs';

/** The signed-in shopper, kept in localStorage on this site. */
export interface BuyerSession {
  accessToken: string;
  refreshToken: string;
  userId: string;
  fullName: string | null;
  mobileNumber: string;
}

export interface OtpRequestResult {
  isNewUser: boolean;
  expiresInMinutes: number;
  resendAfterSeconds: number;
}

const STORAGE_KEY = 'i360-buyer';

/** Shopper endpoints that need the sign-in token (the public catalog ones don't). */
const AUTH_PREFIXES = ['/api/Buyer/profile', '/api/BuyerCart', '/api/BuyerAddress', '/api/BuyerCheckout', '/api/StorefrontCheckout'];

/**
 * Shopper sign-in with phone number + WhatsApp code (`/api/Buyer/otp/*`).
 * The same steps create the account the first time and sign in after that.
 * Empty during SSR and until the first browser render, so hydration sees the server's page.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly browser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly sessionSignal = signal<BuyerSession | null>(null);
  readonly session = this.sessionSignal.asReadonly();
  readonly signedIn = computed(() => this.sessionSignal() !== null);
  /** False until the browser has read the saved session (avoid flashing "Sign in"). */
  readonly ready = signal(false);

  private refreshing: Observable<BuyerSession> | null = null;

  constructor() {
    afterNextRender(() => {
      this.sessionSignal.set(this.read());
      this.ready.set(true);
    });
  }

  /** Send a code on WhatsApp. `isNewUser` tells the page to ask for a name. */
  requestOtp(mobileNumber: string): Observable<OtpRequestResult> {
    return this.http.post<OtpRequestResult>('/api/Buyer/otp/request', { mobileNumber });
  }

  /** Check the code; creates the account the first time (needs `fullName`). */
  verifyOtp(mobileNumber: string, otp: string, fullName?: string): Observable<BuyerSession> {
    return this.http
      .post<BuyerSession>('/api/Buyer/otp/verify', { mobileNumber, otp, fullName: fullName?.trim() || null })
      .pipe(tap((s) => this.save(s)));
  }

  /** Swap the refresh token for new tokens; signs out if that fails. Concurrent callers share one request. */
  refresh(): Observable<BuyerSession> {
    const current = this.sessionSignal();
    if (!current) return throwError(() => new Error('Not signed in'));
    this.refreshing ??= this.http.post<BuyerSession>('/api/Buyer/otp/refresh', { refreshToken: current.refreshToken }).pipe(
      tap((s) => this.save(s)),
      catchError((e) => {
        this.signOut();
        return throwError(() => e);
      }),
      finalize(() => (this.refreshing = null)),
      shareReplay(1),
    );
    return this.refreshing;
  }

  signOut(): void {
    this.sessionSignal.set(null);
    if (this.browser) {
      try {
        localStorage.removeItem(STORAGE_KEY);
      } catch {
        /* storage blocked */
      }
    }
  }

  private save(s: BuyerSession): void {
    this.sessionSignal.set(s);
    if (this.browser) {
      try {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(s));
      } catch {
        /* storage blocked: signed in for this visit only */
      }
    }
  }

  private read(): BuyerSession | null {
    if (!this.browser) return null;
    try {
      const s = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null');
      return s && typeof s.accessToken === 'string' && typeof s.refreshToken === 'string' ? s : null;
    } catch {
      return null;
    }
  }
}

/** Adds the shopper's token to shopper endpoints; on 401 refreshes once and retries. */
export const buyerAuthInterceptor: HttpInterceptorFn = (req, next) => {
  if (!AUTH_PREFIXES.some((p) => req.url.startsWith(p))) return next(req);
  const auth = inject(AuthService);
  const token = auth.session()?.accessToken;
  if (!token) return next(req);
  const withToken = (t: string) => req.clone({ setHeaders: { Authorization: `Bearer ${t}` } });
  return next(withToken(token)).pipe(
    catchError((e: unknown) =>
      e instanceof HttpErrorResponse && e.status === 401
        ? auth.refresh().pipe(
            map((s) => s.accessToken),
            switchMap((t) => next(withToken(t))),
          )
        : throwError(() => e),
    ),
  );
};
