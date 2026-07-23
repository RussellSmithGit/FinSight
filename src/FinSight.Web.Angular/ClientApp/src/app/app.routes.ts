import { Routes } from '@angular/router';
import { authGuard } from './guards/auth.guard';
import { HomeComponent } from './pages/home/home.component';
import { LoginComponent } from './pages/login/login.component';
import { PlaceholderPageComponent } from './pages/placeholder-page/placeholder-page.component';
import { ShellLayoutComponent } from './shell/shell-layout.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  {
    path: '',
    component: ShellLayoutComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'home' },
      { path: 'home', component: HomeComponent },
      { path: 'import', component: PlaceholderPageComponent, data: { title: 'Import' } },
      { path: 'transactions', component: PlaceholderPageComponent, data: { title: 'Transactions' } },
      { path: 'categories', component: PlaceholderPageComponent, data: { title: 'Categories' } },
      { path: 'links', component: PlaceholderPageComponent, data: { title: 'Payment Links' } },
      { path: 'assets', component: PlaceholderPageComponent, data: { title: 'Assets Overview' } },
      { path: 'assets/division', component: PlaceholderPageComponent, data: { title: 'Asset Division' } },
      { path: 'assets/division-whatif', component: PlaceholderPageComponent, data: { title: 'Asset Division What-If' } },
      { path: 'assets/growth', component: PlaceholderPageComponent, data: { title: 'Asset Growth' } },
      { path: 'assets/msft-prices', component: PlaceholderPageComponent, data: { title: 'Microsoft Stock Prices' } },
      { path: 'reports', component: PlaceholderPageComponent, data: { title: 'Reports Overview' } },
      { path: 'reports/annual', component: PlaceholderPageComponent, data: { title: 'Annual Estimate' } },
      { path: 'reports/spousal', component: PlaceholderPageComponent, data: { title: 'Spousal Support' } },
      { path: 'reports/401k', component: PlaceholderPageComponent, data: { title: 'Retirement What-If' } },
      { path: 'profile', component: PlaceholderPageComponent, data: { title: 'Profile' } },
      { path: 'admin/security', component: PlaceholderPageComponent, data: { title: 'Security Admin' } },
      { path: 'admin/users', component: PlaceholderPageComponent, data: { title: 'User Admin' } }
    ]
  },
  { path: '**', redirectTo: '/home' }
];
