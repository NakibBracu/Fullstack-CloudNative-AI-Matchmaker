import { Component, inject, OnInit, ChangeDetectorRef } from '@angular/core';
import { DatePipe } from '@angular/common'; // 1. Import DatePipe
import { PaymentService } from '../../../core/services/payment';
import { ToastService } from '../../../core/services/toast-service';
import { MemberService } from '../../../core/services/member-service';
import { AccountService } from '../../../core/services/account-service'; 

@Component({
  selector: 'app-member-subscription',
  imports: [DatePipe], // 2. Add DatePipe to imports
  templateUrl: './member-subscription.html',
  styleUrl: './member-subscription.css',
})
export class MemberSubscription implements OnInit {
  private paymentService = inject(PaymentService);
  private toastr = inject(ToastService);
  private memberService = inject(MemberService);
  private accountService = inject(AccountService); 
  private cdr = inject(ChangeDetectorRef); 

  loading = false;
  loadingTier: string | null = null;

  activeTier: string | null = null;
  isSubscriptionActive = false;
  expirationDate: Date | null = null; // 3. Add variable to store the date

  subscriptionPlans = [
    { tier: '1_Month', title: 'Premium 1 Month', price: 250 },
    { tier: '3_Months', title: 'Premium 3 Months', price: 650 },
    { tier: '6_Months', title: 'Premium 6 Months', price: 1200 },
    { tier: '12_Months', title: 'Premium 12 Months', price: 2000 },
  ];

  ngOnInit() {
    this.loadMemberSubscriptionStatus();
  }

  loadMemberSubscriptionStatus() {
    const user = this.accountService.currentUser();

    if (!user) return;

    this.memberService.getMember(user.id).subscribe({
      next: (member) => {
        this.activeTier = member.subscriptionTier ?? null;
        this.isSubscriptionActive = member.isVideoCallEnabled ?? false;
        
        // 4. Save the expiration date
        this.expirationDate = member.subscriptionExpiresAt ? new Date(member.subscriptionExpiresAt) : null;
        
        this.cdr.detectChanges(); 
      },
      error: () => {
        this.toastr.error('Failed to load subscription status.');
      },
    });
  }

  payNow(tier: string, amount: number) {
    this.loadingTier = tier;
    this.paymentService.initiatePayment({ tier, amount }).subscribe({
      next: (response) => {
        window.location.href = response.url;
      },
      error: (err) => {
        this.toastr.error('Failed to initialize payment gateway.');
        this.loadingTier = null;
      },
    });
  }
}