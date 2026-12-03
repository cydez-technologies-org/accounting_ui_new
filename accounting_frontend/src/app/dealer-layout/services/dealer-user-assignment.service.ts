import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const API_URL = `${API_BASE_URL}/DealerUserAssignment`;

export interface DealerUserAssignmentPayload {
  userId: string;
  dealerId?: number | null;
  executiveId?: number | null;
  planId?: number | null;
  totalCost?: number;
  paymentMode?: string | null;
}

export interface DealerAssignedUser {
  assignmentId: number;
  dealerId?: number | null;
  executiveId?: number | null;
  executiveName?: string | null;
  userId: string;
  customerCode?: string | null;
  fullName?: string | null;
  email?: string | null;
  phoneNumber?: string | null;
  storeName?: string | null;
  planId?: number | null;
  planName?: string | null;
  subscriptionStatus: string;
  trialStartDate: string;
  trialEndDate: string;
  activatedAt?: string | null;
  subscriptionEndDate?: string | null;
  activationKeyCode?: string | null;
  totalCost: number;
  paymentMode?: string | null;
  createdAt?: string;
  salesMtd?: number;
  totalSales?: number;
}

export interface CustomerBranch {
  branchId: number;
  branchName: string;
  branchType: string;
  city?: string | null;
  status: string;
  subscriptionStatus: string;
  subscriptionEndDate?: string | null;
  activatedAt?: string | null;
  activationKeyCode?: string | null;
  planName?: string | null;
}

export interface ActivateSubscriptionRequest {
  keyCode: string;
  amountPaid: number;
}

export interface ActivateBranchRequest {
  branchId: number;
  keyCode: string;
  amountPaid: number;
  planId?: number | null;
  deviceId?: string | null;
}

export interface ActivateReferredBranchRequest {
  userId: string;
  branchId: number;
  keyCode: string;
  amountPaid: number;
  planId?: number | null;
  deviceId?: string | null;
}

export interface DealerReferredCustomer {
  userId: string;
  customerCode?: string | null;
  fullName?: string | null;
  email?: string | null;
  phoneNumber?: string | null;
  storeName?: string | null;
  createdAt?: string;
  isActive?: boolean;
  subscriptionStatus?: string | null;
  subscriptionEndDate?: string | null;
  planName?: string | null;
  salesMtd?: number;
  totalSales?: number;
}

@Injectable({ providedIn: 'root' })
export class DealerUserAssignmentService {
  private readonly http = inject(HttpClient);

  createAssignment(payload: DealerUserAssignmentPayload): Observable<void> {
    return this.http.post<void>(API_URL, payload);
  }

  getDealerUsers(dealerId: number): Observable<DealerAssignedUser[]> {
    const params = new HttpParams().set('dealerId', String(dealerId));
    return this.http.get<DealerAssignedUser[]>(`${API_URL}/dealer-users`, { params });
  }

  getCustomerBranches(assignmentId: number): Observable<CustomerBranch[]> {
    return this.http.get<CustomerBranch[]>(`${API_URL}/${assignmentId}/branches`);
  }

  activateSubscription(assignmentId: number, request: ActivateSubscriptionRequest): Observable<any> {
    return this.http.post<any>(`${API_URL}/${assignmentId}/activate`, request);
  }

  activateBranch(assignmentId: number, request: ActivateBranchRequest): Observable<any> {
    return this.http.post<any>(`${API_URL}/${assignmentId}/activate-branch`, request);
  }

  updateAssignment(assignmentId: number, payload: DealerUserAssignmentPayload): Observable<void> {
    return this.http.put<void>(`${API_URL}/${assignmentId}`, { id: assignmentId, ...payload });
  }

  exportCustomers(dealerId: number): Observable<Blob> {
    const params = new HttpParams().set('dealerId', String(dealerId));
    return this.http.get(`${API_URL}/export-customers`, {
      params,
      responseType: 'blob'
    });
  }

  getDealerReferredCustomers(): Observable<DealerReferredCustomer[]> {
    return this.http.get<DealerReferredCustomer[]>(`${API_URL}/dealer-referred-customers`);
  }

  getUserBranches(userId: string): Observable<CustomerBranch[]> {
    return this.http.get<CustomerBranch[]>(`${API_URL}/user-branches/${userId}`);
  }

  activateReferredBranch(request: ActivateReferredBranchRequest): Observable<any> {
    return this.http.post<any>(`${API_URL}/activate-referred-branch`, request);
  }
}
