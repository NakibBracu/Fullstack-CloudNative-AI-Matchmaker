import { inject, Injectable } from '@angular/core';
import { AccountService } from './account-service';
import { Observable, of, tap } from 'rxjs';

@Injectable({
  providedIn: 'root',
})
export class InitService {
  private accountService = inject(AccountService);
  init(): Observable<any> {
    // 1. Check for the external Google token
    const externalToken = localStorage.getItem('external_auth_token');

    if (externalToken) {
      // 2. Restore the user from local storage
      this.accountService.setCurrentUserFromExternalAuth(externalToken);

      // Return an observable so Angular knows initialization is complete
      return of(true);
    }

    // 3. Fallback: Normal login (relies on HTTP-only cookie)
    return this.accountService.refreshToken().pipe(
      tap((user) => {
        if (user) {
          this.accountService.setCurrentUser(user);
          this.accountService.startTokenRefreshInterval(); // Start the token refresh interval after successful token refresh
        }
      }),
    );
  }
}
