import { TestBed } from '@angular/core/testing';

import { DARK_CLASS, THEME_STORAGE_KEY, ThemeService } from './theme.service';

describe('ThemeService', () => {
  function systemPrefersDark(dark: boolean) {
    vi.stubGlobal('matchMedia', vi.fn().mockReturnValue({ matches: dark } as MediaQueryList));
  }

  function create() {
    const service = TestBed.inject(ThemeService);
    TestBed.tick(); // run the effect that sets the class
    return service;
  }

  const isDark = () => document.documentElement.classList.contains(DARK_CLASS);

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.classList.remove(DARK_CLASS);
  });

  afterEach(() => vi.unstubAllGlobals());

  it('follows the system setting when nothing is saved', () => {
    systemPrefersDark(true);

    const theme = create();

    expect(theme.mode()).toBe('dark');
    expect(isDark()).toBe(true);
  });

  it('prefers a saved choice over the system setting', () => {
    systemPrefersDark(true);
    localStorage.setItem(THEME_STORAGE_KEY, 'light');

    const theme = create();

    expect(theme.mode()).toBe('light');
    expect(isDark()).toBe(false);
  });

  it('toggle() flips the class and saves the choice', () => {
    systemPrefersDark(false);
    const theme = create();

    theme.toggle();
    TestBed.tick();

    expect(theme.mode()).toBe('dark');
    expect(isDark()).toBe(true);
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
  });
});
