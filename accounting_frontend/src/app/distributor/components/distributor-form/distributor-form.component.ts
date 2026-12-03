import { Component, Input, Output, EventEmitter, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { DistributorService } from '../../services/distributor.service';
import { Distributor } from '../../models/distributor.model';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';

@Component({
  selector: 'app-distributor-form',
  standalone: false,
  templateUrl: './distributor-form.component.html',
  styleUrls: ['./distributor-form.component.scss']
})
export class DistributorFormComponent implements OnInit {
  @Input() distributor: Distributor | null = null;
  @Output() onClose = new EventEmitter<void>();
  @Output() onSuccess = new EventEmitter<string>();

  distributorForm!: FormGroup;
  isEditMode = false;
  submitting = false;
  errorMessage = '';
  selectedLogo: File | null = null;
  logoPreview: string | null = null;

  constructor(
    private fb: FormBuilder,
    private distributorService: DistributorService
  ) {}

  ngOnInit(): void {
    this.isEditMode = !!this.distributor;
    this.initializeForm();
  }

  initializeForm(): void {
    this.distributorForm = this.fb.group({
      companyName: [this.distributor?.companyName || '', [Validators.required, Validators.maxLength(200)]],
      address: [this.distributor?.address || '', Validators.maxLength(500)],
      email: [this.distributor?.email || '', [Validators.email, Validators.maxLength(150)]],
      phoneNumber: [this.distributor?.phoneNumber || '', [Validators.maxLength(20)]],
      location: [this.distributor?.location || '', Validators.maxLength(100)],
      contactPersonName: [this.distributor?.contactPersonName || '', Validators.maxLength(200)],
      contactPersonEmail: [this.distributor?.contactPersonEmail || '', [Validators.email, Validators.maxLength(150)]],
      contactPersonPhone: [this.distributor?.contactPersonPhone || '', Validators.maxLength(20)],
      businessType: [this.distributor?.businessType || '', Validators.maxLength(100)],
      gstin: [this.distributor?.gstin || '', [Validators.maxLength(15), Validators.pattern(/^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z]{1}[1-9A-Z]{1}Z[0-9A-Z]{1}$/)]],
      domain: [this.distributor?.domain || '', [Validators.maxLength(253), Validators.pattern(/^[a-zA-Z0-9]([a-zA-Z0-9-]*[a-zA-Z0-9])?(\.[a-zA-Z0-9]([a-zA-Z0-9-]*[a-zA-Z0-9])?)*$/)]],
    });
  }

  onSubmit(): void {
    if (this.distributorForm.invalid) {
      this.distributorForm.markAllAsTouched();
      return;
    }

    this.submitting = true;
    this.errorMessage = '';

    const formValue = { ...this.distributorForm.value };
    if (this.selectedLogo) {
      formValue.logo = this.selectedLogo;
    }

    if (this.isEditMode && this.distributor) {
      this.distributorService.updateDistributor(this.distributor.id, formValue).subscribe({
        next: (response) => {
          this.onSuccess.emit(response.message || 'Distributor updated successfully');
          this.submitting = false;
        },
        error: (error) => {
          this.errorMessage = error.error?.message || 'Failed to update distributor';
          this.submitting = false;
        }
      });
    } else {
      this.distributorService.createDistributor(formValue).subscribe({
        next: (response) => {
          this.onSuccess.emit(response.message || 'Distributor created successfully');
          this.submitting = false;
        },
        error: (error) => {
          this.errorMessage = error.error?.message || 'Failed to create distributor';
          this.submitting = false;
        }
      });
    }
  }

  onLogoSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files[0]) {
      const file = input.files[0];

      // File type validation
      const allowedTypes = ['image/png', 'image/jpeg', 'image/jpg', 'image/webp', 'image/svg+xml'];
      if (!allowedTypes.includes(file.type)) {
        this.errorMessage = 'Only PNG, JPG, WebP or SVG files are allowed';
        input.value = '';
        return;
      }

      // File size validation (max 1MB)
      if (file.size > 1 * 1024 * 1024) {
        this.errorMessage = 'Logo file size must be less than 1MB';
        input.value = '';
        return;
      }

      // For SVG, skip dimension check
      if (file.type === 'image/svg+xml') {
        this.selectedLogo = file;
        const reader = new FileReader();
        reader.onload = (e) => { this.logoPreview = e.target?.result as string; };
        reader.readAsDataURL(file);
        this.errorMessage = '';
        return;
      }

      // Dimension validation (max 512x512, min 64x64)
      const img = new Image();
      img.onload = () => {
        if (img.width > 512 || img.height > 512) {
          this.errorMessage = 'Logo dimensions must be 512×512 pixels or smaller';
          input.value = '';
          return;
        }
        if (img.width < 64 || img.height < 64) {
          this.errorMessage = 'Logo dimensions must be at least 64×64 pixels';
          input.value = '';
          return;
        }
        this.selectedLogo = file;
        this.errorMessage = '';
        const reader = new FileReader();
        reader.onload = (e) => { this.logoPreview = e.target?.result as string; };
        reader.readAsDataURL(file);
      };
      img.onerror = () => {
        this.errorMessage = 'Unable to read image file';
        input.value = '';
      };
      img.src = URL.createObjectURL(file);
    }
  }

  removeLogo(): void {
    this.selectedLogo = null;
    this.logoPreview = null;
    if (this.distributor) {
      this.distributor = { ...this.distributor, logoUrl: undefined };
    }
  }

  getFullLogoUrl(url?: string): string {
    if (!url) return '';
    if (url.startsWith('http')) return url;
    return `${SERVER_BASE_URL}${url}`;
  }

  cancel(): void {
    this.onClose.emit();
  }
}
