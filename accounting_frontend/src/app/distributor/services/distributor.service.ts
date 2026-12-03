import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Distributor, CreateDistributor, UpdateDistributor } from '../models/distributor.model';
import { API_BASE_URL } from '../../shared/constants/api.constants';

@Injectable({
  providedIn: 'root'
})
export class DistributorService {
  private readonly apiUrl = `${API_BASE_URL}/distributor`;

  constructor(private http: HttpClient) { }

  getAllDistributors(): Observable<Distributor[]> {
    return this.http.get<Distributor[]>(this.apiUrl);
  }

  getDistributorById(id: number): Observable<Distributor> {
    return this.http.get<Distributor>(`${this.apiUrl}/${id}`);
  }

  createDistributor(distributor: CreateDistributor): Observable<any> {
    const formData = this.toFormData(distributor);
    return this.http.post(this.apiUrl, formData);
  }

  updateDistributor(id: number, distributor: UpdateDistributor): Observable<any> {
    const formData = this.toFormData(distributor);
    return this.http.put(`${this.apiUrl}/${id}`, formData);
  }

  deleteDistributor(id: number): Observable<any> {
    return this.http.delete(`${this.apiUrl}/${id}`);
  }

  resetPassword(data: { newPassword: string; confirmPassword: string }): Observable<any> {
    return this.http.post(`${this.apiUrl}/reset-password`, data);
  }

  private toFormData(obj: Record<string, any>): FormData {
    const formData = new FormData();
    for (const key of Object.keys(obj)) {
      const value = obj[key];
      if (value === null || value === undefined) continue;
      if (value instanceof File) {
        formData.append(key, value, value.name);
      } else {
        formData.append(key, String(value));
      }
    }
    return formData;
  }
}
