import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient } from '@angular/common/http';
import { ProductApp } from './product';
import { StaffApp } from './staff';
async function start() {
  const app = location.pathname === '/customer'
    ? (await import('./customer')).CustomerApp
    : location.pathname === '/staff' ? StaffApp : ProductApp;
  await bootstrapApplication(app, { providers: [provideHttpClient()] });
}

start().catch(console.error);
