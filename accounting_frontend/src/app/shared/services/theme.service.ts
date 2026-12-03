import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

export type ThemeMode = 'light' | 'dark';
export type ThemeColor = 'blue' | 'purple' | 'green';

@Injectable({
  providedIn: 'root'
})
export class ThemeService {
  private readonly MODE_KEY = 'theme-mode';
  private readonly COLOR_KEY = 'theme-color';

  private readonly modeSubject = new BehaviorSubject<ThemeMode>(this.getStoredMode());
  private readonly colorSubject = new BehaviorSubject<ThemeColor>(this.getStoredColor());

  readonly mode$ = this.modeSubject.asObservable();
  readonly color$ = this.colorSubject.asObservable();

  get mode(): ThemeMode { return this.modeSubject.value; }
  get color(): ThemeColor { return this.colorSubject.value; }

  constructor() {
    this.applyTheme();
  }

  setMode(mode: ThemeMode): void {
    this.modeSubject.next(mode);
    localStorage.setItem(this.MODE_KEY, mode);
    this.applyTheme();
  }

  toggleMode(): void {
    this.setMode(this.mode === 'light' ? 'dark' : 'light');
  }

  setColor(color: ThemeColor): void {
    this.colorSubject.next(color);
    localStorage.setItem(this.COLOR_KEY, color);
    this.applyTheme();
  }

  private applyTheme(): void {
    const body = document.body;

    // Mode
    body.classList.toggle('dark-mode', this.mode === 'dark');

    // Color theme — remove all, add current
    body.classList.remove('theme-blue', 'theme-purple', 'theme-green');
    body.classList.add(`theme-${this.color}`);
  }

  private getStoredMode(): ThemeMode {
    const stored = localStorage.getItem(this.MODE_KEY);
    return (stored === 'dark' || stored === 'light') ? stored : 'light';
  }

  private getStoredColor(): ThemeColor {
    const stored = localStorage.getItem(this.COLOR_KEY);
    const valid: ThemeColor[] = ['blue', 'purple', 'green'];
    return valid.includes(stored as ThemeColor) ? stored as ThemeColor : 'blue';
  }
}
