import { inject, Injectable, signal, NgZone, Injector } from '@angular/core';
import { environment } from '../../environments/environment';
import { ToastService } from './toast-service';
import { VideoCallService } from './video-call-service';
import { AccountService } from './account-service';
import { HubConnection, HubConnectionBuilder, HubConnectionState } from '@microsoft/signalr';
import { User } from '../../types/user';
import { Message } from '../../types/message';
import { IncomingVideoCall } from '../../types/video-call';

@Injectable({
  providedIn: 'root'
})
export class PresenceService {
  private hubUrl = environment.hubUrl;
  
  // Signals
  outboundVideoCall = signal<any | null>(null);
  incomingVideoCall = signal<IncomingVideoCall | null>(null);
  videoCallAccepted = signal<any | null>(null);
  videoCallRejected = signal<any | null>(null);
  videoCallEnded = signal<any | null>(null);
  onlineUsers = signal<string[]>([]);

  // Injections
  private toast = inject(ToastService);
  private zone = inject(NgZone); 
  private videoCallService = inject(VideoCallService); 
  private injector = inject(Injector); // Used to avoid circular dependency

  hubConnection?: HubConnection;

  // ============================================================
  // CONNECTION & LISTENERS
  // ============================================================
  createHubConnection(user: User) {
    this.hubConnection = new HubConnectionBuilder()
        .withUrl(this.hubUrl + 'presence', { 
            withCredentials: true // Automatically sends the HttpOnly cookie
        })
        .withAutomaticReconnect()
        .build();

    this.hubConnection.start().catch(error => console.log(error));

    // PRESENCE
    this.hubConnection.on('UserOnline', userId => {
      // Guard against duplicates (e.g. a UserOnline arriving after GetOnlineUsers already listed them)
      this.zone.run(() => {
        this.onlineUsers.update(users => users.includes(userId) ? users : [...users, userId]);
      });
    });

    this.hubConnection.on('UserOffline', userId => {
      this.zone.run(() => { this.onlineUsers.update(users => users.filter(x => x !== userId)); });
    });

    this.hubConnection.on('GetOnlineUsers', (userIds: string[]) => {
      this.zone.run(() => { this.onlineUsers.set(userIds); });
    });

    // CHAT
    this.hubConnection.on('NewMessageReceived', (message: Message) => {
      this.zone.run(() => {
        this.toast.info(
          message.senderDisplayName + ' has sent you a new message!',
          10000,
          message.senderImageUrl,
          `/members/${message.senderId}/messages`
        );
      });
    });

    // VIDEO CALLS
    this.hubConnection.on('IncomingVideoCall', (call: IncomingVideoCall) => {
      this.zone.run(() => {
        console.log('Incoming video call:', call);
        this.incomingVideoCall.set(call);
      });
    });

    this.hubConnection.on('VideoCallAccepted', (call: any) => {
      this.zone.run(() => {
        console.log('Video call accepted:', call);
        this.videoCallAccepted.set(call);

        const pending = this.outboundVideoCall();
        if (pending) {
          this.videoCallService.setActiveCall(pending);
        } else {
          // Fallback if state was lost (lazy loaded to prevent NG0200)
          const accountService = this.injector.get(AccountService);
          const currentUser = accountService.currentUser();
          if (currentUser) {
            this.videoCallService.setActiveCall({
              callId: call.callId,
              roomName: 'Matchmakingcall' + call.callId.replace(/-/g, ''),
              callerId: currentUser.id,
              callerDisplayName: currentUser.displayName,
              recipientId: call.acceptedBy
            });
          }
        }
        this.outboundVideoCall.set(null); 
      });
    });

    this.hubConnection.on('VideoCallRejected', (call: any) => {
      this.zone.run(() => {
        console.log('Video call rejected:', call);
        this.videoCallRejected.set(call);
        this.toast.info('The user declined your video call.');
        this.videoCallService.setActiveCall(null);
        this.outboundVideoCall.set(null);
        this.incomingVideoCall.set(null);
      });
    });

    this.hubConnection.on('VideoCallEnded', (call: any) => {
      this.zone.run(() => {
        console.log('Video call ended:', call);
        this.videoCallEnded.set(call);
        this.videoCallService.setActiveCall(null);
        this.outboundVideoCall.set(null);
        this.incomingVideoCall.set(null);
      });
    });
  }

  stopHubConnection() {
    if (this.hubConnection?.state === HubConnectionState.Connected) {
      this.hubConnection.stop().catch(error => console.log(error));
    }
    this.onlineUsers.set([]);
  }

  // ============================================================
  // OUTBOUND INVOKERS
  // ============================================================
  async sendVideoCallInvitation(recipientId: string, callId: string, roomName: string) {
    return this.hubConnection?.invoke('SendVideoCallInvitation', recipientId, callId, roomName);
  }

  async acceptVideoCall(callerId: string, callId: string) {
    return this.hubConnection?.invoke('AcceptVideoCall', callerId, callId);
  }

  async rejectVideoCall(callerId: string, callId: string) {
    return this.hubConnection?.invoke('RejectVideoCall', callerId, callId);
  }

  async endVideoCall(otherUserId: string, callId: string) {
    return this.hubConnection?.invoke('EndVideoCall', otherUserId, callId);
  }
}