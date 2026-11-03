import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { SupportService } from '../../core/services/support-service';
import { TicketStatusResponse } from '../../types/support-ticket';

@Component({
  selector: 'app-ticket-status',
  imports: [CommonModule, RouterLink],
  templateUrl: './ticket-status.html',
  styleUrl: './ticket-status.css',
})
export class TicketStatus implements OnInit {
  private route = inject(ActivatedRoute);
  private supportService = inject(SupportService);
  private cdr = inject(ChangeDetectorRef); // 1. Inject ChangeDetectorRef

  ticket: TicketStatusResponse | null = null;
  isLoading = true;
  error = '';

  ngOnInit() {
    const ticketNumber = this.route.snapshot.paramMap.get('ticketNumber');
    const key = this.route.snapshot.queryParamMap.get('key');

    if (!ticketNumber || !key) {
      this.error = 'Invalid tracking link. Missing ticket number or access key.';
      this.isLoading = false;
      this.cdr.detectChanges(); // 2. Trigger change detection
      return;
    }

    this.supportService.getTicketStatus(ticketNumber, key).subscribe({
      next: (res) => {
        this.ticket = res;
        this.isLoading = false;
        this.cdr.detectChanges(); // 3. Trigger change detection on success
      },
      error: () => {
        this.error = 'Ticket not found. The link may be invalid or expired.';
        this.isLoading = false;
        this.cdr.detectChanges(); // 3. Trigger change detection on success
      },
    });
  }

  getStatusBadgeClass(status: number): string {
    switch (status) {
      case 0:
        return 'badge-warning'; // Open
      case 1:
        return 'badge-success'; // Replied
      case 2:
        return 'badge-neutral'; // Closed
      default:
        return 'badge-ghost';
    }
  }

  getStatusText(status: number): string {
    switch (status) {
      case 0:
        return 'Awaiting Reply';
      case 1:
        return 'Answered';
      case 2:
        return 'Closed';
      default:
        return 'Unknown';
    }
  }
}
