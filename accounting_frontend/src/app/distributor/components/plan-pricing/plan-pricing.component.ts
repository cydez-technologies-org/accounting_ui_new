import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { PlanService, Plan, CreatePlanDto, UpdatePlanDto } from '../../services/plan.service';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';

@Component({
  selector: 'app-plan-pricing',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule],
  templateUrl: './plan-pricing.component.html',
  styleUrls: ['./plan-pricing.component.scss']
})
export class PlanPricingComponent implements OnInit {
  plans: Plan[] = [];
  filteredPlans: Plan[] = [];
  showModal = false;
  showViewModal = false;
  isEditMode = false;
  planForm!: FormGroup;
  selectedPlan: Plan | null = null;
  searchQuery = '';
  dateFrom = '';
  dateTo = '';
  selectedImages: File[] = [];
  imagePreviews: string[] = [];
  existingImageUrls: string[] = [];
  viewPlan: Plan | null = null;
  selectedViewImage: string | null = null;
  isLoading = false;
  error: string | null = null;
  expandedDescriptions: Set<number> = new Set();

  avatarColors = [
    '#f44336','#e91e63','#9c27b0','#673ab7','#3f51b5','#2196f3','#03a9f4','#00bcd4',
    '#009688','#4caf50','#8bc34a','#cddc39','#ff9800','#ff5722','#795548','#607d8b'
  ];

  constructor(
    private fb: FormBuilder,
    private planService: PlanService
  ) {}

  ngOnInit(): void {
    this.initializeForm();
    this.loadPlans();
  }

  initializeForm(): void {
    this.planForm = this.fb.group({
      planName: ['', [Validators.required, Validators.maxLength(100)]],
      description: ['', [Validators.required]],
      saleRate: [null, [Validators.required, Validators.min(0.01)]],
      discountRate: [0, [Validators.required, Validators.min(0), Validators.max(100)]],
      durationInDays: [30, [Validators.required, Validators.min(1), Validators.max(3650)]],
      productType: ['Retail', Validators.required],
      planType: ['Online', Validators.required]
    });
  }

  loadPlans(): void {
    this.isLoading = true;
    this.error = null;
    
    this.planService.getAllPlans().subscribe({
      next: (plans) => {
        this.plans = plans.map(plan => ({
          ...plan,
          createdDate: new Date(plan.createdDate),
          updatedDate: new Date(plan.updatedDate)
        }));
        this.filteredPlans = [...this.plans];
        this.isLoading = false;
      },
      error: (error) => {
        console.error('Error loading plans:', error);
        this.error = 'Failed to load plans. Please try again.';
        this.isLoading = false;
        // Fallback to empty array
        this.plans = [];
        this.filteredPlans = [];
      }
    });
  }

  searchPlans(): void {
    let result = [...this.plans];

    if (this.searchQuery.trim()) {
      const query = this.searchQuery.toLowerCase();
      result = result.filter(plan =>
        plan.id.toString().includes(query) ||
        plan.planName.toLowerCase().includes(query) ||
        plan.description.toLowerCase().includes(query)
      );
    }

    if (this.dateFrom || this.dateTo) {
      result = result.filter(plan => {
        const created = new Date(plan.createdDate);
        created.setHours(0, 0, 0, 0);
        if (this.dateFrom) {
          const from = new Date(this.dateFrom);
          from.setHours(0, 0, 0, 0);
          if (created < from) return false;
        }
        if (this.dateTo) {
          const to = new Date(this.dateTo);
          to.setHours(23, 59, 59, 999);
          if (created > to) return false;
        }
        return true;
      });
    }

    this.filteredPlans = result;
  }

  clearDates(): void {
    this.dateFrom = '';
    this.dateTo = '';
    this.searchPlans();
  }

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  openAddModal(): void {
    this.isEditMode = false;
    this.selectedPlan = null;
    this.planForm.reset({ durationInDays: 30, discountRate: 0, productType: 'Retail', planType: 'Online' });
    this.selectedImages = [];
    this.imagePreviews = [];
    this.existingImageUrls = [];
    this.error = null;
    this.showModal = true;
  }

  openEditModal(plan: Plan): void {
    this.isEditMode = true;
    this.selectedPlan = plan;
    this.planForm.patchValue({
      planName: plan.planName,
      description: plan.description,
      saleRate: plan.saleRate,
      discountRate: plan.discountRate,
      durationInDays: plan.durationInDays,
      productType: plan.productType || 'Retail',
      planType: plan.planType || 'Online'
    });
    this.existingImageUrls = [...plan.images];
    this.imagePreviews = [...plan.images];
    this.selectedImages = [];
    this.showModal = true;
  }

  closeModal(): void {
    this.showModal = false;
    this.planForm.reset({ durationInDays: 30, discountRate: 0, productType: 'Retail', planType: 'Online' });
    this.selectedImages = [];
    this.imagePreviews = [];
    this.existingImageUrls = [];
    this.selectedPlan = null;
    this.error = null;
  }

  openViewModal(plan: Plan): void {
    this.viewPlan = plan;
    this.showViewModal = true;
  }

