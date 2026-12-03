import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface Waiter {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  branchId: number | null;
  isActive: boolean;
  createdAt: string;
}

@Component({
  selector: 'app-kot-waiters',
  standalone: false,
  templateUrl: './kot-waiters.component.html',
  styleUrl: './kot-waiters.component.scss'
})
export class KotWaitersComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);

  waiters: Waiter[] = [];
  isLoading = true;
  loadError = '';

  showForm = false;
  showPassword = false;
  isSubmitting = false;
  formError = '';
  formSuccess = '';

  form: FormGroup = this.fb.group({
    fullName: ['', [Validators.required, Validators.minLength(2)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(6)]],
    phone: [''],
    branchId: [null]
  });

  ngOnInit(): void {
    this.loadWaiters();
  }

  loadWaiters(): void {
    this.isLoading = true;
    this.loadError = '';
    this.http.get<Waiter[]>(`${API_BASE_URL}/Waiter`).subscribe({
      next: data => {
        this.waiters = data;
        this.isLoading = false;
      },
      error: () => {
        this.loadError = 'Failed to load waiters. Please try again.';
        this.isLoading = false;
      }
    });
  }

  toggleForm(): void {
    this.showForm = !this.showForm;
    if (!this.showForm) {
      this.form.reset();
      this.formError = '';
      this.formSuccess = '';
    }
  }

  submitForm(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.isSubmitting = true;
    this.formError = '';
    this.formSuccess = '';

    const payload = {
      fullName: this.form.value.fullName,
      email: this.form.value.email,
      password: this.form.value.password,
      phone: this.form.value.phone || null,
      branchId: this.form.value.branchId || null
    };

    this.http.post(`${API_BASE_URL}/Waiter`, payload).subscribe({
      next: () => {
        this.isSubmitting = false;
        this.formSuccess = 'Waiter created successfully.';
        this.form.reset();
        this.loadWaiters();
        setTimeout(() => {
          this.showForm = false;
          this.formSuccess = '';
        }, 1500);
      },
      error: (err) => {
        this.isSubmitting = false;
        const errors = err?.error?.errors ?? err?.error?.Errors;
        this.formError = Array.isArray(errors)
          ? errors.join(' ')
          : (err?.error?.message ?? 'Failed to create waiter.');
      }
    });
  }

  toggleStatus(waiter: Waiter): void {
    this.http.put<{ message: string; isActive: boolean }>(
      `${API_BASE_URL}/Waiter/${waiter.id}/toggle`, {}
    ).subscribe({
      next: res => {
        waiter.isActive = res.isActive;
      },
      error: () => {}
    });
  }

  get f() { return this.form.controls; }
}
