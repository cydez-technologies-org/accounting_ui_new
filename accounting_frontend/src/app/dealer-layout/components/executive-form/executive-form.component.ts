import { Component, EventEmitter, Input, Output, OnInit, OnChanges, SimpleChanges, inject } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ExecutiveService, CreateExecutiveDto, UpdateExecutiveDto } from '../../services/executive.service';
import { AuthService } from '../../../auth/services/auth.service';

@Component({
  selector: 'app-executive-form',
  standalone: false,
  templateUrl: './executive-form.component.html',
  styleUrls: ['./executive-form.component.scss']
})
export class ExecutiveFormComponent implements OnInit, OnChanges {
  @Input() executiveId?: number;
  @Output() onClose = new EventEmitter<void>();
  @Output() onSave = new EventEmitter<void>();

  private fb = inject(FormBuilder);
  private executiveService = inject(ExecutiveService);
  private authService = inject(AuthService);

  executiveForm!: FormGroup;
  isLoading = false;
  errorMessage = '';
  successMessage = '';
  dealerId: number | null = null;

  ngOnInit() {
    console.log('Executive Form initialized with ID:', this.executiveId);
    this.initForm();

    this.dealerId = this.authService.getDealerId();

    if (this.executiveId) {
      console.log('Loading executive with ID:', this.executiveId);
      this.loadExecutive();
    }
  }

  ngOnChanges(changes: SimpleChanges) {
    if (changes['executiveId'] && !changes['executiveId'].firstChange && this.executiveForm) {
      console.log('ExecutiveId changed to:', changes['executiveId'].currentValue);
      if (this.executiveId) {
        this.loadExecutive();
      } else {
        this.executiveForm.reset();
      }
    }
  }

  initForm() {
    this.executiveForm = this.fb.group({
      name: ['', [Validators.required, Validators.maxLength(200)]],
      executiveCode: [{ value: 'Auto-generated', disabled: true }],
      city: ['', [Validators.maxLength(120)]],
      status: ['Active', [Validators.maxLength(50)]],
      mobileNumber: ['', [Validators.pattern(/^[0-9]{10}$/)]],
      email: ['', [Validators.email, Validators.maxLength(150)]]
    });
  }

  loadExecutive() {
    if (!this.executiveId) return;

    console.log('Fetching executive data for ID:', this.executiveId);
    this.isLoading = true;
    this.errorMessage = '';
    this.executiveService.getById(this.executiveId).subscribe({
      next: (executive) => {
        console.log('Executive data loaded:', executive);
        this.executiveForm.patchValue({
          name: executive.name,
          executiveCode: executive.executiveCode,
          city: executive.city || '',
          status: executive.status || 'Active',
          mobileNumber: executive.mobileNumber || '',
          email: executive.email || ''
        });
        this.dealerId = executive.dealerId;
        this.isLoading = false;
      },
      error: (error) => {
        this.errorMessage = 'Failed to load executive details';
        this.isLoading = false;
        console.error('Error loading executive:', error);
        console.error('Error details:', error.error);
      }
    });
  }

  onSubmit() {
    if (this.executiveForm.invalid) {
      this.executiveForm.markAllAsTouched();
      return;
    }

    this.isLoading = true;
    this.errorMessage = '';
    this.successMessage = '';

    if (!this.dealerId) {
      this.errorMessage = 'Dealer context not found. Please sign in again.';
      this.isLoading = false;
      return;
    }

    const formValue = this.executiveForm.value;

    if (this.executiveId) {
      // Update existing executive
      const updateDto: UpdateExecutiveDto = {
        name: formValue.name,
        dealerId: this.dealerId,
        city: formValue.city || undefined,
        status: formValue.status || 'Active',
        mobileNumber: formValue.mobileNumber || undefined,
        email: formValue.email || undefined
      };

      this.executiveService.update(this.executiveId, updateDto).subscribe({
        next: () => {
          this.successMessage = 'Executive updated successfully';
          this.isLoading = false;
          setTimeout(() => {
            this.onSave.emit();
            this.close();
          }, 1000);
        },
        error: (error) => {
          this.errorMessage = error.error?.message || 'Failed to update executive';
          this.isLoading = false;
          console.error('Error updating executive:', error);
        }
      });
    } else {
      // Create new executive
      const createDto: CreateExecutiveDto = {
        name: formValue.name,
        dealerId: this.dealerId,
        city: formValue.city || undefined,
        status: formValue.status || 'Active',
        mobileNumber: formValue.mobileNumber || undefined,
        email: formValue.email || undefined
      };

      console.log('Creating executive with data:', createDto);
      console.log('Current auth token:', localStorage.getItem('billing.auth.token') || sessionStorage.getItem('billing.auth.token'));

      this.executiveService.create(createDto).subscribe({
        next: () => {
          this.successMessage = 'Executive created successfully';
          this.isLoading = false;
          setTimeout(() => {
            this.onSave.emit();
            this.close();
          }, 1000);
        },
        error: (error) => {
          console.error('Full error object:', error);
          console.error('Error status:', error.status);
          console.error('Error message:', error.message);
          console.error('Error details:', error.error);
          
          if (error.status === 401) {
            this.errorMessage = 'Unauthorized: Please login again';
          } else if (error.status === 0) {
            this.errorMessage = 'Network error: Unable to connect to server. Please check if backend is running.';
          } else if (error.error?.message) {
            this.errorMessage = error.error.message;
          } else if (error.error?.errors) {
            // Validation errors
            const validationErrors = Object.values(error.error.errors).flat().join(', ');
            this.errorMessage = `Validation failed: ${validationErrors}`;
          } else {
            this.errorMessage = error.message || 'Failed to create executive';
          }
          
          this.isLoading = false;
        }
      });
    }
  }

  close() {
    this.onClose.emit();
  }

  getFieldError(fieldName: string): string {
    const field = this.executiveForm.get(fieldName);
    if (!field || !field.touched || !field.errors) return '';

    if (field.errors['required']) return 'This field is required';
    if (field.errors['maxlength']) return `Maximum ${field.errors['maxlength'].requiredLength} characters`;
    if (field.errors['email']) return 'Invalid email address';
    if (field.errors['pattern']) return 'Invalid phone number (10 digits required)';

    return '';
  }
}
