import { DatePipe, NgIf } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { User } from '../../core/models/api.models';
import { ProfileApiService } from '../../core/services/profile-api.service';
import { UiComponent } from '../../shared/ui/ui.component';

const passwordPolicy = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{12,128}$/;
const matchingPasswords: ValidatorFn = (group): ValidationErrors | null => {
  const newPassword = group.get('newPassword')?.value;
  const confirmPassword = group.get('confirmPassword')?.value;
  return newPassword && confirmPassword && newPassword !== confirmPassword ? { passwordMismatch: true } : null;
};

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [DatePipe, NgIf, ReactiveFormsModule, UiComponent],
  templateUrl: './profile.component.html',
  styleUrls: ['./profile.component.css']
})
export class ProfileComponent implements OnInit {
  readonly profileForm = new FormGroup({
    address: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(250)] }),
    city: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] }),
    country: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/^[A-Z]{2}$/)] }),
    aadhaarNumber: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/^\d{12}$/)] }),
    panNumber: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/^[A-Z]{5}\d{4}[A-Z]$/)] }),
    education: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] })
  });
  readonly passwordForm = new FormGroup({
    currentPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(12), Validators.maxLength(128)] }),
    newPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(passwordPolicy)] }),
    confirmPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] })
  }, { validators: matchingPasswords });

  profile: User | null = null;
  etag = '';
  loading = true;
  savingProfile = false;
  savingPassword = false;
  profileError = '';
  passwordError = '';
  profileSuccess = '';
  passwordSuccess = '';

  constructor(private readonly profileApi: ProfileApiService, private readonly router: Router) {}

  ngOnInit(): void { this.loadProfile(); }

  loadProfile(): void {
    this.loading = true;
    this.profileError = '';
    this.profileApi.get().subscribe({
      next: (response) => {
        this.profile = response.body;
        this.etag = response.etag ?? '';
        this.profileForm.patchValue({
          address: response.body.address,
          city: response.body.city,
          country: response.body.country,
          education: response.body.education,
          aadhaarNumber: '',
          panNumber: ''
        });
        this.loading = false;
      },
      error: (error: unknown) => { this.profileError = this.errorMessage(error, 'We could not load your profile.'); this.loading = false; }
    });
  }

  saveProfile(): void {
    this.profileError = '';
    this.profileSuccess = '';
    this.profileForm.controls.country.setValue(this.profileForm.controls.country.value.toUpperCase());
    this.profileForm.controls.panNumber.setValue(this.profileForm.controls.panNumber.value.toUpperCase());
    if (this.profileForm.invalid || !this.etag) { this.profileForm.markAllAsTouched(); return; }
    this.savingProfile = true;
    this.profileApi.update(this.profileForm.getRawValue(), this.etag).subscribe({
      next: (response) => {
        this.profile = response.body;
        this.etag = response.etag ?? this.etag;
        this.profileForm.patchValue({ ...response.body, aadhaarNumber: '', panNumber: '' });
        this.profileForm.markAsPristine();
        this.profileSuccess = 'Profile details saved.';
        this.savingProfile = false;
      },
      error: (error: unknown) => { this.profileError = this.errorMessage(error, 'We could not save your profile.'); this.savingProfile = false; }
    });
  }

  changePassword(): void {
    this.passwordError = '';
    this.passwordSuccess = '';
    if (this.passwordForm.invalid) { this.passwordForm.markAllAsTouched(); return; }
    this.savingPassword = true;
    this.profileApi.changePassword(this.passwordForm.getRawValue()).subscribe({
      next: () => {
        this.passwordForm.reset();
        this.passwordSuccess = 'Your password was changed. Please sign in again.';
        this.savingPassword = false;
        void this.router.navigate(['/login']);
      },
      error: (error: unknown) => { this.passwordError = this.errorMessage(error, 'We could not change your password.'); this.savingPassword = false; }
    });
  }

  fieldInvalid(form: FormGroup, name: string): boolean { const control = form.get(name); return !!control && control.invalid && control.touched; }

  private errorMessage(error: unknown, fallback: string): string {
    if (!(error instanceof HttpErrorResponse)) return fallback;
    switch (error.status) {
      case 400: return 'The request could not be processed. Check the entered details and try again.';
      case 401: return 'Your current password was not accepted.';
      case 404: return 'Your profile is no longer available. Sign in again or contact an administrator.';
      case 409: return fallback.includes('password') ? 'Your new password cannot match your current password. Choose a different password.' : 'This profile changed elsewhere. Reload your profile and try again.';
      case 422: return 'Review the highlighted fields and try again.';
      case 428: return 'Your profile version is unavailable. Reload your profile before saving.';
      default: return fallback;
    }
  }
}
