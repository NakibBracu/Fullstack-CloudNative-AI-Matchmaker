export type Member = {
  id: string
  dateOfBirth: string
  imageUrl?: string
  displayName: string
  created: string
  lastActive: string
  gender: string
  description?: string
  city: string
  country: string
  subscriptionTier?: string | null;
  subscriptionExpiresAt?: string | null;
  isVideoCallEnabled?: boolean; // Matches the backend helper property
}

export type Photo = {
  id: number
  url: string
  publicId?: any
  memberId: string
  isApproved?: boolean
}

export type EditableMember = {
  displayName: string;
  description?: string;
  city: string;
  country: string;
}

export class MemberParams {
  pageNumber = 1;
  pageSize = 10;
  minAge = 18;
  maxAge = 100;
  gender?: string;
  orderBy = 'lastActive';
  prompt?: string; // <-- Add this for AI Search
}