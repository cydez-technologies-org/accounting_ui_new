import { Component, OnInit, inject } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { AppVersionService } from '../../services/app-version.service';
import { AppVersion } from '../../models/app-version.model';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-version-list',
  standalone: false,
  templateUrl: './version-list.component.html',
  styleUrls: ['./version-list.component.scss']
})
export class VersionListComponent implements OnInit {
  private readonly versionService = inject(AppVersionService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  versions: AppVersion[] = [];
  loading = false;
  showForm = false;
  editingVersion: AppVersion | null = null;
  isSaving = false;

  versionForm!: FormGroup;

  platformOptions = ['android', 'ios'];

  ngOnInit(): void {
    this.initForm();
    this.loadVersions();
  }

  initForm(): void {
    this.versionForm = this.fb.group({
      platform: ['android', Validators.required],
      minVersion: ['1.0.0', [Validators.required, Validators.pattern(/^\d+\.\d+\.\d+$/)]],
      latestVersion: ['1.0.0', [Validators.required, Validators.pattern(/^\d+\.\d+\.\d+$/)]],
      forceUpdate: [false],
      updateMessage: ['']
    });
  }

  loadVersions(): void {
    this.loading = true;
    this.versionService.getAll().subscribe({
      next: (data) => {
        this.versions = data;
        this.loading = false;
      },
      error: () => {
        this.toast.error('Failed to load versions.');
        this.loading = false;
      }
    });
  }

  openAddForm(): void {
    this.editingVersion = null;
    this.versionForm.reset({
      platform: 'android',
      minVersion: '1.0.0',
      latestVersion: '1.0.0',
      forceUpdate: false,
      updateMessage: ''
    });
    this.versionForm.controls['platform'].enable();
    this.showForm = true;
  }

  openEditForm(version: AppVersion): void {
    this.editingVersion = version;
    this.versionForm.patchValue({
      platform: version.platform,
      minVersion: version.minVersion,
      latestVersion: version.latestVersion,
      forceUpdate: version.forceUpdate,
      updateMessage: version.updateMessage || ''
    });
    this.versionForm.controls['platform'].disable();
    this.showForm = true;
  }

  closeForm(): void {
    this.showForm = false;
    this.editingVersion = null;
  }

  submitForm(): void {
    if (this.versionForm.invalid) {
      this.versionForm.markAllAsTouched();
      return;
    }
    if (this.isSaving) return;
    this.isSaving = true;

    const rawValue = this.versionForm.getRawValue();

    if (this.editingVersion) {
      const { minVersion, latestVersion, forceUpdate, updateMessage } = rawValue;
      this.versionService.update(this.editingVersion.id, { minVersion, latestVersion, forceUpdate, updateMessage }).subscribe({
        next: () => {
          this.toast.success('Version updated successfully.');
          this.showForm = false;
          this.editingVersion = null;
          this.isSaving = false;
          this.loadVersions();
        },
        error: () => {
          this.toast.error('Failed to update version.');
          this.isSaving = false;
        }
      });
    } else {
      this.versionService.create(rawValue).subscribe({
        next: () => {
          this.toast.success('Version created successfully.');
          this.showForm = false;
          this.isSaving = false;
          this.loadVersions();
        },
        error: (err) => {
          const msg = err.error?.Message || err.error?.message || 'Failed to create version.';
          this.toast.error(msg);
          this.isSaving = false;
        }
      });
    }
  }

  getPlatformIcon(platform: string): string {
    return platform === 'android' ? 'bi-android2' : 'bi-apple';
  }
}
