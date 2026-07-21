import { Routes } from '@angular/router';
import { adminGuard, authGuard } from './core/guards/auth.guard';
import { AppShellComponent } from './layout/app-shell.component';

export const routes: Routes = [
  {
    path: '',
    title: 'User Management System',
    loadComponent: () => import('./features/auth/landing.component').then((module) => module.LandingComponent)
  },
  {
    path: 'login',
    title: 'Sign in',
    loadComponent: () => import('./features/auth/login.component').then((module) => module.LoginComponent)
  },
  {
    path: 'signup',
    title: 'Create account',
    loadComponent: () => import('./features/auth/signup.component').then((module) => module.SignupComponent)
  },
  {
    path: 'app',
    component: AppShellComponent,
    canActivate: [authGuard],
    children: [
      {
        path: 'dashboard',
        title: 'Dashboard',
        loadComponent: () => import('./features/dashboard/dashboard.component').then((module) => module.DashboardComponent)
      },
      {
        path: 'users',
        title: 'Users',
        canActivate: [adminGuard],
        loadComponent: () => import('./features/users/user-list.component').then((module) => module.UserListComponent)
      },
      {
        path: 'profile',
        title: 'My profile',
        loadComponent: () => import('./features/profile/profile.component').then((module) => module.ProfileComponent)
      },
      {
        path: 'audit',
        title: 'Audit log',
        canActivate: [adminGuard],
        loadComponent: () => import('./features/audit/audit-list.component').then((module) => module.AuditListComponent)
      },
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' }
    ]
  },
  { path: '**', redirectTo: '' }
];
