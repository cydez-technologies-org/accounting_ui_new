import { Component, OnInit, inject } from '@angular/core';
import { AuthService } from './auth/services/auth.service';
import { ThemeService } from './shared/services/theme.service';

@Component({
  selector: 'app-root',
  templateUrl: './app.component.html',
  standalone: false,
  styleUrl: './app.component.scss'
})
export class AppComponent implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly themeService = inject(ThemeService);
  title = 'billing-app';

  ngOnInit(): void {
    // Clear invalid tokens on app startup
    this.authService.validateAndClearInvalidToken();
  }
}
