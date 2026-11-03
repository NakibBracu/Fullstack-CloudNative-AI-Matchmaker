import { Component, OnInit, OnDestroy, ChangeDetectorRef, signal } from '@angular/core';
import { DatePipe, CurrencyPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subject, Subscription, debounceTime, distinctUntilChanged } from 'rxjs';

import { RefundTicket, RefundParams } from '../../../types/refund.model';
import { AdminService } from '../../../core/services/admin-service';
import { PaginatedResult } from '../../../types/pagination';
import { Paginator } from '../../../shared/paginator/paginator';
import { ForceRefundableTx } from '../../../types/ForceRefundableTx';

@Component({
  selector: 'app-refund-management',
  standalone: true,
  imports: [FormsModule, DatePipe, CurrencyPipe, Paginator],
  templateUrl: './refund-management.html',
  styleUrls: ['./refund-management.css'],
})
export class RefundManagementComponent implements OnInit, OnDestroy {
  // Pagination & Filters
  protected paginatedTickets = signal<PaginatedResult<RefundTicket> | null>(null);
  protected refundParams = new RefundParams();

  private searchSubject = new Subject<string>();
  private searchSubscription?: Subscription;

  dateOptions = [
    { value: '', display: 'All Time' },
    { value: 'today', display: 'Today' },
    { value: 'thisWeek', display: 'Last 7 Days' },
    { value: 'thisMonth', display: 'Last 30 Days' },
  ];

  // Modal State
  selectedTicket: RefundTicket | null = null;
  adminNotes: string = '';
  isApproving: boolean = false;
  showModal: boolean = false;
  isProcessing: boolean = false;

  // Add these properties inside the class
  isForceProcessing: boolean = false;

  // ==========================================
  // FORCE REFUND PICKER LOGIC
  // ==========================================

  isForceRefundPickerOpen: boolean = false;
  refundableTxResult = signal<PaginatedResult<ForceRefundableTx> | null>(null);
  txPickerSearch: string = '';
  selectedTxToForce = signal<ForceRefundableTx | null>(null);
  forceAdminNotes: string = '';

  private txSearchSubject = new Subject<string>();
  private txSearchSubscription?: Subscription;

  // Use a smaller page size for the modal grid
  txParams = { pageNumber: 1, pageSize: 5, searchTerm: '' };

  constructor(
    private adminService: AdminService,
    private cdr: ChangeDetectorRef,
  ) {}

  ngOnInit(): void {
    this.loadPendingRefunds();

    // Debounced search: waits 400ms after user stops typing
    this.searchSubscription = this.searchSubject
      .pipe(debounceTime(400), distinctUntilChanged())
      .subscribe(() => {
        this.refundParams.pageNumber = 1;
        this.loadPendingRefunds();
      });

    this.txSearchSubscription = this.txSearchSubject
      .pipe(debounceTime(400), distinctUntilChanged())
      .subscribe(() => {
        this.txParams.pageNumber = 1;
        this.loadRefundableTransactions(); // This actually hits the API
      });
  }

  loadPendingRefunds() {
    this.adminService.getPendingRefunds(this.refundParams).subscribe({
      next: (result) => {
        this.paginatedTickets.set(result);
        this.cdr.detectChanges();
      },
      error: (err) => console.error('Failed to load tickets', err),
    });
  }

  onSearchChange(searchText: string) {
    this.searchSubject.next(searchText);
  }

  applyFilters() {
    this.refundParams.pageNumber = 1;
    this.loadPendingRefunds();
  }

  onPageChange(event: { pageNumber: number; pageSize: number }) {
    this.refundParams.pageNumber = event.pageNumber;
    this.refundParams.pageSize = event.pageSize;
    this.loadPendingRefunds();
  }

  // --- Modal Logic ---

  openProcessModal(ticket: RefundTicket, approve: boolean) {
    this.selectedTicket = ticket;
    this.isApproving = approve;
    this.adminNotes = '';
    this.showModal = true;
  }

  closeModal() {
    this.showModal = false;
    this.selectedTicket = null;
    this.isProcessing = false;
  }

  submitProcess() {
    if (!this.selectedTicket) return;

    this.isProcessing = true;
    const payload = {
      approve: this.isApproving,
      adminNotes: this.adminNotes,
    };

    // 1. Capture the ID BEFORE we close the modal and nullify selectedTicket
    const ticketIdToProcess = this.selectedTicket.id;

    this.adminService.processRefundTicket(ticketIdToProcess, payload).subscribe({
      next: (res) => {
        // 2. Optimistic UI Update: Instantly remove the ticket from the local signal
        const currentData = this.paginatedTickets();
        if (currentData && currentData.items) {
          // Filter out the processed ticket
          currentData.items = currentData.items.filter((t) => t.id !== ticketIdToProcess);
          // Decrease the total count so the paginator updates
          currentData.metadata.totalCount--;

          // Re-set the signal with a spread operator to force Angular to detect the change
          this.paginatedTickets.set({ ...currentData });
        }

        // 3. Close the modal and stop the spinner
        this.closeModal();
        this.cdr.detectChanges(); // Force UI to instantly reflect the closed modal and removed row

        // 4. (Optional but good practice) Silently reload from server in the background
        // to ensure pagination numbers are perfectly synced
        this.loadPendingRefunds();
      },
      error: (err) => {
        console.error('Error processing refund', err);
        this.isProcessing = false;
        this.cdr.detectChanges();
      },
    });
  }

  ngOnDestroy(): void {
    this.searchSubscription?.unsubscribe();
    this.txSearchSubscription?.unsubscribe();
  }

  openForcePicker() {
    this.isForceRefundPickerOpen = true;
    this.txPickerSearch = '';
    this.txParams.searchTerm = '';
    this.txParams.pageNumber = 1;
    this.selectedTxToForce.set(null);
    this.forceAdminNotes = '';
    this.loadRefundableTransactions();
  }

  closeForcePicker() {
    this.isForceRefundPickerOpen = false;
    this.selectedTxToForce.set(null);
    this.forceAdminNotes = '';
    this.isForceProcessing = false;
  }

  onTxSearchChange(searchText: string) {
    this.txParams.searchTerm = searchText;
    this.txSearchSubject.next(searchText);
  }

  loadRefundableTransactions() {
    this.adminService.getRefundableTransactions(this.txParams).subscribe({
      next: (res) => {
        this.refundableTxResult.set(res);
        this.cdr.detectChanges();
      },
      error: (err) => console.error('Failed to load refundable transactions', err),
    });
  }

  selectTxForForceRefund(tx: ForceRefundableTx) {
    this.selectedTxToForce.set(tx);
    this.forceAdminNotes = ''; // Reset notes when selecting a new transaction
  }

  confirmForceRefund(tranId: string) {
    if (!this.forceAdminNotes.trim()) return;

    this.isForceProcessing = true;

    this.adminService.forceRefund(tranId, this.forceAdminNotes.trim()).subscribe({
      next: () => {
        this.closeForcePicker();
        // Refresh the main pending tickets queue in case we forced a previously rejected/pending ticket
        this.loadPendingRefunds();
        this.cdr.detectChanges();
      },
      error: (err) => {
        console.error('Error during force refund', err);
        this.isForceProcessing = false;
        this.cdr.detectChanges();
        alert(err.error?.message || err.error || 'Failed to force refund transaction.');
      },
    });
  }
}
