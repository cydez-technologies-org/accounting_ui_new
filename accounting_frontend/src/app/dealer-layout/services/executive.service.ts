import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const API_URL = `${API_BASE_URL}/Executive`;

export interface ExecutiveDto {
  id: number;
  name: string;
  executiveCode: string;
  dealerId: number;
  city?: string;
  status?: string;
  lastActiveOn?: string;
  mobileNumber?: string;
  email?: string;
}

export interface CreateExecutiveDto {
  name: string;
  dealerId?: number;
  city?: string;
  status?: string;
  lastActiveOn?: string;
  mobileNumber?: string;
  email?: string;
}

export interface UpdateExecutiveDto {
  name: string;
  dealerId?: number;
  city?: string;
  status?: string;
  lastActiveOn?: string;
  mobileNumber?: string;
  email?: string;
}

@Injectable({
  providedIn: 'root'
})
export class ExecutiveService {
  private readonly http = inject(HttpClient);

  getAll(): Observable<ExecutiveDto[]> {
    return this.http.get<ExecutiveDto[]>(API_URL);
  }

  getById(id: number): Observable<ExecutiveDto> {
    return this.http.get<ExecutiveDto>(`${API_URL}/${id}`);
  }

  create(dto: CreateExecutiveDto): Observable<ExecutiveDto> {
    return this.http.post<ExecutiveDto>(API_URL, dto);
  }

  update(id: number, dto: UpdateExecutiveDto): Observable<void> {
    return this.http.put<void>(`${API_URL}/${id}`, dto);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${API_URL}/${id}`);
  }

  exportExecutives(): Observable<Blob> {
    return this.http.get(`${API_URL}/export`, {
      responseType: 'blob'
    });
  }
}
