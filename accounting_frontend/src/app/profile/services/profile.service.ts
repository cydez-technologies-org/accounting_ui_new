import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL, ACCOUNT_API_URL } from '../../shared/constants/api.constants';

// ── Interfaces matching backend DTOs ──

export interface BranchInfo {
  id: number;
  name: string;
}

export interface UserProfile {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  role: string;
  storeId: number | null;
  storeName: string | null;
  branchId: number | null;
  branches: BranchInfo[] | null;
  createdAt: string;
}

export interface UpdateProfileRequest {
  fullName: string;
  phone: string | null;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ReferralInfo {
  fullName: string | null;
  email: string | null;
  joinedAt: string;
}

export interface InviteCodeResponse {
  userId: string;
  fullName: string | null;
  inviteCode: string | null;
  referralCount: number;
  referrals: ReferralInfo[];
}

export interface PlanDto {
  id: number;
  planName: string;
  description: string;
  saleRate: number;
  discountRate: number;
  durationInDays: number;
  images: string[];
  createdDate: string;
  updatedDate: string;
  isActive: boolean;
  createdBy: string | null;
  updatedBy: string | null;
  distributorId: number | null;
  planId: string;
  planType: string; // 'Online' | 'Offline'
}

export interface UserModulePlansResponse {
  plans: PlanDto[];
  supportPhone: string | null;
  supportEmail: string | null;
}

@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly http = inject(HttpClient);

  /** GET /api/account/me */
  getProfile(): Observable<UserProfile> {
    return this.http.get<UserProfile>(`${ACCOUNT_API_URL}/me`);
  }

  /** PUT /api/account/profile */
  updateProfile(dto: UpdateProfileRequest): Observable<{ message: string }> {
    return this.http.put<{ message: string }>(`${ACCOUNT_API_URL}/profile`, dto);
  }

  /** PUT /api/account/change-password */
  changePassword(dto: ChangePasswordRequest): Observable<{ message: string }> {
    return this.http.put<{ message: string }>(`${ACCOUNT_API_URL}/change-password`, dto);
  }

  /** GET /api/account/StoreOwner-invite-code */
  getInviteCode(): Observable<InviteCodeResponse> {
    return this.http.get<InviteCodeResponse>(`${ACCOUNT_API_URL}/StoreOwner-invite-code`);
  }

  /** GET /api/Plan/user-module */
  getPlans(): Observable<UserModulePlansResponse> {
    return this.http.get<UserModulePlansResponse>(`${API_BASE_URL}/Plan/user-module`);
  }
}
