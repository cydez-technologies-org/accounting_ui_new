import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface Permission {
  id: number;
  permissionCode: string;
  permissionName: string;
  description: string;
  isActive: boolean;
  isGranted: boolean;
}

export interface UserPermissions {
  userId: string;
  userName: string;
  userEmail: string;
  permissions: Permission[];
}

export interface BulkPermissionUpdate {
  branchId: number;
  permissions: { permissionId: number; isGranted: boolean }[];
}

@Injectable({
  providedIn: 'root'
})
export class PermissionService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${API_BASE_URL}/Permission`;

  /** Get all available permissions */
  getAllPermissions(): Observable<Permission[]> {
    return this.http.get<Permission[]>(this.baseUrl);
  }

  /** Get permissions for a specific user */
  getUserPermissions(userId: string): Observable<UserPermissions> {
    return this.http.get<UserPermissions>(`${this.baseUrl}/user/${userId}`);
  }

  /** Bulk update permissions for a user */
  bulkUpdatePermissions(userId: string, payload: BulkPermissionUpdate): Observable<any> {
    return this.http.post<any>(`${this.baseUrl}/bulk-update/${userId}`, payload);
  }

  /** Get current logged-in user's permissions */
  getMyPermissions(): Observable<UserPermissions> {
    return this.http.get<UserPermissions>(`${this.baseUrl}/my`);
  }
}
