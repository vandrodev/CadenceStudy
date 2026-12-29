import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { isAccountBlockedError } from '../models/problem-details.model';
import { AuthConfig, CurrentUser } from './auth.model';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly apiBase = environment.apiBaseUrl;

  private readonly userSignal = signal<CurrentUser | null>(null);
  private readonly blockedSignal = signal<boolean>(false);
  private readonly loadedSignal = signal<boolean>(false);

  readonly user = this.userSignal.asReadonly();
  readonly isBlocked = this.blockedSignal.asReadonly();
  readonly isLoaded = this.loadedSignal.asReadonly();
  readonly isAuthenticated = computed(() => this.userSignal() !== null && !this.blockedSignal());
  readonly isAdmin = computed(() => this.userSignal()?.role === 'Admin' && !this.blockedSignal());

  async ensureSessionLoaded(): Promise<void> {
    if (this.loadedSignal()) {
      return;
    }
    await this.refreshSession();
  }

  async refreshSession(): Promise<CurrentUser | null> {
    try {
      const user = await firstValueFrom(
        this.http.get<CurrentUser>(`${this.apiBase}/api/auth/me`)
      );
      this.userSignal.set(user);
      this.blockedSignal.set(false);
      this.loadedSignal.set(true);
      return user;
    } catch (error) {
      if (isAccountBlockedError(error)) {
        this.blockedSignal.set(true);
        this.userSignal.set(null);
      } else {
        this.blockedSignal.set(false);
        this.userSignal.set(null);
      }
      this.loadedSignal.set(true);
      return null;
    }
  }

  markBlocked(): void {
    this.blockedSignal.set(true);
    this.userSignal.set(null);
    this.loadedSignal.set(true);
  }

  async getAuthConfig(): Promise<AuthConfig> {
    try {
      return await firstValueFrom(this.http.get<AuthConfig>(`${this.apiBase}/api/auth/config`));
    } catch {
      return { googleConfigured: true, devLoginEnabled: false };
    }
  }

  getGoogleLoginUrl(returnUrl = '/today'): string {
    const safeReturn = this.sanitizeReturnUrl(returnUrl);
    return `${this.apiBase}/api/auth/login/google?returnUrl=${encodeURIComponent(safeReturn)}`;
  }

  getDevLoginUrl(returnUrl = '/today'): string {
    const safeReturn = this.sanitizeReturnUrl(returnUrl);
    return `${this.apiBase}/api/auth/dev-login?returnUrl=${encodeURIComponent(safeReturn)}`;
  }

  private sanitizeReturnUrl(returnUrl: string): string {
    return returnUrl.startsWith('/') && !returnUrl.startsWith('//') && !returnUrl.startsWith('/\\')
      ? returnUrl
      : '/today';
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.http.post<void>(`${this.apiBase}/api/auth/logout`, {}));
    } finally {
      this.userSignal.set(null);
      this.blockedSignal.set(false);
      this.loadedSignal.set(true);
      await this.router.navigate(['/login']);
    }
  }

  async deleteAccount(): Promise<void> {
    await firstValueFrom(
      this.http.request<void>('DELETE', `${this.apiBase}/api/account`, {
        body: { confirmDeletion: true },
      })
    );
    this.userSignal.set(null);
    this.blockedSignal.set(false);
    this.loadedSignal.set(true);
    await this.router.navigate(['/login']);
  }
}
