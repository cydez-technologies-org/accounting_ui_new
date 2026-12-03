import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface Dealer {
  id?: number;
  dealerId?: string;
  dealerCompanyName: string;
  dealerAddress: string;
  email: string;
  phoneNumber: string;
  region: string;
  licenseNumber?: string;
  status: string;
  billexLicenses: number;
  inviteCode?: string;
  distributorId?: number;
  createdAt?: string;
  updatedAt?: string;
  isSelected?: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class DealerService {
  private apiUrl = `${API_BASE_URL}/dealer`;

  constructor(private http: HttpClient) {}

  private getHeaders(): HttpHeaders {
    // Check both token locations used by auth service
    const token = localStorage.getItem('billing.auth.token') || 
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    
    console.log('🔐 Token from storage:', token ? 'Present' : 'Missing');
    
    // Create headers even without token for error handling
    const headers = new HttpHeaders({
      'Content-Type': 'application/json'
    });
    
    if (token && token !== 'null' && token !== 'undefined' && token.trim() !== '') {
      console.log('🔐 Token length:', token.length);
      return headers.set('Authorization', `Bearer ${token}`);
    } else {
      console.error('❌ No valid token found');
    }
    
    return headers;
  }

  getAllDealers(): Observable<Dealer[]> {
    return this.http.get<Dealer[]>(this.apiUrl, { headers: this.getHeaders() });
  }

  getDealersByDistributor(distributorId: number): Observable<Dealer[]> {
    return this.http.get<Dealer[]>(`${this.apiUrl}/distributor/${distributorId}`, { headers: this.getHeaders() });
  }

  getDealerById(id: number): Observable<Dealer> {
    return this.http.get<Dealer>(`${this.apiUrl}/${id}`, { headers: this.getHeaders() });
  }

  createDealer(dealer: Dealer): Observable<Dealer> {
    console.log('🌐 Making HTTP POST request to:', this.apiUrl);
    console.log('🌐 Request payload:', dealer);
    console.log('🌐 Headers:', this.getHeaders());
    
    return this.http.post<Dealer>(this.apiUrl, dealer, { headers: this.getHeaders() });
  }

  updateDealer(id: number, dealer: Dealer): Observable<Dealer> {
    return this.http.put<Dealer>(`${this.apiUrl}/${id}`, dealer, { headers: this.getHeaders() });
  }

  deleteDealer(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`, { headers: this.getHeaders() });
  }
}
