import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AccountService } from '../services/account-service';

export const jwtInterceptor: HttpInterceptorFn = (req, next) => {
  // Tell the browser to include HttpOnly cookies with every outgoing request
  req = req.clone({
    withCredentials: true 
  });
  
  return next(req);
};
