import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, catchError, of, takeUntil } from 'rxjs';
import { User } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { UserApiService } from '../../core/services/user-api.service';
import { UiComponent } from '../../shared/ui/ui.component';

@Component({ selector: 'app-user-detail', standalone: true, imports: [CommonModule, UiComponent], templateUrl: './user-detail.component.html', styles: [':host { display: block; }.detail-page { max-width: 820px; }.detail-header { display:flex; justify-content:space-between; align-items:flex-start; gap:var(--space-4); margin-bottom:var(--space-6); }.eyebrow { margin:0 0 var(--space-2); color:var(--foreground-muted); font-size:var(--text-xs); font-weight:600; letter-spacing:.08em; text-transform:uppercase; }.detail-header h1 { margin:0; }.detail-header p { margin:var(--space-2) 0 0; color:var(--foreground-muted); }.identity-card { display:grid; gap:var(--space-5); padding:var(--space-6); border:1px solid var(--border); border-radius:var(--radius-md); background:var(--surface); }.details { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); gap:var(--space-4) var(--space-6); margin:0; }.details div { border-bottom:1px solid var(--border); padding-bottom:var(--space-3); }.details dt { color:var(--foreground-muted); font-size:var(--text-xs); font-weight:600; letter-spacing:.04em; text-transform:uppercase; }.details dd { margin:var(--space-1) 0 0; font-variant-numeric:tabular-nums; }.actions { display:flex; flex-wrap:wrap; gap:var(--space-3); }.notice { margin:0 0 var(--space-5); border:1px solid var(--error-fg); border-radius:var(--radius-sm); background:var(--error-bg); color:var(--error-fg); padding:var(--space-3) var(--space-4); }.confirm-copy { margin:0; color:var(--foreground-muted); } @media (max-width:600px) { .detail-header { flex-direction:column; }.details { grid-template-columns:1fr; } }'] })
export class UserDetailComponent implements OnInit, OnDestroy {
  user: User | null = null; loading = true; error = ''; confirmDeactivation = false; processing = false;
  private etag: string | null = null;
  private readonly destroy$ = new Subject<void>();
  constructor(private readonly route: ActivatedRoute, private readonly router: Router, private readonly users: UserApiService, private readonly auth: AuthService) {}
  get isAdmin(): boolean { return this.auth.isAdmin(); }
  ngOnInit(): void { this.load(); }
  ngOnDestroy(): void { this.destroy$.next(); this.destroy$.complete(); }
  load(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id || id === 'new') { void this.router.navigate(['/app/users']); return; }
    this.loading = true; this.error = '';
    this.users.getById(id).pipe(catchError((error: unknown) => { this.error = this.loadError(error); return of(null); }), takeUntil(this.destroy$)).subscribe((response) => { this.loading = false; if (response) { this.user = response.body; this.etag = response.etag; } });
  }
  edit(): void { if (this.user) void this.router.navigate(['/app/users', this.user.id, 'edit']); }
  back(): void { void this.router.navigate(['/app/users']); }
  requestDeactivate(): void { this.confirmDeactivation = true; }
  closeConfirmation(): void { this.confirmDeactivation = false; }
  deactivate(): void {
    if (!this.user || !this.etag) { this.error = 'The record version is unavailable. Reload the user before deactivating.'; return; }
    this.processing = true;
    this.users.softDelete(this.user.id, this.etag).pipe(catchError((error: unknown) => { this.error = this.deactivationError(error); return of(null); }), takeUntil(this.destroy$)).subscribe((result) => { this.processing = false; if (result !== null) { this.confirmDeactivation = false; void this.router.navigate(['/app/users']); } });
  }
  private status(error: unknown): number { return error instanceof HttpErrorResponse ? error.status : 0; }
  private loadError(error: unknown): string { switch (this.status(error)) { case 400: return 'This user link is invalid. Return to the directory and choose a user again.'; case 404: return 'This user is no longer available. Return to the directory.'; case 422: return 'The request could not be understood. Return to the directory and try again.'; default: return 'The user could not be loaded. Please try again.'; } }
  private deactivationError(error: unknown): string { switch (this.status(error)) { case 400: return 'The deactivation request could not be processed. Reload the user and try again.'; case 404: return 'This user no longer exists. Return to the directory and refresh the list.'; case 409: return 'This record changed elsewhere. Reload it before trying again.'; case 422: return 'The deactivation request is invalid. Reload the user and try again.'; case 428: return 'The record version is missing or invalid. Reload the user before deactivating.'; default: return 'The user could not be deactivated. Please try again.'; } }
}
