import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError } from 'rxjs';
import { ToastService } from '../services/toast-service';
import { NavigationExtras, Router } from '@angular/router';
import { AccountService } from '../services/account-service';
import { SKIP_GLOBAL_401 } from './http-context';

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const toast = inject(ToastService);
  const router = inject(Router);
  const accountService = inject(AccountService);

  return next(req).pipe(
    catchError((error) => {
      if (error) {
        // 1. Global check for corrupted/invalid token errors from the backend
        const errorData =
          typeof error.error === 'string' ? error.error : JSON.stringify(error.error || {});

        if (errorData.includes('Cannot Get Member Id From Token')) {
          toast.error('Session invalid. Please log in again.');
          accountService.logout(); // Force logout
          router.navigateByUrl('/'); // Redirect to home
          throw error; // Stop further processing so it doesn't hit the switch block
        }

        // ADD THIS BLOCK: Bypass global crash for AI Search rate limits / AI API failures
        if (
          req.url.includes('/ai-matches') &&
          (error.status === 403 || error.status === 502 || error.status === 503)
        ) {
          throw error;
        }

        // 2. Standard status code handling
        switch (error.status) {
          case 400:
            if (error.error.errors) {
              const modelStateErrors = [];
              for (const key in error.error.errors) {
                if (error.error.errors[key]) {
                  modelStateErrors.push(error.error.errors[key]);
                }
              }
              throw modelStateErrors.flat();
            } else {
              // Create a robust fallback chain for different API response formats
              let errorMessage = 'Bad Request';

              if (typeof error.error === 'string' && error.error.trim() !== '') {
                errorMessage = error.error;
              } else if (error.error && typeof error.error === 'object') {
                errorMessage =
                  error.error.message ||
                  error.error.title ||
                  error.error.detail ||
                  error.error.error_description ||
                  error.error.error ||
                  'An unexpected error occurred';
              }

              toast.error(errorMessage);
            }
            break;
          case 401:
            // CHECK THE CONTEXT HERE
            if (req.context.get(SKIP_GLOBAL_401)) {
              // The request opted out of global 401 handling.
              // Pass the error directly to the component.
              throw error;
            }

            toast.error('Session expired. Please log in again.');
            accountService.logout();
            router.navigateByUrl('/');
            break;
          case 429:
            toast.error('Too many requests. Please wait a moment and try again.');
            break;
          case 404:
            router.navigateByUrl('/not-found');
            break;
          case 500:
            const navigationExtras: NavigationExtras = { state: { error: error.error } };
            router.navigateByUrl('/server-error', navigationExtras);
            break;
          default:
            toast.error('Something went wrong');
            break;
        }
      }
      throw error;
    }),
  );
};
