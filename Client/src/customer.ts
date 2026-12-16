import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';

interface Customer { id: string; email: string }
interface Organization { id: string; name: string; role: string }
interface Invitation { code: string; expiresAt: string }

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
              <button [disabled]="busy() || !inviteOrganization || !inviteEmail">Generate invitation code</button>
            </form>
            @if (invitation(); as issued) {
              <p>Send this one-time code privately to the employee. It expires at {{ expiration(issued) }}.</p>
              <label>Invitation code <input readonly [value]="issued.code"></label>
            }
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
          <h2>{{ signingUp ? 'Create an account' : 'Sign in' }}</h2>
          <form (ngSubmit)="authenticate()">
            <label>Email <input name="email" type="email" autocomplete="username" [(ngModel)]="email" required maxlength="254"></label>
            <label>Password <input name="password" type="password" [attr.autocomplete]="signingUp ? 'new-password' : 'current-password'"
              [(ngModel)]="password" minlength="12" maxlength="128" required></label>
            <button [disabled]="busy() || !email || password.length < 12">{{ signingUp ? 'Sign up' : 'Sign in' }}</button>
            <button type="button" [disabled]="busy()" (click)="switchMode()">{{ signingUp ? 'Already have an account?' : 'Create an account' }}</button>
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
  readonly invitation = signal<Invitation | null>(null);
  readonly message = signal('');
  signingUp = true;
  email = '';
  password = '';
  organizationName = '';
  inviteEmail = '';
  inviteOrganization = '';
  code = '';

  async ngOnInit() {
    try {
      this.customer.set(await firstValueFrom(this.http.get<Customer>('/api/customer/session')));
      await this.loadOrganizations();
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) this.available.set(false);
      else if (!(error instanceof HttpErrorResponse && error.status === 401)) this.message.set('Unable to load the customer workspace.');
    } finally {
      this.loading.set(false);
    }
  }

  hasOwnedOrganizations() { return this.organizations().some(organization => organization.role === 'Owner'); }

  expiration(invitation: Invitation) { return new Date(invitation.expiresAt).toLocaleString(); }

  switchMode() {
    this.signingUp = !this.signingUp;
    this.message.set('');
    this.password = '';
  }

  authenticate() {
    return this.perform(async () => {
      this.customer.set(await this.post<Customer>(this.signingUp ? 'signup' : 'login', { email: this.email, password: this.password }));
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
      this.invitation.set(null);
      this.invitation.set(await this.post<Invitation>('organizations/' + this.inviteOrganization + '/invitations', { email: this.inviteEmail }));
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
      this.organizations.set([]);
      this.invitation.set(null);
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
      const messages: Record<number, string> = {
        400: 'Check the values you entered.',
        401: 'Check your credentials or sign in again.',
        404: 'The organization or invitation is unavailable.',
        409: 'An account already exists for this email.',
        429: 'Too many attempts. Try again in a few minutes.',
      };
      this.message.set(messages[status] ?? 'The request failed. Try again.');
    } finally {
      this.busy.set(false);
    }
  }
}
