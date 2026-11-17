import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams, HttpHeaders } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { PaymentRequestDto } from '../../types/PaymentRequestDto';
import { TransactionHistoryDto, TransactionParams } from '../../types/transaction';
import { PaginatedResult } from '../../types/pagination';

@Injectable({
  providedIn: 'root',
})
export class PaymentService {
  private http = inject(HttpClient);
  private baseUrl = environment.apiUrl;

  initiatePayment(request: PaymentRequestDto) {
    const headers = new HttpHeaders({
      'Idempotency-Key': crypto.randomUUID()
    });

    return this.http.post<{ url: string }>(`${this.baseUrl}payment/initiate`, request, { headers });
  }

  getUserTransactions(params: TransactionParams) {
    let httpParams = new HttpParams()
      .set('pageNumber', params.pageNumber.toString())
      .set('pageSize', params.pageSize.toString());

    if (params.tranId) httpParams = httpParams.set('tranId', params.tranId);
    if (params.status) httpParams = httpParams.set('status', params.status);
    if (params.subscriptionTier)
      httpParams = httpParams.set('subscriptionTier', params.subscriptionTier);
    if (params.orderBy) httpParams = httpParams.set('orderBy', params.orderBy);

    return this.http.get<PaginatedResult<TransactionHistoryDto>>(`${this.baseUrl}payment/history`, {
      params: httpParams,
    });
  }

  requestRefund(tranId: string, reason: string) {
    const payload = {
      tranId: tranId,
      reason: reason,
    };

    const headers = new HttpHeaders({
      'Idempotency-Key': crypto.randomUUID()
    });

    return this.http.post(`${this.baseUrl}payment/request-refund`, payload, { headers });
  }

  // Voucher PDF for one of the user's own SUCCESS payments. The API checks login, ownership
  // and status; the login cookie is sent automatically by the jwt interceptor.
  downloadVoucher(tranId: string) {
    return this.http.get(
      `${this.baseUrl}report/payments/${encodeURIComponent(tranId)}/voucher`,
      { responseType: 'blob' },
    );
  }
}