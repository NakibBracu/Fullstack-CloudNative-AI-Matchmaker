import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, inject, OnDestroy, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdminService } from '../../../core/services/admin-service';
import { AdminOpenTicket } from '../../../types/support-ticket';
import { Subscription } from 'rxjs/internal/Subscription';
import { interval } from 'rxjs/internal/observable/interval';

@Component({
  selector: 'app-support-management',
  imports: [CommonModule, FormsModule],
  templateUrl: './support-management.html',
  styleUrl: './support-management.css',
})
export class SupportManagement implements OnInit, OnDestroy {
  private adminService = inject(AdminService);
  private cdr = inject(ChangeDetectorRef); // Inject ChangeDetectorRef
  private pollingSubscription?: Subscription; // Store the interval

  tickets: AdminOpenTicket[] = [];
  selectedTicket: AdminOpenTicket | null = null;
  replyMessage: string = '';
  isSubmitting = false;

  ngOnInit(): void {
    this.loadOpenTickets();
    // 2. Setup the automatic refresh (every 15 seconds = 15000ms)
    this.pollingSubscription = interval(15000).subscribe(() => {
      this.loadOpenTickets();
    });
  }

  ngOnDestroy(): void {
    // 3. Very important: stop the interval when you switch to another tab!
    if (this.pollingSubscription) {
      this.pollingSubscription.unsubscribe();
    }
  }

  loadOpenTickets() {
    this.adminService.getOpenTickets().subscribe({
      next: (data) => {
        this.tickets = data;
        this.cdr.detectChanges();
      }, // Trigger change detection after loading tickets
      error: (err) => console.error('Failed to load tickets', err),
    });
  }

  selectTicket(ticket: AdminOpenTicket) {
    this.selectedTicket = ticket;
    this.replyMessage = '';
  }

  cancelReply() {
    this.selectedTicket = null;
    this.replyMessage = '';
  }

  submitReply() {
    if (!this.selectedTicket || !this.replyMessage.trim()) return;

    this.isSubmitting = true;

    this.adminService
      .replyToTicket(this.selectedTicket.id, { replyMessage: this.replyMessage })
      .subscribe({
        next: () => {
          this.tickets = this.tickets.filter((t) => t.id !== this.selectedTicket?.id);
          this.selectedTicket = null;
          this.replyMessage = '';
          this.isSubmitting = false;
          this.cdr.detectChanges(); // Tell Angular the array length changed again
        },
        error: (err) => {
          console.error('Failed to send reply', err);
          this.isSubmitting = false;
          this.cdr.detectChanges(); // Ensure UI resets if there's an error
        },
      });
  }
}
