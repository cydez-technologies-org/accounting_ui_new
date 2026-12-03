import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface Plan {
  id: number;
  planName: string;
  description: string;
  images: string[];
  saleRate: number;
  discountRate: number;
  durationInDays: number;
  productType: string;
  planType: string; // 'Online' | 'Offline'
  createdDate: Date;
  updatedDate: Date;
  distributorId?: number;
}

export interface CreatePlanDto {
  planName: string;
  description: string;
  images: File[];
  saleRate: number;
  discountRate: number;
  durationInDays: number;
  productType: string;
  planType: string;
}

export interface UpdatePlanDto {
  planName: string;
  description: string;
  newImages: File[];
  existingImages: string[];
  saleRate: number;
  discountRate: number;
  durationInDays: number;
  productType: string;
  planType: string;
}

@Injectable({
  providedIn: 'root'
})
export class PlanService {
  private readonly apiUrl = `${API_BASE_URL}/plan`;

  constructor(private http: HttpClient) { }

  getAllPlans(): Observable<Plan[]> {
    return this.http.get<Plan[]>(this.apiUrl);
  }

  getPlanById(id: number): Observable<Plan> {
    return this.http.get<Plan>(`${this.apiUrl}/${id}`);
  }

  createPlan(plan: CreatePlanDto): Observable<Plan> {
    const formData = new FormData();
    formData.append('planName', plan.planName);
    formData.append('description', plan.description);
    formData.append('saleRate', plan.saleRate.toString());
    formData.append('discountRate', plan.discountRate.toString());
    formData.append('durationInDays', plan.durationInDays.toString());
    formData.append('productType', plan.productType || 'Retail');
    formData.append('planType', plan.planType || 'Online');
    
    if (plan.images) {
      plan.images.forEach(file => {
        formData.append('images', file, file.name);
      });
    }
    
    return this.http.post<Plan>(this.apiUrl, formData);
  }

  updatePlan(id: number, plan: UpdatePlanDto): Observable<Plan> {
    const formData = new FormData();
    formData.append('planName', plan.planName);
    formData.append('description', plan.description);
    formData.append('saleRate', plan.saleRate.toString());
    formData.append('discountRate', plan.discountRate.toString());
    formData.append('durationInDays', plan.durationInDays.toString());
    formData.append('productType', plan.productType || 'Retail');
    formData.append('planType', plan.planType || 'Online');
    
    // Send existing image URLs to keep
    if (plan.existingImages) {
      plan.existingImages.forEach(url => {
        formData.append('existingImages', url);
      });
    }
    
    // Send new file uploads
    if (plan.newImages) {
      plan.newImages.forEach(file => {
        formData.append('images', file, file.name);
      });
    }
    
    return this.http.put<Plan>(`${this.apiUrl}/${id}`, formData);
  }

  deletePlan(id: number): Observable<any> {
    return this.http.delete(`${this.apiUrl}/${id}`);
  }
}