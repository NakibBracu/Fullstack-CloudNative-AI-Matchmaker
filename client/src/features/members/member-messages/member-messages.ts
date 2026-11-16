import { Component, effect, ElementRef, inject, OnDestroy, OnInit, ViewChild } from '@angular/core';

import { MessageService } from '../../../core/services/message-service';
import { MemberService } from '../../../core/services/member-service';
import { DatePipe } from '@angular/common';
import { TimeAgoPipe } from '../../../core/pipes/time-ago-pipe';
import { FormsModule } from '@angular/forms';
import { PresenceService } from '../../../core/services/presence-service';
import { ActivatedRoute } from '@angular/router';
import { VideoCallService } from '../../../core/services/video-call-service';
import { AccountService } from '../../../core/services/account-service';
import { ToastService } from '../../../core/services/toast-service';

@Component({
  selector: 'app-member-messages',
  imports: [DatePipe, TimeAgoPipe, FormsModule],
  templateUrl: './member-messages.html',
  styleUrl: './member-messages.css',
})
export class MemberMessages implements OnInit, OnDestroy {
  @ViewChild('messageEndRef')
  messageEndRef!: ElementRef;

  protected messageService = inject(MessageService);

  protected videoCallService = inject(VideoCallService);

  protected memberService = inject(MemberService);

  protected presenceService = inject(PresenceService);

  private route = inject(ActivatedRoute);

  protected messageContent = '';
  protected accountService = inject(AccountService);
  private toastr = inject(ToastService);

  constructor() {
    effect(() => {
      const currentMessages = this.messageService.messageThread();

      if (currentMessages.length > 0) {
        this.scrollToBottom();
      }
    });
  }

  // ============================================================
  // INIT
  // ============================================================

  ngOnInit(): void {
    this.route.parent?.paramMap.subscribe({
      next: (params) => {
        const otherUserId = params.get('id');

        if (!otherUserId) {
          throw new Error('Cannot connect to Hub');
        }

        this.messageService.createHubConnection(otherUserId);
      },
    });
  }

  // ============================================================
  // DESTROY
  // ============================================================

  ngOnDestroy(): void {
    this.messageService.stopHubConnection();
  }

  // ============================================================
  // CHAT
  // ============================================================

  sendMessage() {
    const recipientId = this.memberService.member()?.id;

    if (!recipientId || !this.messageContent.trim()) {
      this.toastr.warning('Cannot send empty message');
      return;
    }

    this.messageService.sendMessage(recipientId, this.messageContent)?.then(() => {
      this.messageContent = '';
    });
  }

  // ============================================================
  // START VIDEO CALL
  // ============================================================
  // ============================================================
  // START VIDEO CALL
  // ============================================================
  startVideoCall() {
    const recipientId = this.memberService.member()?.id;
    if (!recipientId) return;

    const isOnline = this.presenceService.onlineUsers().includes(recipientId);
    if (!isOnline) {
      this.toastr.warning('This user is currently offline.');
      return;
    }

    // 1. The API records the call (VIP, online and busy checks) and gives us our Jitsi token.
    //    Its 400 messages ("busy", "offline", ...) are shown by the error interceptor.
    this.videoCallService.startCall(recipientId).subscribe({
      next: async (call) => {
        try {
          // 2. Ring the recipient through the PresenceHub
          await this.presenceService.sendVideoCallInvitation(call.callId);

          // 3. Put the caller into Jitsi now, behind the "Calling..." overlay
          this.presenceService.startOutgoingCall(call);
        } catch (error: any) {
          this.videoCallService.setActiveCall(null);
          this.presenceService.outboundVideoCall.set(null);
          // Free the server's call record so we don't look "busy" (no-op if already gone).
          this.presenceService.endVideoCall(call.callId).catch(() => {});

          if (error.message?.includes('VIP_REQUIRED')) {
            this.toastr.info(
              'You need an active VIP subscription to make video calls. Please upgrade!',
            );
          } else if (error.message?.includes('offline')) {
            this.toastr.warning('This user is currently offline.');
          } else {
            this.toastr.error('Unable to send video call invitation.');
          }
        }
      },
    });
  }
  // ============================================================
  // SCROLL
  // ============================================================

  scrollToBottom() {
    setTimeout(() => {
      this.messageEndRef.nativeElement.scrollIntoView({
        behavior: 'smooth',
      });
    });
  }

  // ============================================================
  // VIP LOCKED ACTION
  // ============================================================
  showVipUpgradeMessage() {
    this.toastr.info('You need an active VIP subscription to make video calls. Please upgrade!');
  }
}
