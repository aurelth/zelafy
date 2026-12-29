import { Routes } from '@angular/router';
import { adminOnly, guestOnly, homeAccess, memberOnly, signupOnly } from './core/auth/auth.guards';
import { loginModeKnown } from './core/auth/login-mode';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    canActivate: [homeAccess],
    loadComponent: () => import('./features/home/home-page').then((m) => m.HomePage),
  },
  {
    path: 'entrar',
    title: 'Entrar no Zelafy',
    canActivate: [guestOnly],
    resolve: { mode: loginModeKnown },
    loadComponent: () => import('./features/login/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'cadastro',
    title: 'Complete seu cadastro | Zelafy',
    canActivate: [signupOnly],
    loadComponent: () => import('./features/signup/signup-page').then((m) => m.SignupPage),
  },
  {
    path: 'perfil',
    title: 'Perfil | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/profile/profile-page').then((m) => m.ProfilePage),
  },
  {
    path: 'perfil/editar',
    title: 'Editar perfil | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () =>
      import('./features/profile/edit-profile-page').then((m) => m.EditProfilePage),
  },
  {
    path: 'atender',
    title: 'Atender pelo Zelafy | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/atender/atender-page').then((m) => m.AtenderPage),
  },
  {
    path: 'atender/documentos',
    title: 'Documentos | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/atender/documents-page').then((m) => m.DocumentsPage),
  },
  {
    // O pedido é aberto a todos: quem não entrou preenche e só entra na hora de enviar.
    path: 'pedir',
    title: 'Pedir orçamentos | Zelafy',
    canActivate: [homeAccess],
    loadComponent: () => import('./features/orders/order-page').then((m) => m.OrderPage),
  },
  {
    path: 'meus-pedidos',
    title: 'Meus pedidos | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/orders/my-orders-page').then((m) => m.MyOrdersPage),
  },
  {
    path: 'meus-pedidos/:id',
    title: 'Seu pedido | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/orders/my-order-page').then((m) => m.MyOrderPage),
  },
  {
    // O perfil de quem enviou uma proposta: só o cliente que a recebeu o vê.
    path: 'meus-pedidos/:id/propostas/:proposta',
    title: 'Perfil do profissional | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/orders/offer-page').then((m) => m.OfferPage),
  },
  {
    path: 'meus-pedidos/:id/contratar/:proposta',
    title: 'Contratar | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/orders/hire-page').then((m) => m.HirePage),
  },
  {
    // O painel do profissional: quem ainda não foi aprovado vê em que pé está a verificação.
    path: 'painel',
    title: 'Painel do profissional | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/professional/panel-page').then((m) => m.PanelPage),
  },
  {
    path: 'painel/pedidos/:id',
    title: 'Proposta | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () =>
      import('./features/professional/open-order-page').then((m) => m.OpenOrderPage),
  },
  {
    path: 'painel/servicos/:id',
    title: 'Serviço contratado | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/professional/job-page').then((m) => m.JobPage),
  },
  {
    // Para onde volta quem quis entrar na lista de espera sem ter conta aberta: o caminho não leva consulta, porque
    // o "voltar" da tela de entrar só aceita caminho simples.
    path: 'lista-de-espera/:ibge',
    title: 'Lista de espera | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () =>
      import('./features/waiting-list/waiting-list-page').then((m) => m.WaitingListPage),
  },
  {
    // O painel: quem decide a entrada é o servidor (a guarda pergunta a ele). Por ora ele tem a Verificação
    // dos profissionais (Etapa 2d-b) e os Serviços; os outros lugares do menu levam ao "Em breve".
    path: 'admin',
    title: 'Painel administrativo | Zelafy',
    canActivate: [adminOnly],
    loadComponent: () =>
      import('./features/admin/verification/verification-page').then((m) => m.VerificationPage),
  },
  {
    // "Serviços e cidades" (desenho aprovado em 2026-12-26). Sair com algo escrito e não salvo pede confirmação.
    path: 'admin/servicos',
    title: 'Serviços e cidades | Zelafy',
    canActivate: [adminOnly],
    canDeactivate: [(page: { canLeave: () => Promise<boolean> }) => page.canLeave()],
    loadComponent: () => import('./features/admin/catalog/catalog-page').then((m) => m.CatalogPage),
  },
  {
    path: 'admin/sem-acesso',
    title: 'Sem acesso | Zelafy',
    canActivate: [memberOnly],
    loadComponent: () => import('./features/admin/no-access-page').then((m) => m.NoAccessPage),
  },
  {
    path: 'como-funciona',
    title: 'Como funciona | Zelafy',
    loadComponent: () =>
      import('./features/how-it-works/how-it-works-page').then((m) => m.HowItWorksPage),
  },
  {
    path: 'para-profissionais',
    title: 'Para profissionais | Zelafy',
    loadComponent: () =>
      import('./features/for-professionals/for-professionals-page').then(
        (m) => m.ForProfessionalsPage,
      ),
  },
  {
    path: 'em-breve',
    title: 'Em breve | Zelafy',
    loadComponent: () =>
      import('./features/coming-soon/coming-soon-page').then((m) => m.ComingSoonPage),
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
