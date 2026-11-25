import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { AdminService } from '../../../core/services/admin-service';
import { PresenceService } from '../../../core/services/presence-service';
import { AdminUserSummary } from '../../../types/AdminUserSummary';
import { DatePipe, CurrencyPipe } from '@angular/common'; 
import { AdminStats } from '../../../types/adminStats';
import { ToastService } from '../../../core/services/toast-service';
// 1. Add these RxJS imports
import { Subject } from 'rxjs';
import { debounceTime, distinctUntilChanged } from 'rxjs/operators';

@Component({
  selector: 'app-admin-dashboard',
  imports: [DatePipe, CurrencyPipe], 
  templateUrl: './admin-dashboard.html',
  styleUrl: './admin-dashboard.css',
})
export class AdminDashboard implements OnInit {
  private adminService = inject(AdminService);
  private toastService = inject(ToastService);

  summaryData = signal<AdminUserSummary[]>([]);
  nextCursor = signal<string | null>(null);
  dashboardStats = signal<AdminStats | null>(null);

  // Live traffic from the presence hub. The stats HTTP call only takes a snapshot, and on a
  // page refresh it runs before this tab's hub connection is back, so it would report 0.
  private presenceService = inject(PresenceService);
  onlineCount = computed(() => this.presenceService.onlineUsers().length);
  offlineCount = computed(() => Math.max(0, (this.dashboardStats()?.totalUsers ?? 0) - this.onlineCount()));

  startDate = signal<string>('');
  endDate = signal<string>('');

  searchTerm = signal<string>('');
  orderBy = signal<string>('id');

  // 2. Create the Subject for the search stream
  private searchSubject = new Subject<string>();

  ngOnInit(): void {
    const today = new Date();
    const firstDay = new Date(today.getFullYear(), today.getMonth(), 1);

    this.startDate.set(firstDay.toISOString().split('T')[0]);
    this.endDate.set(today.toISOString().split('T')[0]);

    // 3. Subscribe to the search stream with a 500ms debounce
    this.searchSubject.pipe(
      debounceTime(500),
      distinctUntilChanged()
    ).subscribe(term => {
      this.searchTerm.set(term);
      this.loadData(true);
    });

    this.loadData();
    this.loadStats();
  }

  // 4. Add this method to handle the (input) event from HTML
  onSearchInput(event: any) {
    this.searchSubject.next(event.target.value);
  }

  onDateChange(type: 'start' | 'end', event: any) {
    if (type === 'start') {
      this.startDate.set(event.target.value);
    } else {
      this.endDate.set(event.target.value);
    }
    this.loadStats();
  }

  loadStats() {
    this.adminService.getDashboardStats(this.startDate(), this.endDate()).subscribe({
      next: (stats) => this.dashboardStats.set(stats),
    });
  }

  loadData(reset = false) {
    const cursor = reset ? null : this.nextCursor();

    this.adminService.getUserSummary(cursor, this.searchTerm(), this.orderBy()).subscribe({
      next: (response) => {
        if (reset) {
          this.summaryData.set(response.items);
        } else {
          this.summaryData.update((current) => [...current, ...response.items]);
        }
        this.nextCursor.set(response.nextCursor);
      },
    });
  }

  onSort(event: any) {
    this.orderBy.set(event.target.value);
    this.loadData(true); 
  }

  loadMore() {
    this.loadData(false);
  }
}