import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient } from '@angular/common/http';
import { ProductApp } from './product';
import { StaffApp } from './staff';
bootstrapApplication(location.pathname === '/staff' ? StaffApp : ProductApp, { providers: [provideHttpClient()] }).catch(console.error);
