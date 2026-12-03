import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const ONBOARDING_URL = `${API_BASE_URL}/Onboarding`;

export interface OnboardingResponse {
  message: string;
  userId: string;
  customerCode?: string;
  store: unknown;
}

export interface SendOtpResponse {
  message: string;
}

@Injectable({ providedIn: 'root' })
export class OnboardingService {
  private readonly http = inject(HttpClient);

  sendOtp(email: string, phone: string, fullName: string): Observable<SendOtpResponse> {
    return this.http.post<SendOtpResponse>(`${ONBOARDING_URL}/send-otp`, { email, phone, fullName });
  }

  createUserAndStore(payload: FormData): Observable<OnboardingResponse> {
    return this.http.post<OnboardingResponse>(`${ONBOARDING_URL}/create-user-and-store`, payload);
  }
}
