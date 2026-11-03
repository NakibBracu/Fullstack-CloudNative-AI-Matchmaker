import { inject, Injectable } from '@angular/core';
import { environment } from '../../environments/environment';
import { HttpClient } from '@angular/common/http';
import { SubmitTicketRequest, TicketStatusResponse } from '../../types/support-ticket';


@Injectable({
  providedIn: 'root',
})
export class SupportService {
  private http = inject(HttpClient);
  private baseUrl = environment.apiUrl;

  submitTicket(data: SubmitTicketRequest) {
    // Add the missing slash before 'submit'
    return this.http.post<{ message: string; ticketNumber: string }>(
      `${this.baseUrl}support/submit`,
      data,
    );
  }

  getTicketStatus(ticketNumber: string, key: string) {
    return this.http.get<TicketStatusResponse>(
      `${this.baseUrl}support/status/${ticketNumber}?key=${key}`,
    );
  }
}
