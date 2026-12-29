import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-login',
  template: `
    <div class="container login-wrapper">
      <div class="card login-card">
        <div class="brand-row">
          <span class="brand-mark">C</span>
          <div>
            <h1>CadenceStudy</h1>
            <p class="subtitle">Adaptive spaced repetition with grounded AI lessons</p>
          </div>
        </div>

        @if (errorCode() === 'account_blocked' || auth.isBlocked()) {
          <div class="alert alert-error">
            <strong>Account blocked.</strong>
            Your account has been blocked by an administrator. You can still sign out or permanently
            delete your account and study data.
          </div>
          <div class="blocked-actions">
            <button type="button" class="btn btn-secondary" (click)="logout()">Logout</button>
            <button
              type="button"
              class="btn btn-danger-outline"
              [disabled]="deleting()"
              (click)="deleteAccount()"
            >
              {{ deleting() ? 'Deleting...' : 'Delete Account & Data' }}
            </button>
          </div>
        } @else {
          @if (errorMessage()) {
            <div class="alert alert-warning">{{ errorMessage() }}</div>
          }

          <p class="login-copy">
            Sign in with your invited Google account to access your personalized study plans and
            daily review queue.
          </p>

          <a class="btn btn-primary google-btn" [href]="loginUrl()">
            Continue with Google
          </a>

          @if (devLoginEnabled()) {
            <a class="btn btn-secondary google-btn" [href]="devLoginUrl()">
              Continue as Dev Admin (Local)
            </a>
            <p class="dev-hint">
              Development mode only: signs in as a local Admin with sample plans, lessons, invites,
              and audit data.
            </p>
          }
        }

        @if (actionError()) {
          <div class="alert alert-error">{{ actionError() }}</div>
        }
      </div>
    </div>
  `,
  styles: `
    .login-wrapper {
      min-height: calc(100vh - 4.75rem);
      display: flex;
      align-items: center;
      justify-content: center;
    }

    .login-card {
      width: 100%;
      max-width: 440px;
      padding: 2rem;
      display: flex;
      flex-direction: column;
      gap: 1.15rem;
    }

    .brand-row {
      display: flex;
      align-items: center;
      gap: 0.85rem;

      h1 {
        margin: 0;
        font-size: 1.45rem;
      }
    }

    .brand-mark {
      width: 42px;
      height: 42px;
      border-radius: 10px;
      background: var(--primary);
      color: #fff;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      font-weight: 700;
      font-size: 1.25rem;
      flex-shrink: 0;
    }

    .subtitle {
      margin: 0.15rem 0 0;
      font-size: 0.88rem;
      color: var(--text-secondary);
      text-wrap: balance;
    }

    .login-copy {
      margin: 0;
      color: var(--text-secondary);
      font-size: 0.94rem;
    }

    .google-btn {
      width: 100%;
      padding: 0.72rem 1rem;
    }

    .dev-hint {
      margin: -0.5rem 0 0;
      font-size: 0.8rem;
      color: var(--text-muted);
      text-align: center;
    }

    .blocked-actions {
      display: flex;
      gap: 0.75rem;
      flex-wrap: wrap;

      .btn {
        flex: 1 1 auto;
      }
    }

    @media (max-width: 480px) {
      .login-card {
        padding: 1.5rem;
      }

      .blocked-actions {
        flex-direction: column;

        .btn {
          width: 100%;
        }
      }
    }
  `,
})
export class LoginComponent implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);

  protected readonly errorCode = signal<string | null>(null);
  protected readonly returnUrl = signal<string>('/today');
  protected readonly deleting = signal<boolean>(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly googleConfigured = signal<boolean>(true);
  protected readonly devLoginEnabled = signal<boolean>(false);

  async ngOnInit(): Promise<void> {
    const query = this.route.snapshot.queryParamMap;
    this.errorCode.set(query.get('error'));
    const nextUrl = query.get('returnUrl');
    if (nextUrl && nextUrl.startsWith('/') && !nextUrl.startsWith('//') && !nextUrl.startsWith('/\\')) {
      this.returnUrl.set(nextUrl);
    }

    const config = await this.auth.getAuthConfig();
    this.googleConfigured.set(config.googleConfigured);
    this.devLoginEnabled.set(config.devLoginEnabled);
  }

  protected loginUrl(): string {
    return this.auth.getGoogleLoginUrl(this.returnUrl());
  }

  protected devLoginUrl(): string {
    return this.auth.getDevLoginUrl(this.returnUrl());
  }

  protected errorMessage(): string | null {
    switch (this.errorCode()) {
      case 'google_not_configured':
        return 'Google sign-in is not configured on the server yet. Set Auth:Google:ClientId and Auth:Google:ClientSecret.';
      case 'invite_required':
        return 'This email is not invited to the beta yet. Please contact an administrator to request an invite.';
      case 'email_unverified':
        return 'Your Google account email must be verified before signing in.';
      case 'auth_failed':
        return 'Authentication failed. Check the authorized redirect URI and backend logs, then try again.';
      default:
        return this.googleConfigured()
          ? null
          : 'Google sign-in is not configured on this server yet.';
    }
  }

  protected async logout(): Promise<void> {
    this.actionError.set(null);
    await this.auth.logout();
  }

  protected async deleteAccount(): Promise<void> {
    if (!confirm('Permanently delete your account and all study data? This action cannot be undone.')) {
      return;
    }
    this.deleting.set(true);
    this.actionError.set(null);
    try {
      await this.auth.deleteAccount();
    } catch (error) {
      this.actionError.set(extractProblemMessage(error, 'Failed to delete account.'));
    } finally {
      this.deleting.set(false);
    }
  }
}
