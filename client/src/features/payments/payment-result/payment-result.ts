import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AccountService } from '../../../core/services/account-service';

@Component({
  selector: 'app-payment-result',
  imports: [RouterLink],
  templateUrl: './payment-result.html',
  styleUrl: './payment-result.css'
})
export class PaymentResult {
private route = inject(ActivatedRoute);
private accountService = inject(AccountService); // Inject AccountService
  
  status = '';
  reason = '';

  ngOnInit(): void {
    // Read the ?status=success&reason=... from the URL
    this.route.queryParams.subscribe(params => {
      this.status = params['status'] || 'cancelled';
      this.reason = params['reason'] || 'Unknown error';

      // --- NEW: Intercept the token and restore the session ---
      const token = params['token'];
      if (token) {
        this.accountService.setCurrentUserFromExternalAuth(token);
      }
    });
  }
}
