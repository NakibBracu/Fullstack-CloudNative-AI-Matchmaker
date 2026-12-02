import { inject, Injectable, signal, NgZone } from '@angular/core';
import { environment } from '../../environments/environment';
import { ToastService } from './toast-service';
import { VideoCallService } from './video-call-service';
import { UnreadMessagesService } from './unread-messages-service';
import { HubConnection, HubConnectionBuilder, HubConnectionState } from '@microsoft/signalr';
import { User } from '../../types/user';
import { Message } from '../../types/message';
import { IncomingVideoCall, VideoCall, VideoCallEvent, VideoCallJoinInfo } from '../../types/video-call';

@Injectable({
  providedIn: 'root'
})
export class PresenceService {
  private hubUrl = environment.hubUrl;
  
  // Signals
  outboundVideoCall = signal<VideoCall | null>(null);
  incomingVideoCall = signal<IncomingVideoCall | null>(null);
  videoCallAccepted = signal<VideoCallEvent | null>(null);
  videoCallRejected = signal<VideoCallEvent | null>(null);
  videoCallEnded = signal<VideoCallEvent | null>(null);
  onlineUsers = signal<string[]>([]);

  // Injections
  private toast = inject(ToastService);
  private zone = inject(NgZone);
  private videoCallService = inject(VideoCallService);
  private unreadMessages = inject(UnreadMessagesService);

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

    // Unread-message count follows the presence hub: load it on login, and re-sync after a
    // reconnect because messages may have arrived while the connection was down.
    this.unreadMessages.start();
    this.hubConnection.onreconnected(() => this.zone.run(() => this.unreadMessages.refresh()));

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
        this.unreadMessages.increment();
        this.toast.info(
          message.senderDisplayName + ' has sent you a new message!',
          10000,
          message.senderImageUrl,
          `/members/${message.senderId}/messages`
        );
      });
    });

    // VIDEO CALLS
    // Every handler checks the callId against the call this tab actually knows about,
    // so a late or unrelated event can never open, close or change a different call.
    this.hubConnection.on('IncomingVideoCall', (call: IncomingVideoCall) => {
      this.zone.run(() => {
        // Already on a call or ringing: ignore (the server normally blocks this as "busy").
        if (this.videoCallService.activeCall() || this.incomingVideoCall()) return;
        this.incomingVideoCall.set(call);
        // Safety net if the server's timeout message is missed (e.g. a connection blip).
        setTimeout(() => this.zone.run(() => {
          if (this.incomingVideoCall()?.callId === call.callId) this.incomingVideoCall.set(null);
        }), PresenceService.ringSafetyTimeoutMs);
      });
    });

    this.hubConnection.on('VideoCallAccepted', (event: VideoCallEvent) => {
      this.zone.run(() => {
        // Only the caller's own outgoing call. The caller is already in the room (with their
        // token), so all that's left is to lift the "Calling..." overlay.
        if (this.outboundVideoCall()?.callId !== event.callId) return;
        this.videoCallAccepted.set(event);
        this.outboundVideoCall.set(null);
      });
    });

    this.hubConnection.on('VideoCallRejected', (event: VideoCallEvent) => {
      this.zone.run(() => {
        if (!this.isOutgoing(event.callId)) return;
        this.videoCallRejected.set(event);
        this.toast.info('The user declined your video call.');
        this.clearCall();
      });
    });

    this.hubConnection.on('VideoCallEnded', (event: VideoCallEvent) => {
      this.zone.run(() => {
        const incoming = this.incomingVideoCall();
        if (incoming?.callId === event.callId) {
          // The caller hung up, or it rang too long, before we answered.
          this.incomingVideoCall.set(null);
          this.toast.info(`Missed video call from ${incoming.callerDisplayName}.`);
          return;
        }
        if (this.videoCallService.activeCall()?.callId !== event.callId) return;

        const wasRinging = this.outboundVideoCall()?.callId === event.callId;
        this.videoCallEnded.set(event);
        if (wasRinging && event.reason === 'timeout') this.toast.info('No answer.');
        else if (wasRinging) this.toast.info('The user is no longer available.');
        else this.toast.info('The video call has ended.');
        this.clearCall();
      });
    });

    this.hubConnection.on('VideoCallAnsweredElsewhere', (event: VideoCallEvent) => {
      // Answered or declined on another of this user's tabs/devices: stop ringing here.
      this.zone.run(() => {
        if (this.incomingVideoCall()?.callId === event.callId) this.incomingVideoCall.set(null);
      });
    });
  }

  /** Server rings for 45s (VideoCallTracker.RingTimeout); the client gives up a little later. */
  private static readonly ringSafetyTimeoutMs = 55_000;

  /** Caller side: show "Calling..." and give up if nobody answers, even if the server's message is lost. */
  startOutgoingCall(call: VideoCall) {
    this.videoCallService.setActiveCall(call);
    this.outboundVideoCall.set(call);
    setTimeout(() => this.zone.run(() => {
      if (this.outboundVideoCall()?.callId !== call.callId) return;
      this.toast.info('No answer.');
      this.clearCall();
      this.endVideoCall(call.callId).catch(() => {});
    }), PresenceService.ringSafetyTimeoutMs);
  }

  private isOutgoing(callId: string) {
    return this.outboundVideoCall()?.callId === callId || this.videoCallService.activeCall()?.callId === callId;
  }

  private clearCall() {
    this.videoCallService.setActiveCall(null);
    this.outboundVideoCall.set(null);
  }

  stopHubConnection() {
    if (this.hubConnection?.state === HubConnectionState.Connected) {
      this.hubConnection.stop().catch(error => console.log(error));
    }
    this.onlineUsers.set([]);
    this.unreadMessages.stop();
  }

  // ============================================================
  // OUTBOUND INVOKERS
  // ============================================================
  // The server knows who is in each call, so these only need the callId.
  async sendVideoCallInvitation(callId: string) {
    return this.requireConnection().invoke('SendVideoCallInvitation', callId);
  }

  async acceptVideoCall(callId: string): Promise<VideoCallJoinInfo> {
    return this.requireConnection().invoke<VideoCallJoinInfo>('AcceptVideoCall', callId);
  }

  async rejectVideoCall(callId: string) {
    return this.requireConnection().invoke('RejectVideoCall', callId);
  }

  async endVideoCall(callId: string) {
    return this.requireConnection().invoke('EndVideoCall', callId);
  }

  private requireConnection() {
    if (this.hubConnection?.state !== HubConnectionState.Connected) {
      throw new Error('Not connected to the presence hub.');
    }
    return this.hubConnection;
  }
}