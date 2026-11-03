import { inject, Injectable } from '@angular/core';
import { environment } from '../../environments/environment';
import { HttpClient, HttpParams, HttpHeaders } from '@angular/common/http'; // Added HttpHeaders
import { User } from '../../types/user';
import { AdminOpenTicket, AdminReplyRequest } from '../../types/support-ticket';
import { Observable } from 'rxjs';
import { AdminProcessRefundDto, RefundParams, RefundTicket } from '../../types/refund.model';
import {
  CursorPaginatedResult,
  PaginatedResult,
  PhotoForApprovalDto,
} from '../../types/pagination';
import { ForceRefundableTx } from '../../types/ForceRefundableTx';
import { AdminUserSummary } from '../../types/AdminUserSummary';
import { AdminStats } from '../../types/adminStats';

@Injectable({
  providedIn: 'root',
})
export class AdminService {
  baseUrl = environment.apiUrl;
  private http = inject(HttpClient);

  getUsersWithRoles() {
    return this.http.get<User[]>(this.baseUrl + 'admin/users-with-roles');
  }

  updateUserRoles(userId: string, roles: string[]) {
    return this.http.put<string[]>(
      `${this.baseUrl}admin/edit-roles/${userId}?roles=${roles.join(',')}`,
      {},
    );
  }

  getOpenTickets() {
    return this.http.get<AdminOpenTicket[]>(this.baseUrl + 'support/open-tickets');
  }

  replyToTicket(ticketId: string, reply: AdminReplyRequest) {
    return this.http.post(`${this.baseUrl}support/${ticketId}/reply`, reply);
  }

  getPendingRefunds(params: RefundParams): Observable<PaginatedResult<RefundTicket>> {
    let httpParams = new HttpParams()
      .set('pageNumber', params.pageNumber.toString())
      .set('pageSize', params.pageSize.toString());

    if (params.searchTerm) {
      httpParams = httpParams.set('searchTerm', params.searchTerm);
    }

    if (params.dateRange) {
      httpParams = httpParams.set('dateRange', params.dateRange);
    }

    return this.http.get<PaginatedResult<RefundTicket>>(`${this.baseUrl}payment/pending-refunds`, {
      params: httpParams,
    });
  }

  // --- UPDATED FOR IDEMPOTENCY ---
  processRefundTicket(ticketId: string, data: AdminProcessRefundDto): Observable<any> {
    const headers = new HttpHeaders({
      'Idempotency-Key': crypto.randomUUID(),
    });

    return this.http.post(`${this.baseUrl}payment/process-refund/${ticketId}`, data, { headers });
  }

  // --- UPDATED FOR IDEMPOTENCY ---
  forceRefund(tranId: string, adminNotes: string) {
    const headers = new HttpHeaders({
      'Idempotency-Key': crypto.randomUUID(),
    });

    return this.http.post(
      `${this.baseUrl}payment/force-refund/${tranId}`,
      { adminNotes },
      { headers },
    );
  }

  getRefundableTransactions(params: { pageNumber: number; pageSize: number; searchTerm?: string }) {
    let httpParams = new HttpParams()
      .set('pageNumber', params.pageNumber.toString())
      .set('pageSize', params.pageSize.toString())
      .set('t', new Date().getTime().toString()); // cache buster model pop up api call

    if (params.searchTerm) {
      httpParams = httpParams.set('searchTerm', params.searchTerm);
    }

    return this.http.get<PaginatedResult<ForceRefundableTx>>(
      `${this.baseUrl}payment/refundable-transactions`,
      { params: httpParams },
    );
  }

  getMemberUnApprovedPhotos(cursor: string | null = null) {
    let params = new HttpParams();

    if (cursor) {
      params = params.append('cursor', cursor);
    }

    return this.http.get<CursorPaginatedResult<PhotoForApprovalDto>>(
      `${this.baseUrl}admin/photos-to-moderate`,
      { params },
    );
  }

  getUserSummary(cursor: string | null, searchTerm: string, orderBy: string) {
    let params = new HttpParams();

    if (cursor) {
      params = params.set('cursor', cursor);
    }

    if (searchTerm) {
      params = params.set('searchTerm', searchTerm);
    }

    if (orderBy) {
      params = params.set('orderBy', orderBy);
    }

    // Optional: explicitly set the page size, or leave it to your backend default
    params = params.set('pageSize', '10');

    // Notice the generic return type matches the backend CursorPaginatedResult wrapper
    return this.http.get<CursorPaginatedResult<AdminUserSummary>>(
      this.baseUrl + 'admin/user-summary',
      {
        params,
      },
    );
  }

  getDashboardStats(startDate?: string, endDate?: string) {
    let params = new HttpParams();

    if (startDate) {
      params = params.set('startDate', startDate);
    }
    if (endDate) {
      params = params.set('endDate', endDate);
    }

    return this.http.get<AdminStats>(this.baseUrl + 'admin/stats', { params });
  }
  
}
