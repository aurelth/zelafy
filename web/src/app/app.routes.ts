import { Routes } from '@angular/router';
import { guestOnly, homeAccess, signupOnly } from './core/auth/auth.guards';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    canActivate: [homeAccess],
    loadComponent: () =>
      import('./features/placeholder/placeholder-page').then((m) => m.PlaceholderPage),
  },
  {
    path: 'entrar',
    title: 'Entrar no Zelafy',
    canActivate: [guestOnly],
    loadComponent: () => import('./features/login/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'cadastro',
    title: 'Complete seu cadastro | Zelafy',
    canActivate: [signupOnly],
    loadComponent: () => import('./features/signup/signup-page').then((m) => m.SignupPage),
  },
  {
    path: 'termos-de-uso',
    title: 'Termos de Uso | Zelafy',
    data: { title: 'Termos de Uso' },
    loadComponent: () => import('./features/legal/legal-page').then((m) => m.LegalPage),
  },
  {
    path: 'politica-de-privacidade',
    title: 'Política de Privacidade | Zelafy',
    data: { title: 'Política de Privacidade' },
    loadComponent: () => import('./features/legal/legal-page').then((m) => m.LegalPage),
  },
  { path: '**', redirectTo: '' },
];
