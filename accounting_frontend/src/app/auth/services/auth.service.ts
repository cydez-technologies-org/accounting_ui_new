import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, finalize, map, tap } from 'rxjs';
import { ACCOUNT_API_URL, ONBOARDING_API_URL } from '../../shared/constants/api.constants';
import { BrandingService } from '../../shared/services/branding.service';
import {
  ApiMessageResponse,
  ForgotPasswordRequest,
  LoginRequest,
  LoginResponse,
  RegisterRequest,
  ResetPasswordRequest,
} from '../models/auth.models';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly brandingService = inject(BrandingService);
  private readonly sessionKey = 'billing.auth.email';
  private readonly tokenKey = 'billing.auth.token';
  private readonly refreshTokenKey = 'billing.auth.refreshToken';
  private readonly inviteCodeKey = 'billing.auth.inviteCode';

  private readonly isAuthenticatedSubject = new BehaviorSubject<boolean>(this.hasStoredSession());
  private readonly currentUserEmailSubject = new BehaviorSubject<string | null>(this.getStoredEmail());

  readonly isAuthenticated$ = this.isAuthenticatedSubject.asObservable();
  readonly currentUserEmail$ = this.currentUserEmailSubject.asObservable();

  register(payload: RegisterRequest): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ACCOUNT_API_URL}/register`, payload).pipe(
      map(response => this.normalizeResponse(response))
    );
  }

  login(payload: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${ACCOUNT_API_URL}/login`, payload).pipe(
      tap((response) => {
        // Persist session synchronously
        this.persistSession(payload.phoneNumber, payload.rememberMe, response);
        console.log('✓ Login successful, tokens stored');
      })
    );
  }

  logout(): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ACCOUNT_API_URL}/logout`, {}).pipe(
      map(response => this.normalizeResponse(response)),
      finalize(() => this.clearSession())
    );
  }

  forgotPassword(payload: ForgotPasswordRequest): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ACCOUNT_API_URL}/forgot-password`, payload).pipe(
      map(response => this.normalizeResponse(response))
    );
  }

  resetPassword(payload: ResetPasswordRequest): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ACCOUNT_API_URL}/reset-password`, payload).pipe(
      map(response => this.normalizeResponse(response))
    );
  }

  sendOtp(email: string, phone: string, fullName: string): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ONBOARDING_API_URL}/send-otp`, { email, phone, fullName }).pipe(
      map(response => this.normalizeResponse(response))
    );
  }

  createUserAndStore(formData: FormData): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ONBOARDING_API_URL}/create-user-and-store`, formData).pipe(
      map(response => this.normalizeResponse(response))
    );
  }

  get currentUserEmail(): string | null {
    return this.currentUserEmailSubject.value;
  }

  getToken(): string | null {
    return sessionStorage.getItem(this.tokenKey) ?? localStorage.getItem(this.tokenKey);
  }

  getRefreshToken(): string | null {
    return sessionStorage.getItem(this.refreshTokenKey) ?? localStorage.getItem(this.refreshTokenKey);
  }

  refreshAccessToken(): Observable<LoginResponse> {
    const refreshToken = this.getRefreshToken();
    if (!refreshToken) {
      throw new Error('No refresh token available');
    }
    
    return this.http.post<LoginResponse>(`${ACCOUNT_API_URL}/refresh-token`, { refreshToken }).pipe(
      tap((response) => {
        // Update tokens in storage
        const email = this.getStoredEmail();
        const wasRemembered = !!localStorage.getItem(this.tokenKey);
        if (email) {
          this.persistSession(email, wasRemembered, response);
        }
      })
    );
  }

  getUserRole(): string | null {
    const payload = this.decodeTokenPayload();
    if (!payload) return null;

    return payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] || payload['role'] || null;
  }

  getDealerId(): number | null {
    const payload = this.decodeTokenPayload();
    if (!payload) return null;

    const claimValue = payload['DealerId'] ?? payload['dealerId'];
    if (claimValue === undefined || claimValue === null) {
      return null;
    }

    const parsed = Number(claimValue);
    return Number.isNaN(parsed) ? null : parsed;
  }

  getDistributorId(): number | null {
    const payload = this.decodeTokenPayload();
    if (!payload) return null;

    const claimValue = payload['DistributorId'] ?? payload['distributorId'];
    if (claimValue === undefined || claimValue === null) {
      return null;
    }

    const parsed = Number(claimValue);
    return Number.isNaN(parsed) ? null : parsed;
  }

  getStoreId(): number | null {
    const payload = this.decodeTokenPayload();
    if (!payload) return null;

    const claimValue = payload['StoreId'] ?? payload['storeId'];
    if (claimValue === undefined || claimValue === null) {
      return null;
    }

    const parsed = Number(claimValue);
    return Number.isNaN(parsed) ? null : parsed;
  }

  getFullName(): string | null {
    const payload = this.decodeTokenPayload();
    if (!payload) return null;
    return payload['FullName'] ?? payload['fullName'] ?? null;
  }

  getInviteCode(): string | null {
    return sessionStorage.getItem(this.inviteCodeKey) ?? localStorage.getItem(this.inviteCodeKey);
  }

  private decodeTokenPayload(): Record<string, any> | null {
    const token = this.getToken();
    if (!token) return null;
    
    try {
      const payload = JSON.parse(atob(token.split('.')[1]));
      return payload;
    } catch {
      return null;
    }
  }

  validateAndClearInvalidToken(): void {
    const token = this.getToken();
    if (!token) return;
    
    try {
      const payload = JSON.parse(atob(token.split('.')[1]));
      const exp = payload.exp * 1000; // Convert to milliseconds
      const now = Date.now();
      
      // If token is expired or invalid, clear everything
      if (exp < now) {
        console.log('⚠️ Token expired, clearing session...');
        this.clearSession();
      }
    } catch (error) {
      console.log('⚠️ Invalid token detected, clearing session...');
      this.clearSession();
    }
  }

  private persistSession(identifier: string, remember: boolean, response: LoginResponse): void {
    const normalizedId = identifier.trim().toLowerCase();
    sessionStorage.setItem(this.sessionKey, normalizedId);
    sessionStorage.setItem(this.tokenKey, response.accessToken);
    sessionStorage.setItem(this.refreshTokenKey, response.refreshToken);
    if (response.inviteCode) {
      sessionStorage.setItem(this.inviteCodeKey, response.inviteCode);
    }
    localStorage.removeItem(this.sessionKey);
    localStorage.removeItem(this.tokenKey);
    localStorage.removeItem(this.refreshTokenKey);
    localStorage.removeItem(this.inviteCodeKey);

    if (remember) {
      localStorage.setItem(this.sessionKey, normalizedId);
      localStorage.setItem(this.tokenKey, response.accessToken);
      localStorage.setItem(this.refreshTokenKey, response.refreshToken);
      if (response.inviteCode) {
        localStorage.setItem(this.inviteCodeKey, response.inviteCode);
      }
    }

    this.isAuthenticatedSubject.next(true);
    this.currentUserEmailSubject.next(normalizedId);
  }

  private clearSession(): void {
    sessionStorage.removeItem(this.sessionKey);
    sessionStorage.removeItem(this.tokenKey);
    sessionStorage.removeItem(this.refreshTokenKey);
    sessionStorage.removeItem(this.inviteCodeKey);
    localStorage.removeItem(this.sessionKey);
    localStorage.removeItem(this.tokenKey);
    localStorage.removeItem(this.refreshTokenKey);
    localStorage.removeItem(this.inviteCodeKey);
    this.brandingService.clearBranding();
    this.isAuthenticatedSubject.next(false);
    this.currentUserEmailSubject.next(null);
  }

  private hasStoredSession(): boolean {
    return !!this.getStoredEmail() && !!this.getToken();
  }

  private getStoredEmail(): string | null {
    return sessionStorage.getItem(this.sessionKey) ?? localStorage.getItem(this.sessionKey);
  }

  private normalizeResponse(response: ApiMessageResponse | { Message?: string; Errors?: string[] }): ApiMessageResponse {
    if (!response) {
      return {};
    }

    const message = (response as ApiMessageResponse).message ?? (response as { Message?: string }).Message;
    const errors = (response as ApiMessageResponse).errors ?? (response as { Errors?: string[] }).Errors;

    return {
      message,
      errors: errors?.length ? errors : undefined
    };
  }
}
