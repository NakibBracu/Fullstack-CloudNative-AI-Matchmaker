import { Component, inject, OnInit, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { Nav } from '../layout/nav/nav';
import { ConfirmDialog } from '../shared/confirm-dialog/confirm-dialog';
import { Footer } from '../shared/footer/footer';
import { Sidebar } from '../layout/sidebar/sidebar';
import { VideoCallComponent } from '../features/video-call/video-call';
import { PresenceService } from '../core/services/presence-service';
import { VideoCallService } from '../core/services/video-call-service';
import { AccountService } from '../core/services/account-service';
import { IncomingVideoCall, VideoCall } from '../types/video-call';
import { ToastService } from '../core/services/toast-service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Nav, ConfirmDialog, Footer, Sidebar, VideoCallComponent],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  protected router = inject(Router);
  isSidebarOpen = signal(false);

  protected presenceService = inject(PresenceService);
  protected videoCallService = inject(VideoCallService);
  protected accountService = inject(AccountService);
  private toast = inject(ToastService);

  ngOnInit() {
    const savedTheme = localStorage.getItem('theme') || 'light';
    document.documentElement.setAttribute('data-theme', savedTheme);
    // Attempt to load the user from the HttpOnly cookie on page refresh
    this.accountService.getCurrentUserFromCookie().subscribe({
      next: () => console.log('Session restored from cookie'),
      error: () => {
         // No valid cookie exists, user stays logged out. 
         // Optional: Clear any residual state here if needed.
      }
    });
  }

  async acceptCall(call: IncomingVideoCall) {
    const currentUser = this.accountService.currentUser();
    if (!currentUser) return;
    this.presenceService.incomingVideoCall.set(null);

    try {
      // The server checks this call really is ringing for us, then hands back
      // the room and our own Jitsi token for it.
      const join = await this.presenceService.acceptVideoCall(call.callId);

      const videoCall: VideoCall = {
        callId: call.callId,
        roomName: join.roomName,
        jitsiToken: join.jitsiToken,
        callerId: call.callerId,
        callerDisplayName: call.callerDisplayName,
        recipientId: currentUser.id,
      };

      this.videoCallService.setActiveCall(videoCall);
    } catch (error) {
      console.error('Unable to accept video call:', error);
      this.toast.info('This call is no longer available.');
    }
  }

  async rejectCall(call: IncomingVideoCall) {
    this.presenceService.incomingVideoCall.set(null);
    try {
      await this.presenceService.rejectVideoCall(call.callId);
    } catch (error) {
      console.error('Unable to reject video call:', error);
    }
  }

  async endVideoCall(call: VideoCall) {
    // Close our side first so the UI never hangs on a slow or failed hub call.
    this.presenceService.outboundVideoCall.set(null);
    this.videoCallService.setActiveCall(null);
    try {
      await this.presenceService.endVideoCall(call.callId);
    } catch (error) {
      console.error('Unable to end video call:', error);
    }
  }

  async cancelOutboundCall(call: VideoCall) {
    await this.endVideoCall(call);
  }
}
