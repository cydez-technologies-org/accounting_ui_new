import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../shared/constants/api.constants';

// --- DTOs ---

export interface CreateReceiptVoucherEntryDto {
  ledgerId: number;
  narration?: string;
  amount: number;
}

export interface CreateReceiptVoucherDto {
  branchId: number;
  voucherDate: string;
  paymentMethod: string;       // Cash, Bank, or UPI
  transactionType: string;     // Debit or Credit
  remarks?: string;
  entries: CreateReceiptVoucherEntryDto[];
}

export interface UpdateReceiptVoucherDto {
  branchId: number;
  voucherDate: string;
  paymentMethod: string;
  transactionType: string;
  remarks?: string;
  entries: CreateReceiptVoucherEntryDto[];
}

export interface ReceiptVoucherEntryDto {
  receiptVoucherEntryId: number;
  ledgerId: number;
  ledgerName: string;
  narration?: string;
  amount: number;
}

export interface ReceiptVoucherDto {
  receiptVoucherId: number;
  branchId: number;
  branchName: string;
  voucherNo: string;
  voucherDate: string;
  paymentMethod: string;
  transactionType: string;
  paymentLedgerId: number;
  paymentLedgerName: string;
  totalAmount: number;
  remarks?: string;
  createdDate: string;
  entries: ReceiptVoucherEntryDto[];
}

// --- Service ---

@Injectable({
  providedIn: 'root'
})
export class ReceiptVoucherService {

  private readonly resourceUrl = `${API_BASE_URL}/ReceiptVoucher`;

  constructor(private readonly http: HttpClient) { }

  getAllReceiptVouchers(): Observable<ReceiptVoucherDto[]> {
    return this.http.get<ReceiptVoucherDto[]>(this.resourceUrl);
  }

  getReceiptVoucherById(id: number): Observable<ReceiptVoucherDto> {
    return this.http.get<ReceiptVoucherDto>(`${this.resourceUrl}/${id}`);
  }

  getReceiptVouchersByDateRange(startDate: string, endDate: string): Observable<ReceiptVoucherDto[]> {
    const params = new HttpParams()
      .set('startDate', startDate)
      .set('endDate', endDate);
    return this.http.get<ReceiptVoucherDto[]>(`${this.resourceUrl}/by-date-range`, { params });
  }

  createReceiptVoucher(payload: CreateReceiptVoucherDto): Observable<ReceiptVoucherDto> {
    return this.http.post<ReceiptVoucherDto>(this.resourceUrl, payload);
  }

  updateReceiptVoucher(id: number, payload: UpdateReceiptVoucherDto): Observable<void> {
    return this.http.put<void>(`${this.resourceUrl}/${id}`, payload);
  }

  deleteReceiptVoucher(id: number): Observable<void> {
    return this.http.delete<void>(`${this.resourceUrl}/${id}`);
  }
}