  closeViewModal(): void {
    this.showViewModal = false;
    this.viewPlan = null;
    this.selectedViewImage = null;
  }

  editFromView(): void {
    const plan = this.viewPlan;
    this.closeViewModal();
    if (plan) {
      this.openEditModal(plan);
    }
  }

  onFileSelected(event: any): void {
    const files = event.target.files;
    if (files) {
      for (let i = 0; i < files.length; i++) {
        const file = files[i];
        this.selectedImages.push(file);
        
        // Create preview
        const reader = new FileReader();
        reader.onload = (e: any) => {
          this.imagePreviews.push(e.target.result);
        };
        reader.readAsDataURL(file);
      }
    }
  }

  removeImage(index: number): void {
    const preview = this.imagePreviews[index];
    this.imagePreviews.splice(index, 1);
    
    // Check if this was an existing server image URL
    const existingIndex = this.existingImageUrls.indexOf(preview);
    if (existingIndex !== -1) {
      this.existingImageUrls.splice(existingIndex, 1);
    } else {
      // It's a newly added file — find the offset
      const newFileIndex = index - this.existingImageUrls.length;
      if (newFileIndex >= 0 && newFileIndex < this.selectedImages.length) {
        this.selectedImages.splice(newFileIndex, 1);
      }
    }
  }

  savePlan(): void {
    if (this.planForm.invalid) {
      Object.keys(this.planForm.controls).forEach(key => {
        this.planForm.get(key)?.markAsTouched();
      });
      const missing = Object.keys(this.planForm.controls)
        .filter(k => this.planForm.get(k)?.invalid)
        .join(', ');
      this.error = `Please fix the following fields: ${missing}`;
      return;
    }

    const formValue = this.planForm.value;
    this.isLoading = true;
    
    if (this.isEditMode && this.selectedPlan) {
      // Update existing plan
      const updateData: UpdatePlanDto = {
        planName: formValue.planName,
        description: formValue.description,
        saleRate: formValue.saleRate,
        discountRate: formValue.discountRate,
        durationInDays: formValue.durationInDays,
        productType: formValue.productType,
        planType: formValue.planType,
        newImages: this.selectedImages,
        existingImages: this.existingImageUrls
      };
      
      this.planService.updatePlan(this.selectedPlan.id, updateData).subscribe({
        next: (updatedPlan) => {
          const index = this.plans.findIndex(p => p.id === this.selectedPlan!.id);
          if (index !== -1) {
            this.plans[index] = {
              ...updatedPlan,
              createdDate: new Date(updatedPlan.createdDate),
              updatedDate: new Date(updatedPlan.updatedDate)
            };
          }
          this.filteredPlans = [...this.plans];
          this.closeModal();
          this.isLoading = false;
        },
        error: (error) => {
          console.error('Error updating plan:', error);
          this.error = 'Failed to update plan. Please try again.';
          this.isLoading = false;
        }
      });
    } else {
      // Add new plan
      const newPlanData: CreatePlanDto = {
        planName: formValue.planName,
        description: formValue.description,
        images: this.selectedImages,
        saleRate: formValue.saleRate,
        discountRate: formValue.discountRate,
        durationInDays: formValue.durationInDays,
        productType: formValue.productType,
        planType: formValue.planType
      };
      
      this.planService.createPlan(newPlanData).subscribe({
        next: (newPlan) => {
          const plan = {
            ...newPlan,
            createdDate: new Date(newPlan.createdDate),
            updatedDate: new Date(newPlan.updatedDate)
          };
          this.plans.unshift(plan);
          this.filteredPlans = [...this.plans];
          this.closeModal();
          this.isLoading = false;
        },
        error: (error) => {
          console.error('Error creating plan:', error);
          this.error = 'Failed to create plan. Please try again.';
          this.isLoading = false;
        }
      });
    }
  }

  deletePlan(plan: Plan): void {
    if (confirm(`Are you sure you want to delete plan ${plan.id}?`)) {
      this.isLoading = true;
      
      this.planService.deletePlan(plan.id).subscribe({
        next: () => {
          this.plans = this.plans.filter(p => p.id !== plan.id);
          this.filteredPlans = [...this.plans];
          this.isLoading = false;
        },
        error: (error) => {
          console.error('Error deleting plan:', error);
          this.error = 'Failed to delete plan. Please try again.';
          this.isLoading = false;
        }
      });
    }
  }

  toggleDescription(planId: number): void {
    if (this.expandedDescriptions.has(planId)) {
      this.expandedDescriptions.delete(planId);
    } else {
      this.expandedDescriptions.add(planId);
    }
  }

  calculateFinalPrice(plan: Plan): number {
    return plan.saleRate - (plan.saleRate * plan.discountRate / 100);
  }

  getImageUrl(imageUrl: string): string {
    if (!imageUrl) return '';
    // If it's a data URL (base64 preview) or full URL, return as-is
    if (imageUrl.startsWith('data:') || imageUrl.startsWith('http')) {
      return imageUrl;
    }
    // Prefix relative paths with server base URL
    return `${SERVER_BASE_URL}${imageUrl}`;
  }

  getFormControl(name: string) {
    return this.planForm.get(name);
  }
}
