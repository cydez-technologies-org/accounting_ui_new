import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface ReceiptNoteItem {
  itemId: number;
  receiptQty: number;
}

export interface CreateReceiptNote {
  rnNumber: string;
  vendorId: number;
  date: string;
  reference?: string;
  items: ReceiptNoteItem[];
}

export interface ReceiptNote {
  id: number;
  rnNumber: string;
  vendorId: number;
  vendorName: string;
  date: string;
  reference?: string;
  items: Array<{
    id: number;
    itemId: number;
    itemName: string;
    receiptQty: number;
    currentStock: number;
  }>;
  createdAt: string;
  updatedAt: string;
}

@Injectable({ providedIn: 'root' })
export class ReceiptNoteService {
  constructor(private http: HttpClient) {}

  createReceiptNote(dto: CreateReceiptNote): Observable<ReceiptNote> {
    return this.http.post<ReceiptNote>(`${API_BASE_URL}/ReceiptNote`, dto);
  }

  getAllReceiptNotes(): Observable<ReceiptNote[]> {
    return this.http.get<ReceiptNote[]>(`${API_BASE_URL}/ReceiptNote`);
  }

  getReceiptNoteById(id: number): Observable<ReceiptNote> {
    return this.http.get<ReceiptNote>(`${API_BASE_URL}/ReceiptNote/${id}`);
  }
}
