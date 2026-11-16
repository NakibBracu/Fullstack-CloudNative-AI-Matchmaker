export interface VideoCall {
  callId: string;
  roomName: string;
  callerId: string;
  callerDisplayName: string;
  recipientId: string;
  /** This user's Jitsi token for the room; null while Jitsi JWT auth is off. */
  jitsiToken?: string | null;
}

/** What the recipient sees while it rings. The room (and their token) come only after accepting. */
export interface IncomingVideoCall {
  callId: string;
  callerId: string;
  callerDisplayName: string;
}

/** Returned by the hub's AcceptVideoCall. */
export interface VideoCallJoinInfo {
  roomName: string;
  jitsiToken: string | null;
}

export interface VideoCallEvent {
  callId: string;
  endedBy?: string | null;
  reason?: 'ended' | 'cancelled' | 'timeout' | 'offline';
}
