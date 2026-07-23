import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../../services/auth.service';

type PasskeyModule = {
  login: (returnUrl?: string) => Promise<string>;
};

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './login.component.html',
  styleUrl: './login.component.css'
})
export class LoginComponent implements OnInit {
  hasError = false;
  passkeyBusy = false;
  passkeyError: string | null = null;
  returnUrl = '/home';

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly auth: AuthService
  ) {}

  async ngOnInit(): Promise<void> {
    const params = this.route.snapshot.queryParamMap;
    this.hasError = params.get('error') === '1';
    this.returnUrl = this.normalizeReturnUrl(params.get('returnUrl'));

    if (await this.auth.isLoggedIn()) {
      await this.router.navigateByUrl(this.returnUrl);
    }
  }

  async signInWithPasskey(): Promise<void> {
    this.passkeyError = null;
    this.passkeyBusy = true;

    try {
      const modulePath = '/js/passkey.js';
      const passkey = await import(/* @vite-ignore */ modulePath) as PasskeyModule;
      const redirect = await passkey.login(this.returnUrl);
      window.location.assign(this.normalizeReturnUrl(redirect));
    } catch {
      this.passkeyError = 'Passkey sign-in was cancelled or failed. Please try again or use your password.';
      this.passkeyBusy = false;
    }
  }

  private normalizeReturnUrl(value: string | null): string {
    if (!value || !value.startsWith('/') || value.startsWith('//')) {
      return '/home';
    }

    return value === '/' ? '/home' : value;
  }
}
