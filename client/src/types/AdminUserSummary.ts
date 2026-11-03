export interface AdminUserSummary {
  userId: string;
  displayName: string;
  email: string;
  memberSince: Date | null; // Often received as a string in JSON, but typed as Date in Angular
  totalPhotos: number;
  messagesSent: number;
  messagesReceived: number;
  likesGiven: number;
  likesReceived: number;
  loginRecords: number;
  assignedRoles: number;
  videoCallRevenue: number; // Add this property
}