import { Routes } from '@angular/router';

import { Home } from './pages/home/home';
import { Login } from './pages/login/login';

export const routes: Routes = [
  { path: '', component: Home, title: 'Forum' },
  { path: 'login', component: Login, title: 'Log in · Forum' },
  { path: '**', redirectTo: '' },
];
