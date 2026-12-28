import { Component, inject, signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-account',
  template: `
    <div class="container narrow stack">
      <h1>Account</h1>

      @if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      }

      @if (auth.user(); as user) {
        <section class="card panel stack">
          <div class="row">
            <span class="label">Name</span>
            <strong>{{ user.displayName }}</strong>
          </div>
          <div class="row">
            <span class="label">Email</span>
            <span>{{ user.email }}</span>
          </div>
          <div class="row">
            <span class="label">Role</span>
            <span class="badge" [class.badge-primary]="user.role === 'Admin'" [class.badge-neutral]="user.role !== 'Admin'">
              {{ user.role }}
            </span>
          </div>
          <div class="actions">
            <button type="button" class="btn btn-secondary" (click)="auth.logout()">Logout</button>
          </div>
        </section>

        <section class="card panel danger-zone stack">
          <h2>Delete Account & Data</h2>
          <p class="muted">
            Permanently deletes your account, study plans, concepts, lessons, quizzes, and review
            history. Your beta invite will be revoked, so returning requires a new invite.
          </p>
          <div>
            <button
              type="button"
              class="btn btn-danger-outline"
              [disabled]="deleting()"
              (click)="deleteAccount()"
            >
              {{ deleting() ? 'Deleting...' : 'Delete Account & Data' }}
            </button>
          </div>
        </section>
      }
    </div>
  `,
  styles: `
    .narrow {
      max-width: 640px;
    }
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }
    h1 {
      margin: 0;
      font-size: 1.65rem;
    }
    h2 {
      margin: 0;
      font-size: 1.1rem;
    }
    .panel {
      padding: 1.5rem;
    }
    .row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 0.5rem 1rem;
      padding-bottom: 0.65rem;
      border-bottom: 1px solid var(--border-color);
      overflow-wrap: anywhere;
    }
    .label {
      color: var(--text-secondary);
      font-size: 0.9rem;
    }
    .danger-zone {
      border-color: var(--danger-border);
      p {
        margin: 0;
        font-size: 0.92rem;
      }
    }
    .muted {
      color: var(--text-secondary);
    }
  `,
})
export class AccountComponent {
  protected readonly auth = inject(AuthService);
  protected readonly deleting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async deleteAccount(): Promise<void> {
    if (!confirm('Permanently delete your account and ALL study data? This cannot be undone.')) {
      return;
    }
    this.deleting.set(true);
    this.error.set(null);
    try {
      await this.auth.deleteAccount();
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to delete account.'));
    } finally {
      this.deleting.set(false);
    }
  }
}
