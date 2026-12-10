import { Routes } from '@angular/router';

import { authGuard } from './core/auth.guard';
import { Home } from './pages/home/home';
import { Login } from './pages/login/login';

export const routes: Routes = [
  { path: '', component: Home, title: 'Forum' },
  { path: 'login', component: Login, title: 'Log in · Forum' },
  // Lazy: tabs, meter group and the rest load only when the page is opened.
  {
    path: 'account',
    loadComponent: () => import('./pages/account/account').then((m) => m.Account),
    title: 'My account · Forum',
    canActivate: [authGuard],
  },
  { path: '**', redirectTo: '' },
];
