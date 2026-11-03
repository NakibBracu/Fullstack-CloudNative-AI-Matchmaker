export interface AdminProcessRefundDto {
  approve: boolean;
  adminNotes?: string;
}

export interface PaymentTransaction {
  id: string; 
  userId: string;
  subscriptionTier: string;
  amount: number;
  currency: string;
  tranId: string;
  valId?: string;
  bankTranId?: string;
  cardType?: string;
  status: string;
  errorMessage?: string;
  createdAt: string; 
  paidAt?: string;
}

export interface RefundTicket {
  id: string; 
  paymentTransactionId: string; 
  userId: string;
  reason: string;
  status: string;
  adminNotes?: string;
  resolvedByAdminId?: string;
  requestedAt: string; 
  resolvedAt?: string;
  transaction: PaymentTransaction;
}

export class RefundParams {
  pageNumber = 1;
  pageSize = 10;
  searchTerm?: string;
  dateRange: string = ''; // Default to empty string for "All Time"
}