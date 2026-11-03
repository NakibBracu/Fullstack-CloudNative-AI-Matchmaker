import { CanActivateFn, Router } from '@angular/router';
import { AccountService } from '../services/account-service';
import { inject } from '@angular/core/primitives/di';

export const resetPasswordGuard: CanActivateFn = () => {
  const authService = inject(AccountService);
  const router = inject(Router);

  if (authService.hasValidResetSession()) {
    return true;
  }
  
  // If no token exists, kick them back to the start of the flow
  return router.parseUrl('/forgot-password');
};
