import { DatePipe, NgFor, NgIf } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { EMPTY, Subject, Subscription, catchError, forkJoin, map, of, startWith, switchMap, tap } from 'rxjs';
import { AuditLog, PagedResult, User, UserSummary } from '../../core/models/api.models';
import { AuditApiService } from '../../core/services/audit-api.service';
import { AuthService } from '../../core/services/auth.service';
import { ProfileApiService } from '../../core/services/profile-api.service';
import { UserApiService } from '../../core/services/user-api.service';
import { StatusTone, UiComponent } from '../../shared/ui/ui.component';

interface DashboardMetric {
  label: string;
  value: string;
  detail: string;
  tone: StatusTone;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [DatePipe, NgFor, NgIf, RouterLink, UiComponent],
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.css']
})
export class DashboardComponent implements OnInit, OnDestroy {
  profile: User | null = null;
  userPage: PagedResult<UserSummary> | null = null;
  audits: AuditLog[] = [];
  auditTotal = 0;
  loading = true;
  error = '';
  userDirectoryUnavailable = false;
  auditUnavailable = false;

  private readonly refresh$ = new Subject<void>();
  private readonly subscriptions = new Subscription();

  constructor(
    readonly auth: AuthService,
    private readonly profileApi: ProfileApiService,
    private readonly usersApi: UserApiService,
    private readonly auditApi: AuditApiService,
    private readonly router: Router
  ) {}

  ngOnInit(): void {
    this.subscriptions.add(
      this.refresh$.pipe(
        startWith(void 0),
        tap(() => this.reset()),
        switchMap(() => {
          const session = this.auth.currentUser();
          if (!session) {
            this.error = 'Your session is no longer available. Please sign in again.';
            this.loading = false;
            return EMPTY;
          }

          const profile$ = this.profileApi.get().pipe(map((response) => response.body));
          const users$ = session.role === 'Admin'
            ? this.usersApi.search({ page: 1, pageSize: 100, status: 'all' }).pipe(catchError(() => of(null)))
            : of(null);
          const audits$ = session.role === 'Admin'
            ? this.auditApi.search({ page: 1, pageSize: 6, sortOrder: 'desc' }).pipe(catchError(() => of(null)))
            : of(null);

          return forkJoin({ profile: profile$, users: users$, audit: audits$ }).pipe(
            catchError(() => {
              this.error = 'We could not load your workspace summary. Check your connection and try again.';
              this.loading = false;
              return EMPTY;
            })
          );
        })
      ).subscribe((result) => {
        this.profile = result.profile;
        this.userPage = result.users;
        this.audits = result.audit?.items ?? [];
        this.auditTotal = result.audit?.total ?? 0;
        this.userDirectoryUnavailable = this.isAdmin && result.users === null;
        this.auditUnavailable = this.isAdmin && result.audit === null;
        this.loading = false;
      })
    );
  }

  get isAdmin(): boolean {
    return this.auth.currentUser()?.role === 'Admin';
  }

  get displayName(): string {
    return this.auth.currentUser()?.username ?? 'there';
  }

  get metrics(): DashboardMetric[] {
    if (!this.profile) return [];
    const base: DashboardMetric[] = [
      {
        label: 'Account status',
        value: this.profile.isActive ? 'Active' : 'Inactive',
        detail: this.profile.isActive ? 'Your account is available for sign-in.' : 'Account access is currently restricted.',
        tone: this.profile.isActive ? 'success' : 'warning'
      },
      { label: 'Profile location', value: this.profile.country, detail: this.profile.city || 'No city is recorded.', tone: 'neutral' },
      { label: 'Profile version', value: String(this.profile.version), detail: `Last updated ${this.profile.updatedAt}`, tone: 'info' }
    ];

    if (!this.isAdmin) return base;

    return [
      { label: 'Directory records', value: String(this.userPage?.total ?? 0), detail: this.userPage ? 'All records, including inactive accounts.' : 'Directory summary is unavailable.', tone: 'info' },
      { label: 'Active in retrieved page', value: String(this.activeUsersOnPage), detail: this.userPage ? `Of ${this.userPage.items.length} records retrieved.` : 'Directory summary is unavailable.', tone: 'success' },
      { label: 'Audit events', value: String(this.auditTotal), detail: this.auditUnavailable ? 'Audit summary is unavailable.' : 'Total recorded events.', tone: 'neutral' },
      ...base.slice(0, 1)
    ];
  }

  get activeUsersOnPage(): number {
    return this.userPage?.items.filter((user) => user.isActive).length ?? 0;
  }

  get auditSuccessRate(): number {
    if (this.audits.length === 0) return 0;
    return Math.round((this.audits.filter((event) => event.status === 'success').length / this.audits.length) * 100);
  }

  get gaugeOffset(): number {
    return 201 - (201 * this.auditSuccessRate) / 100;
  }

  retry(): void {
    this.refresh$.next();
  }

  goTo(route: string): void {
    void this.router.navigate([route]);
  }

  auditTone(status: AuditLog['status']): StatusTone {
    return status === 'success' ? 'success' : 'error';
  }

  readableAction(action: AuditLog['action']): string {
    return action.toLowerCase().replace(/_/g, ' ');
  }

  trackAudit(_: number, audit: AuditLog): string {
    return audit.id;
  }

  ngOnDestroy(): void {
    this.subscriptions.unsubscribe();
  }

  private reset(): void {
    this.loading = true;
    this.error = '';
    this.profile = null;
    this.userPage = null;
    this.audits = [];
    this.auditTotal = 0;
    this.userDirectoryUnavailable = false;
    this.auditUnavailable = false;
  }
}
