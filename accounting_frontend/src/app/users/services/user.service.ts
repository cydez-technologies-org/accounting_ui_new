import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ACCOUNT_API_URL, API_BASE_URL } from '../../shared/constants/api.constants';
import { ApiMessageResponse, RegisterRequest } from '../../auth/models/auth.models';

@Injectable({
  providedIn: 'root'
})
export class UserService {
  private readonly http = inject(HttpClient);

  register(payload: RegisterRequest): Observable<ApiMessageResponse> {
    return this.http.post<ApiMessageResponse>(`${ACCOUNT_API_URL}/register`, payload).pipe(
      map(response => this.normalizeResponse(response))
    );
  }

  // Fetch all branches for dropdown
  getBranches(): Observable<any> {
    return this.http.get<any>(`${API_BASE_URL}/Branch`);
  }

  // Fetch users by role
  getUsersByRole(role: string): Observable<any> {
    return this.http.get<any>(`${ACCOUNT_API_URL}/users?role=${role}`);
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
