import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';
import { AppVersion, CreateAppVersion, UpdateAppVersion } from '../models/app-version.model';

@Injectable({ providedIn: 'root' })
export class AppVersionService {
  private readonly apiUrl = `${API_BASE_URL}/AppVersion`;

  constructor(private http: HttpClient) {}

  getAll(): Observable<AppVersion[]> {
    return this.http.get<AppVersion[]>(this.apiUrl);
  }

  create(dto: CreateAppVersion): Observable<AppVersion> {
    return this.http.post<AppVersion>(this.apiUrl, dto);
  }

  update(id: number, dto: UpdateAppVersion): Observable<any> {
    return this.http.put(`${this.apiUrl}/${id}`, dto);
  }
}
