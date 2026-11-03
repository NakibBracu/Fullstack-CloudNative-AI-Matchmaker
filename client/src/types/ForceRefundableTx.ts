export interface ForceRefundableTx {
  id: string;
  tranId: string;
  userId: string;
  subscriptionTier: string;
  amount: number;
  currency: string;
  paidAt?: string;
  previousRefundStatus?: string;
}