import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';

interface Customer { id: string; email: string }
interface Organization { id: string; name: string; role: string }
type AuthMode = 'signup' | 'verify' | 'login' | 'forgot' | 'reset';

@Component({
  standalone: true,
  imports: [FormsModule],
  template: `
    <main>
      <a href="/">MAVIO Flow demo</a>
      <h1>MAVIO Flow customer workspace</h1>
      @if (loading()) {
        <p role="status">Loading your workspace…</p>
      } @else if (!available()) {
        <p>Customer onboarding is unavailable in this environment.</p>
      } @else if (customer(); as account) {
        <p>{{ account.email }} <button type="button" (click)="logout()" [disabled]="busy()">Sign out</button></p>
        <section>
          <h2>Your organizations</h2>
          @for (organization of organizations(); track organization.id) {
            <p><strong>{{ organization.name }}</strong> · {{ organization.role }}</p>
          } @empty {
            <p>Create an organization or accept an employee invitation to get started.</p>
          }
          <form (ngSubmit)="createOrganization()">
            <label>Organization name <input name="organizationName" [(ngModel)]="organizationName" maxlength="120" required></label>
            <button [disabled]="busy() || !organizationName.trim()">Create organization</button>
          </form>
        </section>
        @if (hasOwnedOrganizations()) {
          <section>
            <h2>Invite an employee</h2>
            <form (ngSubmit)="invite()">
              <label>Organization
                <select name="inviteOrganization" [(ngModel)]="inviteOrganization" required>
                  <option value="">Select an organization</option>
                  @for (organization of organizations(); track organization.id) {
                    @if (organization.role === 'Owner') {
                      <option [value]="organization.id">{{ organization.name }}</option>
                    }
                  }
                </select>
              </label>
              <label>Employee email <input type="email" name="inviteEmail" [(ngModel)]="inviteEmail" maxlength="254" required></label>
              <button [disabled]="busy() || !inviteOrganization || !inviteEmail">Send invitation email</button>
            </form>
          </section>
        }
        <section>
          <h2>Accept an invitation</h2>
          <form (ngSubmit)="accept()">
            <label>Invitation code <input name="code" [(ngModel)]="code" maxlength="64" required></label>
            <button [disabled]="busy() || code.trim().length !== 64">Accept invitation</button>
          </form>
        </section>
      } @else {
        <section>
          <h2>{{ headings[mode] }}</h2>
          <form (ngSubmit)="authenticate()">
            <label>Email <input name="email" type="email" autocomplete="username" [(ngModel)]="email" required maxlength="254"></label>
            @if (mode === 'verify' || mode === 'reset') {
              <label>Email code <input name="authCode" [(ngModel)]="authCode" autocomplete="one-time-code" maxlength="64" required></label>
            }
            @if (needsPassword()) {
              <label>Password <input name="password" type="password" [attr.autocomplete]="mode === 'login' ? 'current-password' : 'new-password'"
                [(ngModel)]="password" minlength="12" maxlength="128" required></label>
            }
            <button [disabled]="busy() || !email || (needsPassword() && password.length < 12)
              || ((mode === 'verify' || mode === 'reset') && authCode.trim().length !== 64)">{{ headings[mode] }}</button>
            @if (mode === 'login') {
              <button type="button" (click)="switchMode('forgot')" [disabled]="busy()">Forgot password?</button>
              <button type="button" (click)="switchMode('signup')" [disabled]="busy()">Create an account</button>
            } @else {
              <button type="button" (click)="switchMode('login')" [disabled]="busy()">Back to sign in</button>
            }
            @if (mode === 'signup' || mode === 'forgot') {
              <button type="button" (click)="switchMode(mode === 'signup' ? 'verify' : 'reset')" [disabled]="busy()">I have an email code</button>
            }
            @if (mode === 'verify' || mode === 'reset') {
              <button type="button" (click)="switchMode(mode === 'verify' ? 'signup' : 'forgot')" [disabled]="busy()">Request another code</button>
            }
          </form>
        </section>
      }
      @if (message()) { <p role="status">{{ message() }}</p> }
    </main>
  `,
  styles: [`
    main { width: min(92%, 46rem); margin: 2rem auto; }
    section { border: 1px solid #94a3b8; border-radius: .75rem; padding: 1rem; margin-block: 1rem; }
    form, label { display: grid; gap: .5rem; }
    form { gap: .8rem; }
    input, select, button { font: inherit; padding: .6rem; border-radius: .4rem; }
    input, select { min-width: 0; }
    button { justify-self: start; }
  `],
})
export class CustomerApp implements OnInit {
  private readonly http = inject(HttpClient);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly available = signal(true);
  readonly customer = signal<Customer | null>(null);
  readonly organizations = signal<Organization[]>([]);
  readonly message = signal('');
  mode: AuthMode = location.hash === '#verify' ? 'verify' : location.hash === '#reset' ? 'reset' : 'signup';
  readonly headings: Record<AuthMode, string> = {
    signup: 'Send verification code',
    verify: 'Verify email and set password',
    login: 'Sign in',
    forgot: 'Send password reset code',
    reset: 'Set new password',
  };
  authCode = '';
  email = '';
  password = '';
  organizationName = '';
  inviteEmail = '';
  inviteOrganization = '';
  code = '';

