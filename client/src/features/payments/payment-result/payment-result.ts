import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

@Component({
  selector: 'app-payment-result',
  imports: [RouterLink],
  templateUrl: './payment-result.html',
  styleUrl: './payment-result.css'
})
export class PaymentResult {
private route = inject(ActivatedRoute);
  
  status = '';
  reason = '';

  ngOnInit(): void {
    // Read the ?status=success&reason=... from the URL
    this.route.queryParams.subscribe(params => {
      this.status = params['status'] || 'cancelled';
      this.reason = params['reason'] || 'Unknown error';
      // The session is restored from the HttpOnly cookies when the app starts.
      // The API no longer puts a login token in this URL (that was a security hole).
    });
  }
}
