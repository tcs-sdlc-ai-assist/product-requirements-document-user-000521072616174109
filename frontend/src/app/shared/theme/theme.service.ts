import { DOCUMENT } from '@angular/common';
import { Injectable, Inject, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly storageKey = 'ums-theme';
  readonly theme = signal<Theme>(this.initialTheme());

  constructor(@Inject(DOCUMENT) private readonly document: Document) {
    this.apply(this.theme());
  }

  toggle(): void { this.setTheme(this.theme() === 'dark' ? 'light' : 'dark'); }

  setTheme(theme: Theme): void {
    this.theme.set(theme);
    this.apply(theme);
    try { localStorage.setItem(this.storageKey, theme); } catch { /* storage may be unavailable */ }
  }

  private initialTheme(): Theme {
    try {
      const saved = localStorage.getItem(this.storageKey);
      if (saved === 'light' || saved === 'dark') return saved;
    } catch { /* use OS preference */ }
    return typeof window !== 'undefined' && window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  }

  private apply(theme: Theme): void { this.document.documentElement.dataset['theme'] = theme; }
}
