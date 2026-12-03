import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../shared/constants/api.constants';

// --- Response DTOs ---

export interface PaymentVoucherEntryDto {
  paymentVoucherEntryId: number;
  ledgerId: number;
  ledgerName: string;
  narration?: string | null;
  amount: number;
}

export interface PaymentVoucherDto {
  paymentVoucherId: number;
  branchId: number;
  branchName: string;
  voucherNo: string;
  voucherDate: string;
  paymentMethod: string;
  transactionType: string;
  paymentLedgerId: number;
  paymentLedgerName: string;
  totalAmount: number;
  remarks?: string | null;
  createdDate: string;
  entries: PaymentVoucherEntryDto[];
}

// --- Create DTOs ---

export interface CreatePaymentVoucherEntryDto {
  ledgerId: number;
  narration?: string | null;
  amount: number;
}

export interface CreatePaymentVoucherDto {
  branchId: number;
  voucherDate: string;
  paymentMethod: string;   // Cash, Bank, or UPI
  transactionType: string; // Debit or Credit
  remarks?: string | null;
  entries: CreatePaymentVoucherEntryDto[];
}

// --- Update DTO ---

export type UpdatePaymentVoucherDto = CreatePaymentVoucherDto;

@Injectable({
  providedIn: 'root'
})
export class PaymentVoucherService {
  private readonly resourceUrl = `${API_BASE_URL}/PaymentVoucher`;

  constructor(private readonly http: HttpClient) {}

  getAll(): Observable<PaymentVoucherDto[]> {
    return this.http.get<PaymentVoucherDto[]>(this.resourceUrl);
  }

  getById(id: number): Observable<PaymentVoucherDto> {
    return this.http.get<PaymentVoucherDto>(`${this.resourceUrl}/${id}`);
  }

  getByDateRange(startDate: string, endDate: string): Observable<PaymentVoucherDto[]> {
    const params = new HttpParams()
      .set('startDate', startDate)
      .set('endDate', endDate);

    return this.http.get<PaymentVoucherDto[]>(`${this.resourceUrl}/by-date-range`, { params });
  }

  create(payload: CreatePaymentVoucherDto): Observable<PaymentVoucherDto> {
    return this.http.post<PaymentVoucherDto>(this.resourceUrl, payload);
  }

  update(id: number, payload: UpdatePaymentVoucherDto): Observable<void> {
    return this.http.put<void>(`${this.resourceUrl}/${id}`, payload);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.resourceUrl}/${id}`);
  }
}
