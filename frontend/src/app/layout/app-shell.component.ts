import { AsyncPipe, DOCUMENT, NgFor, NgIf, NgSwitch, NgSwitchCase } from '@angular/common';
import { AfterViewChecked, Component, ElementRef, HostListener, Inject, OnDestroy, ViewChild } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Subscription, take } from 'rxjs';
import { AuthenticatedUser, UserRole } from '../core/models/api.models';
import { AuthService } from '../core/services/auth.service';
import { ThemeService } from '../shared/theme/theme.service';

interface NavigationItem {
  label: string;
  route: string;
  icon: 'grid' | 'users' | 'person' | 'audit';
  roles: UserRole[];
}

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [AsyncPipe, NgFor, NgIf, NgSwitch, NgSwitchCase, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app-shell.component.html',
  styleUrls: ['./app-shell.component.css']
})
export class AppShellComponent implements AfterViewChecked, OnDestroy {
  @ViewChild('menuButton') private menuButton?: ElementRef<HTMLButtonElement>;
  @ViewChild('drawer') private drawer?: ElementRef<HTMLElement>;

  readonly navigation: NavigationItem[] = [
    { label: 'Overview', route: '/app/dashboard', icon: 'grid', roles: ['Admin', 'User'] },
    { label: 'Users', route: '/app/users', icon: 'users', roles: ['Admin'] },
    { label: 'My profile', route: '/app/profile', icon: 'person', roles: ['Admin', 'User'] },
    { label: 'Audit log', route: '/app/audit', icon: 'audit', roles: ['Admin'] }
  ];
  readonly session$ = this.auth.session$;
  drawerOpen = false;
  private focusDrawerOnCheck = false;
  private logoutSubscription?: Subscription;

  constructor(
    readonly auth: AuthService,
    readonly theme: ThemeService,
    private readonly router: Router,
    @Inject(DOCUMENT) private readonly document: Document
  ) {}

  visibleNavigation(user: AuthenticatedUser | null): NavigationItem[] {
    return user ? this.navigation.filter((item) => item.roles.includes(user.role)) : [];
  }

  openDrawer(): void {
    this.drawerOpen = true;
    this.focusDrawerOnCheck = true;
    this.document.body.style.overflow = 'hidden';
  }

  closeDrawer(restoreFocus = true): void {
    if (!this.drawerOpen) return;
    this.drawerOpen = false;
    this.document.body.style.overflow = '';
    if (restoreFocus) queueMicrotask(() => this.menuButton?.nativeElement.focus());
  }

  navigateFromDrawer(): void {
    this.closeDrawer(false);
  }

  signOut(): void {
    this.logoutSubscription?.unsubscribe();
    this.logoutSubscription = this.auth.logout().pipe(take(1)).subscribe({
      complete: () => void this.router.navigate(['/login'])
    });
  }

  drawerOverlayClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeDrawer();
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.drawerOpen) this.closeDrawer();
  }

  @HostListener('document:keydown.tab', ['$event'])
  trapDrawerFocus(event: KeyboardEvent): void {
    if (!this.drawerOpen || !this.drawer) return;
    const focusable = Array.from(this.drawer.nativeElement.querySelectorAll<HTMLElement>(
      'button:not([disabled]), a[href], [tabindex]:not([tabindex="-1"])'
    )).filter((element) => !element.hasAttribute('hidden'));
    if (focusable.length === 0) return;
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    if (event.shiftKey && this.document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && this.document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  }

  ngAfterViewChecked(): void {
    if (this.focusDrawerOnCheck && this.drawer) {
      this.focusDrawerOnCheck = false;
      this.drawer.nativeElement.querySelector<HTMLElement>('button, a[href]')?.focus();
    }
  }

  ngOnDestroy(): void {
    this.logoutSubscription?.unsubscribe();
    this.document.body.style.overflow = '';
  }
}
