import { DOCUMENT, Injectable, effect, inject, signal } from '@angular/core';

export type ThemeMode = 'light' | 'dark';

export const THEME_STORAGE_KEY = 'forum-theme';
export const DARK_CLASS = 'app-dark';

// Light or dark. PrimeNG is told to use the dark palette while <html> has the app-dark class
// (darkModeSelector in app.config.ts). The first visit follows the system setting; a choice made
// with toggle() is saved and wins from then on. index.html applies the same rule before Angular
// starts, so the page never flashes the wrong theme.
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);

  readonly mode = signal<ThemeMode>(this.initialMode());

  constructor() {
    effect(() => {
      this.document.documentElement.classList.toggle(DARK_CLASS, this.mode() === 'dark');
    });
  }

  toggle(): void {
    const next: ThemeMode = this.mode() === 'dark' ? 'light' : 'dark';
    this.mode.set(next);
    try {
      localStorage.setItem(THEME_STORAGE_KEY, next);
    } catch {
      // No storage (private mode, blocked): the choice lasts until the page reloads.
    }
  }

  private initialMode(): ThemeMode {
    let saved: string | null = null;
    try {
      saved = localStorage.getItem(THEME_STORAGE_KEY);
    } catch {
      // No storage: follow the system setting.
    }
    if (saved === 'light' || saved === 'dark') return saved;
    const prefersDark = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)');
    return prefersDark?.matches ? 'dark' : 'light';
  }
}
