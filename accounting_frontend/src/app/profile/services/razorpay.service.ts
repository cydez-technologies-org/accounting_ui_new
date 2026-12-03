import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface CreateSubscriptionOrderRequest {
  amount: number;
  receipt: string;
  planId: number;
  branchId: number;
  deviceId?: string; // Required for Offline plans
}

export interface CreateSubscriptionOrderResponse {
  id: string;
  amount: number;
  currency: string;
}

export interface VerifySubscriptionPaymentRequest {
  orderId: string;
  paymentId: string;
  signature: string;
}

@Injectable({ providedIn: 'root' })
export class RazorpayService {

  private readonly http = inject(HttpClient);

  /** POST /api/Razorpay/create-subscription-order */
  createSubscriptionOrder(
    dto: CreateSubscriptionOrderRequest): Observable<CreateSubscriptionOrderResponse> {
    return this.http.post<CreateSubscriptionOrderResponse>(
      `${API_BASE_URL}/Razorpay/create-subscription-order`,
      dto
    );
  }

  /** POST /api/Razorpay/verify-subscription-payment */
  verifySubscriptionPayment(dto: VerifySubscriptionPaymentRequest): Observable<any> {
    return this.http.post(
      `${API_BASE_URL}/Razorpay/verify-subscription-payment`,
      dto
    );
  }

  /** GET /api/Razorpay/subscription-payment-success/{orderId} */
  getPaymentSuccess(orderId: string): Observable<any> {
    return this.http.get(
      `${API_BASE_URL}/Razorpay/subscription-payment-success/${orderId}`
    );
  }
}