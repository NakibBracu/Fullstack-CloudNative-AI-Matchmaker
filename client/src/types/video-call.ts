export interface VideoCall {
  callId: string;
  roomName: string;
  callerId: string;
  callerDisplayName: string;
  recipientId: string;
}

export interface IncomingVideoCall {
  callId: string;
  roomName: string;
  callerId: string;
  callerDisplayName: string;
}