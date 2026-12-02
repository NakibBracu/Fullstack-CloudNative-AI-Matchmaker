import { Routes } from '@angular/router';
import { authGuard } from '../core/guards/auth-guard';
import { adminGuard } from '../core/guards/admin-guard';
import { resetPasswordGuard } from '../core/guards/reset-password-guard';
import { preventUnsavedChangesGuard } from '../core/guards/prevent-unsaved-changes-guard';
import { memberResolver } from '../features/members/member-resolver';

// Note: You can remove all the static component imports (e.g., import { Home } from ...)
// because they are now lazily loaded inline below.

// Every page route needs a `title` (shown as "<title> | Matchmaking" by AppTitleStrategy).
// app.routes.spec.ts fails if one is missing.
export const routes: Routes = [
  { path: '', loadComponent: () => import('../features/home/home').then(c => c.Home), title: 'Home' },
  { path: 'account/confirm-email', loadComponent: () => import('../features/account/confirm-email/confirm-email').then(c => c.ConfirmEmail), title: 'Confirm email' },
  { path: 'account/check-email', loadComponent: () => import('../features/account/check-email/check-email').then(c => c.CheckEmail), title: 'Check your email' },
  { path: 'forgot-password', loadComponent: () => import('../features/account/forgot-password/forgot-password').then(c => c.ForgotPassword), title: 'Forgot password' },
  { path: 'verify-otp', loadComponent: () => import('../features/account/verify-otp/verify-otp').then(c => c.VerifyOtp), title: 'Verify code' },
  { path: 'verify-mfa', loadComponent: () => import('../features/account/verify-mfa/verify-mfa').then(c => c.VerifyMfa), title: 'Verify login' },
  { path: 'login-success', loadComponent: () => import('../features/account/google-external/login-success/login-success').then(c => c.LoginSuccess), title: 'Signing in' },
  { path: 'register/external', loadComponent: () => import('../features/account/google-external/external-register/external-register').then(c => c.ExternalRegister), title: 'Complete registration' },
  { path: 'reset-password', loadComponent: () => import('../features/account/reset-password/reset-password').then(c => c.ResetPassword), canActivate: [resetPasswordGuard], title: 'Reset password' },
  { path: 'payment-result', loadComponent: () => import('../features/payments/payment-result/payment-result').then(c => c.PaymentResult), title: 'Payment result' },
  { path: 'member-subscription', loadComponent: () => import('../features/members/member-subscription/member-subscription').then(c => c.MemberSubscription), canActivate: [authGuard], title: 'Premium' },

  {
    path: '',
    runGuardsAndResolvers: 'always',
    canActivate: [authGuard],
    children: [
      { path: 'members', loadComponent: () => import('../features/members/member-list/member-list').then(c => c.MemberList), title: 'Matches' },
      { path: 'ai-matches', loadComponent: () => import('../features/members/ai-match-list/ai-match-list').then(c => c.AiMatchList), title: 'AI matches' },
      {
        path: 'members/:id',
        loadComponent: () => import('../features/members/member-detailed/member-detailed').then(c => c.MemberDetailed),
        resolve: { member: memberResolver },
        runGuardsAndResolvers: 'always',
        children: [
          { path: '', redirectTo: 'profile', pathMatch: 'full' },
          {
            path: 'profile',
            loadComponent: () => import('../features/members/member-profile/member-profile').then(c => c.MemberProfile),
            title: 'Profile',
            canDeactivate: [preventUnsavedChangesGuard],
          },
          { path: 'photos', loadComponent: () => import('../features/members/member-photos/member-photos').then(c => c.MemberPhotos), title: 'Photos' },
          { path: 'messages', loadComponent: () => import('../features/members/member-messages/member-messages').then(c => c.MemberMessages), title: 'Messages' },
        ],
      },
      { path: 'lists', loadComponent: () => import('../features/lists/lists').then(c => c.Lists), title: 'Lists' },
      { path: 'messages', loadComponent: () => import('../features/messages/messages').then(c => c.Messages), title: 'Messages' },
      { path: 'admin', loadComponent: () => import('../features/admin/admin').then(c => c.Admin), canActivate: [adminGuard], title: 'Admin' },
      { path: 'admin/refunds', loadComponent: () => import('../features/admin/refund-management/refund-management').then(c => c.RefundManagementComponent), canActivate: [adminGuard], title: 'Refunds' }
    ],
  },

  { path: 'demos', loadComponent: () => import('../features/demos/demos').then(c => c.Demos), title: 'Demo videos' },
  { path: 'learn-more', loadComponent: () => import('../learn-more/learn-more').then(c => c.LearnMore), title: 'Learn more' },
  { path: 'change-password', loadComponent: () => import('../change-password/change-password').then(c => c.ChangePassword), canActivate: [authGuard], title: 'Change password' },
  { path: 'setup-mfa', loadComponent: () => import('../features/account/setup-mfa/setup-mfa').then(c => c.SetupMfa), canActivate: [authGuard], title: 'Set up MFA' },
  { path: 'payment-history', loadComponent: () => import('../features/payments/transaction-list/transaction-list').then(c => c.TransactionList), canActivate: [authGuard], title: 'Payment history' },
  { path: 'errors', loadComponent: () => import('../features/test-errors/test-errors').then(c => c.TestErrors), title: 'Test errors' },
  { path: 'server-error', loadComponent: () => import('../shared/errors/server-error/server-error').then(c => c.ServerError), title: 'Server error' },
  { path: 'terms', loadComponent: () => import('../shared/pages/terms/terms').then(c => c.Terms), title: 'Terms of service' },
  { path: 'privacy', loadComponent: () => import('../shared/pages/privacy/privacy').then(c => c.Privacy), title: 'Privacy policy' },
  { path: 'about', loadComponent: () => import('../shared/pages/about-developer/about-developer').then(c => c.AboutDeveloper), title: 'About the engineer' },
  { path: 'contact', loadComponent: () => import('../shared/pages/contact/contact').then(c => c.Contact), title: 'Contact' },
  { path: 'support/status/:ticketNumber', loadComponent: () => import('../shared/ticket-status/ticket-status').then(c => c.TicketStatus), title: 'Support ticket' },
  { path: '**', loadComponent: () => import('../shared/errors/not-found/not-found').then(c => c.NotFound), title: 'Page not found' },
];
