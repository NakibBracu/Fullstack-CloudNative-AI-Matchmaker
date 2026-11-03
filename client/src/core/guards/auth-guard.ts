import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { ToastService } from '../services/toast-service';
import { AccountService } from '../services/account-service';

export const authGuard: CanActivateFn = () => {
  const toast = inject(ToastService);
  const accountService = inject(AccountService);

  if(accountService.currentUser()){
    return true;
  }else{
    toast.error('You must be logged in to access this page');
    return false;
  }
  
};
