import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, catchError, of, takeUntil } from 'rxjs';
import { CreateUserRequest, UpdateUserRequest, User } from '../../core/models/api.models';
import { UserApiService } from '../../core/services/user-api.service';
import { UiComponent } from '../../shared/ui/ui.component';

@Component({
  selector: 'app-user-editor',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, UiComponent],
  templateUrl: './user-editor.component.html',
  styleUrls: ['./user-editor.component.css']
})
export class UserEditorComponent implements OnInit, OnDestroy {
  readonly form = this.fb.nonNullable.group({
    username: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(64), Validators.pattern(/^[A-Za-z0-9._-]+$/)]],
    password: ['', [Validators.required, Validators.minLength(12), Validators.maxLength(128), Validators.pattern(/(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9])/)]],
    address: ['', [Validators.required, Validators.maxLength(250)]], city: ['', [Validators.required, Validators.maxLength(100)]],
    country: ['', [Validators.required, Validators.pattern(/^[A-Za-z]{2}$/)]], aadhaarNumber: ['', [Validators.required, Validators.pattern(/^\d{12}$/)]],
    panNumber: ['', [Validators.required, Validators.pattern(/^[A-Za-z]{5}\d{4}[A-Za-z]$/)]], education: ['', [Validators.required, Validators.maxLength(100)]], isActive: [true]
  });
  editing = false;
  loading = false;
  saving = false;
  error = '';
  conflict = false;
  user: User | null = null;
  private etag: string | null = null;
  private readonly destroy$ = new Subject<void>();

  constructor(private readonly fb: FormBuilder, private readonly route: ActivatedRoute, private readonly router: Router, private readonly users: UserApiService) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    this.editing = Boolean(id && id !== 'new');
    if (!this.editing || !id) return;
    this.loading = true;
    this.users.getById(id).pipe(catchError((error: unknown) => { this.error = this.requestError(error, 'load'); return of(null); }), takeUntil(this.destroy$)).subscribe((response) => {
      this.loading = false;
      if (!response) return;
      this.user = response.body;
      this.etag = response.etag;
      this.form.patchValue({ username: response.body.username, address: response.body.address, city: response.body.city, country: response.body.country, aadhaarNumber: '', panNumber: '', education: response.body.education, isActive: response.body.isActive, password: '' });
      this.form.controls.username.disable();
      this.form.controls.password.clearValidators();
      this.form.controls.password.addValidators([Validators.minLength(12), Validators.maxLength(128), Validators.pattern(/^(|(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9])).*$/)]);
      this.form.controls.password.updateValueAndValidity();
    });
  }

  ngOnDestroy(): void { this.destroy$.next(); this.destroy$.complete(); }

  submit(): void {
    this.conflict = false;
    this.error = '';
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.saving = true;
    if (!this.editing) {
      this.users.create(this.createRequest()).pipe(catchError((error: unknown) => { this.error = this.requestError(error, 'create'); return of(null); }), takeUntil(this.destroy$)).subscribe((response) => {
        this.saving = false;
        if (response) void this.router.navigate(['/app/users', response.body.id]);
      });
      return;
    }
    if (!this.user || !this.etag) { this.saving = false; this.conflict = true; this.error = 'The record version is unavailable. Reload the user before saving.'; return; }
    this.users.update(this.user.id, this.updateRequest(), this.etag).pipe(catchError((error: unknown) => {
      const status = this.status(error);
      this.conflict = status === 409 || status === 428;
      this.error = this.requestError(error, 'update');
      return of(null);
    }), takeUntil(this.destroy$)).subscribe((response) => {
      this.saving = false;
      if (response) { this.etag = response.etag; void this.router.navigate(['/app/users', response.body.id]); }
    });
  }

  reload(): void { void this.router.navigateByUrl(this.router.url); }
  cancel(): void { void this.router.navigate(this.editing && this.user ? ['/app/users', this.user.id] : ['/app/users']); }
  invalid(name: keyof typeof this.form.controls): boolean { const control = this.form.controls[name]; return control.invalid && (control.touched || control.dirty); }

  private createRequest(): CreateUserRequest { const value = this.form.getRawValue(); return { username: value.username.trim().toLowerCase(), password: value.password, address: value.address.trim(), city: value.city.trim(), country: value.country.trim().toUpperCase(), aadhaarNumber: value.aadhaarNumber, panNumber: value.panNumber.trim().toUpperCase(), education: value.education.trim() }; }
  private updateRequest(): UpdateUserRequest { const value = this.form.getRawValue(); return { address: value.address.trim(), city: value.city.trim(), country: value.country.trim().toUpperCase(), aadhaarNumber: value.aadhaarNumber, panNumber: value.panNumber.trim().toUpperCase(), education: value.education.trim(), isActive: value.isActive, ...(value.password ? { password: value.password } : {}) }; }
  private status(error: unknown): number { return error instanceof HttpErrorResponse ? error.status : 0; }
  private requestError(error: unknown, action: 'load' | 'create' | 'update'): string {
    switch (this.status(error)) {
      case 400: return 'The request could not be processed. Check the record details and try again.';
      case 404: return action === 'load' ? 'This user is no longer available. Return to the directory.' : 'This user no longer exists. Return to the directory and refresh the list.';
      case 409: return action === 'create' ? 'That username is already in use. Choose a different username.' : 'This record changed elsewhere. Reload it to review the latest version before saving.';
      case 422: return 'Some values are invalid. Review the highlighted fields and try again.';
      case 428: return 'The record version is missing or invalid. Reload the user before saving.';
      default: return action === 'load' ? 'The user could not be loaded. Please try again.' : `The user could not be ${action === 'create' ? 'created' : 'updated'}. Please try again.`;
    }
  }
}
