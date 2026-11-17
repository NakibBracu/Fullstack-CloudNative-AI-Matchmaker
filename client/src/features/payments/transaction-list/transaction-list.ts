import {
  Component,
  inject,
  OnDestroy,
  OnInit,
  AfterViewInit,
  signal,
  ChangeDetectorRef,
} from '@angular/core';
import { PaymentService } from '../../../core/services/payment';
import { TransactionHistoryDto, TransactionParams } from '../../../types/transaction';
import { PaginatedResult } from '../../../types/pagination';
import { FormsModule } from '@angular/forms';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { Paginator } from '../../../shared/paginator/paginator';
import { debounceTime, distinctUntilChanged, Subject, Subscription } from 'rxjs';

@Component({
  selector: 'app-transaction-list',
  imports: [Paginator, DatePipe, CurrencyPipe, FormsModule],
  templateUrl: './transaction-list.html',
  styleUrl: './transaction-list.css',
})
export class TransactionList implements OnInit, OnDestroy, AfterViewInit {
  private paymentService = inject(PaymentService);
  private cdr = inject(ChangeDetectorRef); // Inject ChangeDetectorRef

  protected paginatedTransactions = signal<PaginatedResult<TransactionHistoryDto> | null>(null);
  protected transactionParams = new TransactionParams();

  private searchSubject = new Subject<string>();
  private searchSubscription?: Subscription;

  // Options for dropdowns
  protected statusOptions = ['SUCCESS', 'PENDING', 'FAILED', 'REFUNDED', 'CANCELED'];
  protected sortOptions = [
    { value: 'dateDesc', display: 'Newest First' },
    { value: 'dateAsc', display: 'Oldest First' },
    { value: 'amountDesc', display: 'Highest Amount' },
    { value: 'amountAsc', display: 'Lowest Amount' },
  ];

  // Modal State Properties
  isRefundModalOpen: boolean = false;
  selectedTxForRefund: TransactionHistoryDto | null = null;
  refundReason: string = '';
  isSubmittingRefund: boolean = false;

  // TranId of the voucher currently downloading (shows a spinner, blocks double clicks)
  protected downloadingVoucherId = signal<string | null>(null);

  ngOnInit(): void {
    this.loadTransactions();

    this.searchSubscription = this.searchSubject
      .pipe(debounceTime(400), distinctUntilChanged())
      .subscribe(() => {
        this.applyFilters();
      });
  }

  ngAfterViewInit(): void {
    // Force a change detection cycle after the view initializes
    this.cdr.detectChanges();
  }

  loadTransactions() {
    this.paymentService.getUserTransactions(this.transactionParams).subscribe({
      next: (result) => {
        this.paginatedTransactions.set(result);
        // Force sync immediately after data updates to prevent NG0100
        this.cdr.detectChanges();
      },
    });
  }

  onPageChange(event: { pageNumber: number; pageSize: number }) {
    this.transactionParams.pageNumber = event.pageNumber;
    this.transactionParams.pageSize = event.pageSize;
    this.loadTransactions();
  }

  applyFilters() {
    this.transactionParams.pageNumber = 1;
    this.loadTransactions();
  }

  resetFilters() {
    this.transactionParams = new TransactionParams();
    this.loadTransactions();
  }

  get displayMessage(): string {
    const filters: string[] = [];
    if (this.transactionParams.tranId)
      filters.push(`Searching ID: ${this.transactionParams.tranId}`);
    if (this.transactionParams.status) filters.push(`Status: ${this.transactionParams.status}`);
    if (this.transactionParams.subscriptionTier)
      filters.push(`Tier: ${this.transactionParams.subscriptionTier}`);

    const sortDisplay = this.sortOptions.find(
      (o) => o.value === this.transactionParams.orderBy,
    )?.display;
    filters.push(`Sorted by: ${sortDisplay}`);

    return filters.length > 0 ? filters.join(' | ') : 'All Transactions';
  }

  onSearchChange(searchText: string) {
    this.searchSubject.next(searchText);
  }

  ngOnDestroy(): void {
    this.searchSubscription?.unsubscribe();
  }

  // --- Voucher download ---

  downloadVoucher(tx: TransactionHistoryDto) {
    if (this.downloadingVoucherId()) return;
    this.downloadingVoucherId.set(tx.tranId);

    this.paymentService.downloadVoucher(tx.tranId).subscribe({
      next: (pdf) => {
        // Hand the PDF to the browser as a normal file download
        const url = URL.createObjectURL(pdf);
        const link = document.createElement('a');
        link.href = url;
        link.download = `Voucher_${tx.tranId}.pdf`;
        link.click();
        URL.revokeObjectURL(url);
        this.downloadingVoucherId.set(null);
      },
      // The global error interceptor already shows the toast; just reset the button
      error: () => this.downloadingVoucherId.set(null),
    });
  }

  // --- Modal & Refund Logic ---

  requestRefund(tx: TransactionHistoryDto) {
    this.selectedTxForRefund = tx;
    this.refundReason = '';
    this.isRefundModalOpen = true;
  }

  closeRefundModal() {
    this.isRefundModalOpen = false;
    this.selectedTxForRefund = null;
    this.refundReason = '';
  }

  submitRefund() {
    if (!this.selectedTxForRefund || (this.refundReason?.trim()?.length || 0) < 10) {
      return;
    }

    this.isSubmittingRefund = true;

    // Store a reference to the transaction being modified before closing the modal
    const txToUpdate = this.selectedTxForRefund;

    this.paymentService.requestRefund(txToUpdate.tranId, this.refundReason).subscribe({
      next: (res: any) => {
        this.isSubmittingRefund = false;

        // OPTIMISTIC UPDATE: Manually update the local properties instantly
        txToUpdate.isRefundable = false;
        txToUpdate.hasPendingRefund = true;
        txToUpdate.refundStatus = 'PENDING';

        this.closeRefundModal();

        // Still call loadTransactions to sync with the server, but the UI is already updated
        this.loadTransactions();
      },
      error: (err) => {
        this.isSubmittingRefund = false;
        console.error('Refund request failed', err);
        alert(err.error?.message || err.error || 'Refund request failed');
      },
    });
  }
}
