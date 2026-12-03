import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { BehaviorSubject } from 'rxjs';
import { API_BASE_URL, SERVER_BASE_URL } from '../constants/api.constants';

export interface BrandingInfo {
  companyName: string;
  logoUrl: string | null;
}

const BRANDING_STORAGE_KEY = 'billing.branding';
const DEFAULT_COMPANY_NAME = 'Interface 360';

@Injectable({
  providedIn: 'root'
})
export class BrandingService {
  private readonly http = inject(HttpClient);
  private readonly titleService = inject(Title);

  private readonly brandingSubject = new BehaviorSubject<BrandingInfo>(this.loadFromStorage());

  readonly branding$ = this.brandingSubject.asObservable();

  get companyName(): string {
    return this.brandingSubject.value.companyName;
  }

  get logoUrl(): string | null {
    return this.brandingSubject.value.logoUrl;
  }

  /** Get full logo URL (prepend server base for relative paths) */
  get fullLogoUrl(): string | null {
    const url = this.logoUrl;
    if (!url) return null;
    if (url.startsWith('http')) return url;
    return `${SERVER_BASE_URL}${url}`;
  }

  /** Called after login with branding data from login response */
  setBranding(companyName?: string | null, logoUrl?: string | null): void {
    const branding: BrandingInfo = {
      companyName: companyName || DEFAULT_COMPANY_NAME,
      logoUrl: logoUrl || null
    };
    this.brandingSubject.next(branding);
    this.saveToStorage(branding);
    this.titleService.setTitle(branding.companyName);
  }

  /** Fetch branding from the API (for authenticated users) */
  fetchBranding(): void {
    this.http.get<BrandingInfo>(`${API_BASE_URL}/distributor/branding`).subscribe({
      next: (res) => {
        this.setBranding(res.companyName, res.logoUrl);
      },
      error: () => {
        // Silently fall back to stored/default branding
      }
    });
  }

  /** Clear branding on logout */
  clearBranding(): void {
    const defaultBranding: BrandingInfo = {
      companyName: DEFAULT_COMPANY_NAME,
      logoUrl: null
    };
    this.brandingSubject.next(defaultBranding);
    sessionStorage.removeItem(BRANDING_STORAGE_KEY);
    localStorage.removeItem(BRANDING_STORAGE_KEY);
    this.titleService.setTitle(DEFAULT_COMPANY_NAME);
  }

  private saveToStorage(branding: BrandingInfo): void {
    const json = JSON.stringify(branding);
    sessionStorage.setItem(BRANDING_STORAGE_KEY, json);
    localStorage.setItem(BRANDING_STORAGE_KEY, json);
  }

  private loadFromStorage(): BrandingInfo {
    try {
      const json = sessionStorage.getItem(BRANDING_STORAGE_KEY) ?? localStorage.getItem(BRANDING_STORAGE_KEY);
      if (json) {
        const parsed = JSON.parse(json);
        return {
          companyName: parsed.companyName || DEFAULT_COMPANY_NAME,
          logoUrl: parsed.logoUrl || null
        };
      }
    } catch { /* ignore */ }
    return { companyName: DEFAULT_COMPANY_NAME, logoUrl: null };
  }
}
