import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { API_BASE_URL, SERVER_BASE_URL } from '../../shared/constants/api.constants';
import { AuthService } from '../../auth/services/auth.service';

// ── Store Interfaces ──
export interface StoreDto {
  id: number;
  adminId: string;
  storeName: string;
  businessType: string | null;
  phone: string | null;
  email: string | null;
  address: string | null;
  state: string | null;
  gstin: string | null;
  logo: string | null;
  createdAt: string;
  updatedAt: string;
}

// ── Branch Interfaces ──
export interface BranchDto {
  id: number;
  storeId: number | null;
  branchName: string | null;
  status: string | null;
  address: string | null;
  state: string | null;
  pincode: string | null;
  regionalLanguage: string | null;
  invoicePrefix: string | null;
  invoiceLastNumber: number | null;
  tableCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface BranchGetResponse {
  branchId: number | null;
  branches?: BranchDto[];
  branch?: BranchDto[];
}

export interface BranchUpdateItem {
  id: number;
  branchName?: string | null;
  status?: string | null;
  address?: string | null;
  state?: string | null;
  pincode?: string | null;
  regionalLanguage?: string | null;
  invoicePrefix?: string | null;
  invoiceLastNumber?: number | null;
  tableCount?: number | null;
}

export interface UpdateMultipleBranchesDto {
  branches: BranchUpdateItem[];
}

export interface CreateBranchPayload {
  storeId?: number | null;
  adminId?: string | null;
  branchName?: string | null;
  status?: string | null;
  address?: string | null;
  state?: string | null;
  pincode?: string | null;
  regionalLanguage?: string | null;
  invoicePrefix?: string | null;
  invoiceLastNumber?: number | null;
  tableCount?: number | null;
}

@Injectable({ providedIn: 'root' })
export class CompanySettingsService {
  private readonly http = inject(HttpClient);
  private readonly authService = inject(AuthService);
  private readonly storeUrl = `${API_BASE_URL}/StoreSetup`;
  private readonly branchUrl = `${API_BASE_URL}/Branch`;

  /** Get current store info by storeId from JWT (bypasses backend cache) */
  getStoreInfo(): Observable<StoreDto | null> {
    const storeId = this.authService.getStoreId();
    if (storeId) {
      return this.http.get<StoreDto>(`${this.storeUrl}/${storeId}`).pipe(
        map(store => store ?? null)
      );
    }
    // Fallback to GetAll if no storeId in token
    return this.http.get<StoreDto[]>(this.storeUrl).pipe(
      map(stores => stores?.length ? stores[0] : null)
    );
  }

  /** Update store info (multipart/form-data for logo upload) */
  updateStoreInfo(id: number, data: Partial<StoreDto>, logoFile?: File): Observable<void> {
    const formData = new FormData();
    formData.append('StoreName', data.storeName || '');
    formData.append('State', data.state || '');
    if (data.businessType) formData.append('BusinessType', data.businessType);
    if (data.phone) formData.append('Phone', data.phone);
    if (data.email) formData.append('Email', data.email);
    if (data.address) formData.append('Address', data.address);
    if (data.gstin) formData.append('GSTIN', data.gstin);
    if (logoFile) formData.append('Logo', logoFile);

    return this.http.put<void>(`${this.storeUrl}/${id}`, formData);
  }

  /** Get all branches for the current user */
  getBranches(): Observable<BranchDto[]> {
    return this.http.get<BranchGetResponse>(this.branchUrl).pipe(
      map(res => {
        const list = res.branches || (res.branch ? (Array.isArray(res.branch) ? res.branch : [res.branch]) : []);
        return list as BranchDto[];
      })
    );
  }

  /** Bulk update branches */
  updateBranches(branches: BranchUpdateItem[]): Observable<BranchDto[]> {
    const payload: UpdateMultipleBranchesDto = { branches };
    return this.http.put<BranchDto[]>(`${this.branchUrl}/bulk`, payload);
  }

  /** Create a new branch */
  createBranch(branch: CreateBranchPayload): Observable<BranchDto> {
    return this.http.post<BranchDto>(this.branchUrl, branch);
  }

  /** Get full logo URL from relative path */
  getLogoUrl(logoPath: string | null): string | null {
    if (!logoPath) return null;
    return `${SERVER_BASE_URL}${logoPath}`;
  }
}