  async ngOnInit() {
    try {
      const session = await firstValueFrom(this.http.get<Customer>('/api/customer/session'));
      if (this.mode !== 'verify' && this.mode !== 'reset') {
        this.customer.set(session);
        await this.loadOrganizations();
      }
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) this.available.set(false);
      else if (!(error instanceof HttpErrorResponse && error.status === 401)) this.message.set('Unable to load the customer workspace.');
    } finally {
      this.loading.set(false);
    }
  }

  hasOwnedOrganizations() { return this.organizations().some(organization => organization.role === 'Owner'); }

  needsPassword() { return this.mode !== 'signup' && this.mode !== 'forgot'; }

  switchMode(mode: AuthMode) {
    this.mode = mode;
    this.message.set('');
    this.password = '';
    this.authCode = '';
  }

  authenticate() {
    return this.perform(async () => {
      if (this.mode === 'signup' || this.mode === 'forgot') {
        const signup = this.mode === 'signup';
        await this.post(signup ? 'signup' : 'password/reset/request', { email: this.email });
        this.switchMode(signup ? 'verify' : 'reset');
        this.message.set('If the address is eligible, a code will arrive by email.');
        return;
      }
      if (this.mode === 'verify' || this.mode === 'reset') {
        const verifying = this.mode === 'verify';
        await this.post(verifying ? 'verify' : 'password/reset', {
          email: this.email, password: this.password, code: this.authCode.trim().toUpperCase(),
        });
        this.switchMode('login');
        this.message.set(verifying ? 'Email verified. You can now sign in.' : 'Password updated. Sign in with your new password.');
        return;
      }
      this.customer.set(await this.post<Customer>('login', { email: this.email, password: this.password }));
      this.password = '';
      await this.loadOrganizations();
    });
  }

  createOrganization() {
    return this.perform(async () => {
      const organization = await this.post<Organization>('organizations', { name: this.organizationName.trim() });
      this.organizations.update(organizations => [...organizations, organization]);
      this.organizationName = '';
      this.message.set('Organization created.');
    });
  }

  invite() {
    return this.perform(async () => {
      await this.post('organizations/' + this.inviteOrganization + '/invitations', { email: this.inviteEmail });
      this.inviteEmail = '';
      this.message.set('Invitation email sent.');
    });
  }

  accept() {
    return this.perform(async () => {
      await this.post<Organization>('invitations/accept', { code: this.code.trim().toUpperCase() });
      this.code = '';
      await this.loadOrganizations();
      this.message.set('Invitation accepted.');
    });
  }

  logout() {
    return this.perform(async () => {
      await this.post('logout', {});
      this.customer.set(null);
      this.switchMode('login');
      this.organizations.set([]);
      this.inviteEmail = '';
      this.inviteOrganization = '';
      this.code = '';
    });
  }

  private async loadOrganizations() {
    this.organizations.set(await firstValueFrom(this.http.get<Organization[]>('/api/customer/organizations')));
  }

  private post<T>(path: string, body: object) {
    return firstValueFrom(this.http.post<T>('/api/customer/' + path, body, { headers: { 'X-Product-Request': '1' } }));
  }

  private async perform(action: () => Promise<void>) {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    try {
      await action();
    } catch (error) {
      const status = error instanceof HttpErrorResponse ? error.status : 0;
      if (status === 400 && error instanceof HttpErrorResponse && error.error?.title === 'The code is invalid or expired.') {
        this.message.set(error.error.title);
        return;
      }
      const messages: Record<number, string> = {
        400: 'Check the values you entered.',
        401: 'Check your credentials or sign in again.',
        404: 'The organization or invitation is unavailable.',
        503: 'Email delivery is temporarily unavailable. Try again.',
        429: 'Too many attempts. Try again in a few minutes.',
      };
      this.message.set(messages[status] ?? 'The request failed. Try again.');
    } finally {
      this.busy.set(false);
    }
  }
}
