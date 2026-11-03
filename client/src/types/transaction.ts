export class TransactionParams {
  pageNumber = 1;
  pageSize = 10;
  tranId?: string;
  status?: string; // SUCCESS, PENDING, REFUNDED, etc.
  subscriptionTier?: string;
  orderBy = 'dateDesc'; // default sorting
}

export interface TransactionHistoryDto {
  id: string; 
  tranId: string;
  subscriptionTier: string;
  amount: number;
  currency: string;
  status: string;
  createdAt: Date;
  paidAt?: Date;
  isRefundable: boolean;
  hasPendingRefund: boolean;
  refundStatus?: string;
}