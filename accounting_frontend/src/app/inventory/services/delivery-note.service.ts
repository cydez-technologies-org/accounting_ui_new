import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, forkJoin } from 'rxjs';
import { map, switchMap } from 'rxjs/operators';
import { API_BASE_URL } from '../../shared/constants/api.constants';

@Injectable({ providedIn: 'root' })
export class DeliveryNoteService {
    // Get all items purchased by a customer (flattened)
    getAllPurchasedItemsByCustomer(customerId: number) {
      return this.http.get<any[]>(`${this.apiBase}/invoice?customerId=${customerId}`).pipe(
        switchMap((invoices: any[]) => {
          if (!invoices || invoices.length === 0) return [ [] ];
          const itemCalls = invoices.map(inv => this.http.get<any[]>(`${this.apiBase}/invoice/${inv.id}/items`));
          return forkJoin(itemCalls).pipe(
            map((itemsArr: any[][]) => itemsArr.flat())
          );
        })
      );
    }
  private apiBase = API_BASE_URL;

  constructor(private http: HttpClient) {}

  // Create a new delivery note
  createDeliveryNote(data: any): Observable<any> {
    return this.http.post(`${this.apiBase}/DeliveryNote`, data);
  }

  // Get all delivery notes
  getAllDeliveryNotes(): Observable<any[]> {
    return this.http.get<any[]>(`${this.apiBase}/DeliveryNote`);
  }
}
