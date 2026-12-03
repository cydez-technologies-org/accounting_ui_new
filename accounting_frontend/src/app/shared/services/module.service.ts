import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../constants/api.constants';

export interface ModuleDto {
  id: number;
  moduleId: string;
  moduleName: string;
  isActive: boolean;
}

export interface UserModuleDto {
  id: number;
  userId: string;
  storeId: number;
  moduleId: number;
  moduleName: string;
  isActive: boolean;
  assignedDate: string;
}

@Injectable({ providedIn: 'root' })
export class ModuleService {
  private readonly http = inject(HttpClient);
  private readonly STORAGE_KEY = 'selectedModule';

  /** Fetch all available modules from the server */
  getModules(): Observable<ModuleDto[]> {
    return this.http.get<ModuleDto[]>(`${API_BASE_URL}/Module`);
  }

  /** Fetch modules assigned to the current logged-in user */
  getUserModules(): Observable<UserModuleDto[]> {
    return this.http.get<UserModuleDto[]>(`${API_BASE_URL}/UserModule`);
  }

  /** Assign a module to the current user */
  assignModule(moduleId: number): Observable<UserModuleDto> {
    return this.http.post<UserModuleDto>(`${API_BASE_URL}/UserModule`, { moduleId });
  }

  // ── Local cache helpers ────────────────────────────────────

  setModuleName(name: string): void {
    localStorage.setItem(this.STORAGE_KEY, name);
  }

  getModuleName(): string | null {
    return localStorage.getItem(this.STORAGE_KEY);
  }

  clearModule(): void {
    localStorage.removeItem(this.STORAGE_KEY);
  }

  
  isKotModule(): boolean {
    const name = this.getModuleName();
    if (!name) return false;
    const lower = name.toLowerCase();
    return lower === 'kot' || lower === 'kitchen_order_ticket';
  }
}
